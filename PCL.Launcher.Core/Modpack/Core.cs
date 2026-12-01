using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using PCL.Core.App;
using PCL.Core.App.IoC;
using PCL.Core.App.Localization;
using PCL.Core.IO;
using PCL.Core.UI;
using static PCL.Loading;

namespace PCL;

public static partial class Modpack
{
    /// <summary>弹窗要求选择一个整合包文件并进行安装。</summary>
    public static async Task ModpackInstall()
    {
        var file = await SystemDialogs.SelectFileAsync(
            Lang.Text("Minecraft.Download.Modpack.FileDialog.Filter"),
            Lang.Text("Minecraft.Download.Modpack.FileDialog.Title"));
        if (string.IsNullOrEmpty(file))
            return;
        LauncherCommon.RunInNewThread(() =>
        {
            try
            {
                ModpackInstall(file);
            }
            catch (CancelledException)
            {
            }
            catch (Exception ex)
            {
                LauncherCommon.Log(
                    ex,
                    "手动安装整合包失败",
                    LauncherLogLevel.Msgbox,
                    userSummary: Lang.Text("Minecraft.Download.Modpack.Error.OperationFailed"));
            }
        });
    }

    /// <summary>构建并启动安装给定的整合包文件的加载器，并返回该加载器。若失败则抛出异常。 必须在工作线程执行。</summary>
    /// <exception cref="CancelledException" />
    public static LoaderCombo<string> ModpackInstall(
        string file,
        string? instanceName = null,
        string? logo = null,
        string? resourceId = null,
        bool isOnlineInstall = false)
    {
        LauncherCommon.Log($"[ModPack] 整合包安装请求：{file}");
        ZipArchive? archive = null;
        try
        {
            _ValidateModpackTargetPath(instanceName);
            archive = _ReadModpackArchive(file, out var packType, out var archiveBaseFolder);
            _RejectGtnhIfNeeded(file, instanceName, archive, archiveBaseFolder);
            return _InstallDetectedModpack(
                packType,
                file,
                archive,
                archiveBaseFolder,
                instanceName,
                logo,
                resourceId,
                isOnlineInstall);
        }
        finally
        {
            archive?.Dispose();
        }
    }

    /// <summary>GTNH 官方整合包仓库名，用于按来源识别。</summary>
    private const string GtnhRepositorySlug = "GT-New-Horizons-Modpack";

    /// <summary>
    /// 检测 GTNH 整合包。仅根据整合包名称、实例名、文件名、顶层文件夹与清单中的仓库地址识别，
    /// 不会因为压缩包内某个模组文件名带 GTNH 而误判；同时结合 GTNH 只有 1.7.10 版本这一特征。
    /// </summary>
    private static void _RejectGtnhIfNeeded(
        string file,
        string? instanceName,
        ZipArchive archive,
        string archiveBaseFolder)
    {
        var (packName, gameVersion) = _ReadModpackIdentity(archive, archiveBaseFolder);
        var isGtnh = _IsGtnhName(packName)
                     || _IsGtnhName(instanceName)
                     || _IsGtnhName(Path.GetFileNameWithoutExtension(file))
                     || _IsGtnhName(_ReadTopLevelFolderName(archive))
                     || _ReferencesGtnhRepository(archive, archiveBaseFolder);
        if (!isGtnh) return;

        // GTNH 仅有 1.7.10 版本。清单声明的游戏版本不是 1.7.10 时视为重名整合包，不拦截
        if (!string.IsNullOrWhiteSpace(gameVersion) &&
            !gameVersion.StartsWith("1.7.10", StringComparison.OrdinalIgnoreCase))
        {
            LauncherCommon.Log($"[ModPack] 名称类似 GTNH，但游戏版本为 {gameVersion}，不按 GTNH 拦截：{file}");
            return;
        }

        LauncherCommon.Log($"[ModPack] 检测到 GTNH 整合包，已拒绝安装：{file}");
        LauncherUi.Interaction?.ShowMessageBox(
            "本启动器不支持安装该整合包。\n\n" +
            "本来是可以支持的，但是由于部分神人恶心到我了，所以就不支持了。\n\n" +
            "启动器将在 10 秒后关闭。",
            "不受支持的整合包",
            "我知道了",
            isWarn: true);
        Task.Delay(TimeSpan.FromSeconds(10)).ContinueWith(_ => Lifecycle.Shutdown());
        throw new CancelledException();
    }

    /// <summary>判断名称是否为 GTNH（支持 GTNH、GT New Horizons、GT-New-Horizons 等写法）。</summary>
    private static bool _IsGtnhName(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var upper = text.ToUpperInvariant();
        var compact = new string(upper.Where(char.IsLetterOrDigit).ToArray());
        return compact.Contains("GTNEWHORIZONS", StringComparison.Ordinal)
               || Regex.IsMatch(upper, @"(?<![A-Z0-9])GTNH(?![A-Z0-9])");
    }

    /// <summary>读取压缩包顶层文件夹名，用于识别被重命名但结构未变的整合包。</summary>
    private static string? _ReadTopLevelFolderName(ZipArchive archive)
    {
        foreach (var entry in archive.Entries)
        {
            var segments = entry.FullName.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length > 1)
                return segments[0];
        }

        return null;
    }

    /// <summary>检查整合包清单中是否引用了 GTNH 官方仓库。</summary>
    private static bool _ReferencesGtnhRepository(ZipArchive archive, string archiveBaseFolder)
    {
        string[] manifestNames =
        [
            "manifest.json", "modrinth.index.json", "mmc-pack.json", "modpack.json", "mcbbs.packmeta",
            "instance.cfg"
        ];
        foreach (var manifestName in manifestNames)
        {
            var entry = archive.GetEntry(archiveBaseFolder + manifestName) ?? archive.GetEntry(manifestName);
            if (entry is null) continue;

            string text;
            try
            {
                using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
                text = reader.ReadToEnd();
            }
            catch
            {
                continue;
            }

            if (text.Contains(GtnhRepositorySlug, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>读取整合包清单中的名称与游戏版本。</summary>
    private static (string? Name, string? GameVersion) _ReadModpackIdentity(
        ZipArchive archive,
        string archiveBaseFolder)
    {
        var curseForge = _TryReadManifest(archive, archiveBaseFolder, "manifest.json");
        if (curseForge is not null)
            return (curseForge["name"]?.ToString(), curseForge["minecraft"]?["version"]?.ToString());

        var modrinth = _TryReadManifest(archive, archiveBaseFolder, "modrinth.index.json");
        if (modrinth is not null)
            return (modrinth["name"]?.ToString(), modrinth["dependencies"]?["minecraft"]?.ToString());

        var multiMc = _TryReadManifest(archive, archiveBaseFolder, "mmc-pack.json");
        if (multiMc is not null)
        {
            string? gameVersion = null;
            var components = multiMc["components"]?.AsArray();
            if (components is not null)
                foreach (var component in components)
                    if (component?["uid"]?.ToString() == "net.minecraft")
                        gameVersion = component["version"]?.ToString();

            return (
                multiMc["name"]?.ToString()
                ?? _TryReadIniValue(archive, archiveBaseFolder, "instance.cfg", "name"),
                gameVersion);
        }

        var hmcl = _TryReadManifest(archive, archiveBaseFolder, "modpack.json");
        return hmcl is null
            ? (null, null)
            : (hmcl["name"]?.ToString(), null);
    }

    private static string? _TryReadIniValue(
        ZipArchive archive,
        string archiveBaseFolder,
        string fileName,
        string key)
    {
        var entry = archive.GetEntry(archiveBaseFolder + fileName) ?? archive.GetEntry(fileName);
        if (entry is null) return null;

        try
        {
            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            while (reader.ReadLine() is { } line)
            {
                var index = line.IndexOf('=');
                if (index <= 0) continue;
                if (line[..index].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    return line[(index + 1)..].Trim();
            }
        }
        catch
        {
            // 忽略无法读取的清单
        }

        return null;
    }

    private static JsonObject? _TryReadManifest(
        ZipArchive archive,
        string archiveBaseFolder,
        string fileName)
    {
        var entry = archive.GetEntry(archiveBaseFolder + fileName) ?? archive.GetEntry(fileName);
        if (entry is null) return null;

        try
        {
            using var stream = entry.Open();
            return (JsonObject)LauncherCommon.GetJson(Files.ReadAllTextOrEmpty(stream, Encoding.UTF8));
        }
        catch
        {
            return null;
        }
    }

    private static void _ValidateModpackTargetPath(string? instanceName)
    {
        var targetFolder =
            Path.Combine(GameFolders.mcFolderSelected!, "versions", instanceName ?? "")
            + Path.DirectorySeparatorChar;
        if (!targetFolder.Contains('!') && !targetFolder.Contains(';'))
            return;

        LauncherUi.Interaction?.ShowHint(
            Lang.Text("Minecraft.Download.Modpack.InvalidGamePathChars", targetFolder),
            NotificationType.Error);
        throw new CancelledException();
    }

    private static ZipArchive _ReadModpackArchive(
        string file,
        out int packType,
        out string archiveBaseFolder)
    {
        archiveBaseFolder = "";
        ZipArchive? archive = null;
        try
        {
            archive = new ZipArchive(
                new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read));
            if (archive.Entries.Any(e => e.IsEncrypted))
                throw new Exception(
                    Lang.Text("Minecraft.Download.Modpack.EncryptedArchiveUnsupported"));

            packType = _DetectModpackType(archive, out archiveBaseFolder);
            return archive;
        }
        catch (Exception ex)
        {
            archive?.Dispose();
            if (ex.Message.Contains("Error.WinIOError"))
                throw new Exception(Lang.Text("Minecraft.Download.Modpack.OpenFailed"), ex);
            if (file.EndsWithF(".rar", true))
                throw new Exception(Lang.Text("Minecraft.Download.Modpack.RarUnsupported"), ex);
            throw new Exception(Lang.Text("Minecraft.Download.Modpack.UnsupportedArchive"), ex);
        }
    }

    private static int _DetectModpackType(ZipArchive archive, out string archiveBaseFolder)
    {
        archiveBaseFolder = "";

        var rootEntry = archive.GetEntry("mcbbs.packmeta")
            ?? archive.GetEntry("mmc-pack.json")
            ?? archive.GetEntry("modrinth.index.json")
            ?? archive.GetEntry("manifest.json")
            ?? archive.GetEntry("modpack.json")
            ?? archive.GetEntry("modpack.zip")
            ?? archive.GetEntry("modpack.mrpack");

        if (rootEntry is not null)
            return DetectEntryType(rootEntry);

        foreach (var entry in archive.Entries)
        {
            var fullNames = entry.FullName.Split('/');
            archiveBaseFolder = $"{fullNames[0]}/";

            if (fullNames.Length != 2)
                continue;

            var type = DetectEntryType(entry);
            if (type == -1)
                continue;

            if (entry.Name == "manifest.json" && type == 3)
                archiveBaseFolder = "overrides/";

            return type;
        }

        return -1;

        static int DetectEntryType(ZipArchiveEntry entry)
        {
            return entry.Name switch
            {
                "mcbbs.packmeta" => 3,
                "mmc-pack.json" => 2,
                "modrinth.index.json" => 4,
                "manifest.json" => DetectManifestType(entry),
                "modpack.json" => 1,
                "modpack.zip" or "modpack.mrpack" => 9,
                _ => -1
            };
        }

        static int DetectManifestType(ZipArchiveEntry entry)
        {
            var json = (JsonObject)LauncherCommon.GetJson(
                Files.ReadAllTextOrEmpty(entry.Open(), Encoding.UTF8));

            return json["addons"] is null ? 0 : 3;
        }
    }

    private static LoaderCombo<string> _InstallDetectedModpack(
        int packType,
        string file,
        ZipArchive archive,
        string archiveBaseFolder,
        string? instanceName,
        string? logo,
        string? resourceId,
        bool isOnlineInstall)
    {
        switch (packType)
        {
            case 0:
                LauncherCommon.Log("[ModPack] 整合包种类：CurseForge");
                return InstallPackCurseForge(
                    file,
                    archive,
                    archiveBaseFolder,
                    instanceName,
                    logo,
                    resourceId,
                    isOnlineInstall);

            case 1:
                LauncherCommon.Log("[ModPack] 整合包种类：HMCL");
                return InstallPackHmcl(file, archive, archiveBaseFolder);

            case 2:
                LauncherCommon.Log("[ModPack] 整合包种类：MMC");
                return InstallPackMmc(file, archive, archiveBaseFolder);

            case 3:
                LauncherCommon.Log("[ModPack] 整合包种类：MCBBS");
                return InstallPackMcbbs(file, archive, archiveBaseFolder, instanceName)!;

            case 4:
                LauncherCommon.Log("[ModPack] 整合包种类：Modrinth");
                return InstallPackModrinth(
                    file,
                    archive,
                    archiveBaseFolder,
                    instanceName,
                    logo,
                    resourceId,
                    isOnlineInstall);

            case 9:
                LauncherCommon.Log("[ModPack] 整合包种类：带启动器的压缩包");
                return InstallPackLauncherPack(file, archive, archiveBaseFolder);

            default:
                LauncherCommon.Log("[ModPack] 整合包种类：未能识别，假定为压缩包");
                return InstallPackCompress(file, archive);
        }
    }

    private static string _ResolveModpackInstanceName(string? instanceName, string defaultName)
    {
        if (instanceName is not null)
            return instanceName;

        instanceName = defaultName;

        if (!LauncherCommon.IsValidInstanceName(instanceName))
            instanceName = "";
        if (string.IsNullOrEmpty(instanceName))
            instanceName =
                CompUi.Current?.ShowInput(Lang.Text("Minecraft.Download.Modpack.InputInstanceName"))
                ?? "";
        return string.IsNullOrEmpty(instanceName)
            ? throw new CancelledException()
            : instanceName;
    }

    private static List<LoaderBase> _CreateModpackInstallLoaderList(
        List<LoaderBase> installLoaders,
        List<LoaderBase> mergeLoaders)
    {
        return
        [
            new LoaderCombo<string>(
                Lang.Text("Minecraft.Download.Modpack.Stage.ModpackInstall"),
                installLoaders)
            {
                show = false,
                block = false,
                ProgressWeight = installLoaders.Sum(l => l.ProgressWeight)
            },
            new LoaderCombo<string>(
                Lang.Text("Minecraft.Download.Modpack.Stage.GameInstall"),
                mergeLoaders)
            {
                show = false,
                ProgressWeight = mergeLoaders.Sum(l => l.ProgressWeight)
            }
        ];
    }

    private static void _FinalizeModpackInstance(
        string fileAddress,
        string instanceName,
        string? logo,
        string? resourceId,
        string source,
        string? modpackVersion)
    {
        var versionFolder =
            Path.Combine(GameFolders.mcFolderSelected!, "versions", instanceName)
            + Path.DirectorySeparatorChar;
        if (logo is not null && File.Exists(logo))
        {
            File.Copy(
                logo,
                Path.Combine(versionFolder, "PCL", "Logo.png"),
                true);
            States.Instance.LogoPath[versionFolder] = Path.Combine("PCL", "Logo.png");
            States.Instance.IsLogoCustom[versionFolder] = true;
            LauncherCommon.Log($"[ModPack] 已设置整合包 Logo：{logo}");
        }

        foreach (var target in new[]
                 {
                     Path.Combine(versionFolder, "原始整合包.zip"),
                     Path.Combine(versionFolder, "原始整合包.mrpack")
                 })
            if (File.Exists(target))
            {
                LauncherCommon.Log($"[ModPack] 删除原始整合包文件：{target}");
                File.Delete(target);
            }

        if (File.Exists(fileAddress) && Path.GetFileNameWithoutExtension(fileAddress) == "modpack")
        {
            LauncherCommon.Log($"[ModPack] 删除安装整合包文件：{fileAddress}");
            File.Delete(fileAddress);
        }

        if (modpackVersion is not null)
            States.Instance.ModpackVersion[versionFolder] = modpackVersion;
        States.Instance.ModpackSource[versionFolder] = source;
        States.Instance.ModpackId[versionFolder] = resourceId ?? "";
        try
        {
            var projects = Comp.CompRequest.GetCompProjectsByIds([resourceId ?? ""]);
            if (projects.Count == 0)
                return;
            States.Instance.CustomInfo[versionFolder] = projects.First().Description;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "[ModPack] 获取整合包描述文本失败");
        }
    }

    private static void ExtractModpackFiles(
        string installTemp,
        string fileAddress,
        LoaderBase loader,
        double progressIncrement)
    {
        var retryCount = 1;
        var encode = Encoding.GetEncoding("GB18030");
        var initialProgress = loader.Progress;

        while (true)
            try
            {
                loader.Progress = initialProgress;

                Directories.DeleteDirectory(installTemp);

                Files.ExtractFile(
                    fileAddress,
                    installTemp,
                    encode,
                    delta => loader.Progress += delta * progressIncrement);

                loader.Progress = initialProgress + progressIncrement;
                return;
            }
            catch (Exception ex)
            {
                LauncherCommon.Log(ex, $"第 {retryCount} 次解压尝试失败");

                if (ex is ArgumentException or IOException)
                {
                    encode = Encoding.UTF8;
                    LauncherCommon.Log("[ModPack] 已切换压缩包解压编码为 UTF8");
                }

                if (loader.LoadingState != LoadingState.Run)
                    return;

                retryCount++;

                if (retryCount <= 5)
                    Thread.Sleep((retryCount - 1) * 2000);
                else
                    throw new Exception("解压整合包文件失败", ex);
            }
    }

    /// <summary>从整合包的 override 目录复制文件，同时设置 PCL 的配置文件与版本隔离。 对路径末尾是否为路径分隔符没有要求。</summary>
    private static void CopyOverrideDirectory(
        string overridesFolder,
        string versionFolder,
        LoaderBase loader,
        double progressIncrement)
    {
        if (!overridesFolder.EndsWithF(Path.DirectorySeparatorChar.ToString()))
            overridesFolder += Path.DirectorySeparatorChar;
        if (!versionFolder.EndsWithF(Path.DirectorySeparatorChar.ToString()))
            versionFolder += Path.DirectorySeparatorChar;
        if (Directory.Exists(overridesFolder))
        {
            LauncherCommon.Log($"[ModPack] 处理整合包覆写文件夹：{overridesFolder} → {versionFolder}");
            Files.CopyDirectory(
                overridesFolder,
                versionFolder,
                delta => loader.Progress += delta * progressIncrement);
        }
        else
        {
            LauncherCommon.Log($"[ModPack] 整合包中没有覆写文件夹：{overridesFolder}");
            loader.Progress += progressIncrement;
        }

        var overridesIni = Path.Combine(overridesFolder, "PCL", "Setup.ini");
        var versionIni = Path.Combine(versionFolder, "PCL", "Setup.ini");
        if (File.Exists(overridesIni))
        {
            Ini.Write(overridesIni, "VersionArgumentIndie", 1.ToString());
            Ini.Write(overridesIni, "VersionArgumentIndieV2", true.ToString());
            Files.CopyFile(overridesIni, versionIni);
        }
        else
        {
            Ini.Write(versionIni, "VersionArgumentIndie", 1.ToString());
            Ini.Write(versionIni, "VersionArgumentIndieV2", true.ToString());
        }
    }
}