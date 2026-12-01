using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Platform;
using Avalonia.Threading;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.UI;
using PCL.Core.UI.Hints;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Setup;

public partial class PageSetupLauncherLanguage : MyPageRight, ISetupResetPage
{
    private bool _loaded;

    public PageSetupLauncherLanguage()
    {
        InitializeComponent();
        PanScroll = PanBack;
        DataContext = ViewModel;
        LabBannerTitle.FontFamily = LaunchFonts.BannerFont;

        ViewModel.ReloadRequested += OnReloadRequested;
        BtnTranslateWebsite.Click += (_, _) =>
            Basics.OpenPath("https://translate.pclc.cc/projects/pcl-ce/");
        BtnExportLanguage.Click += async (_, _) => await ExportLanguageAsync();
        BtnImportLanguage.Click += async (_, _) => await ImportLanguageAsync();
        BtnRemoveCustomLanguage.Click += (_, _) => RemoveCustomLanguage();

        Loaded += (_, _) =>
        {
            if (_loaded) return;
            _loaded = true;
            Reload();
        };
    }

    public PageSetupLauncherLanguageViewModel ViewModel { get; } = new();

    public void Reset()
    {
        var wasSynchronizing = ViewModel.IsSynchronizing;
        ViewModel.IsSynchronizing = true;
        try
        {
            Config.Preference.Localization.LanguageConfig.SetDefaultValue();
            Config.Preference.Localization.FormatCultureConfig.SetDefaultValue();
            LocalizationService.ApplyFromConfig();
            HintService.Show(Hints.Success(Lang.Text("Setup.Language.Reset.Success"), false));
            Reload();
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "重置语言设置失败",
                LauncherLogLevel.Msgbox,
                userSummary: Lang.Text("Setup.Error.OperationFailed"));
        }
        finally
        {
            ViewModel.IsSynchronizing = wasSynchronizing;
        }
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
        if (_loaded) Reload();
    }

    public override void OnNavigatedFrom()
    {
    }

    public void Reload()
    {
        var wasSynchronizing = ViewModel.IsSynchronizing;
        ViewModel.IsSynchronizing = true;
        try
        {
            ReloadLanguageCombo();
            ReloadFormatCultureCombo();
            ViewModel.Reload();
        }
        finally
        {
            ViewModel.IsSynchronizing = wasSynchronizing;
        }
    }

    private void OnReloadRequested()
    {
        if (_loaded)
            Dispatcher.UIThread.Post(Reload);
    }

    /// <summary>导出当前所选语言的内置语言文件。</summary>
    private async Task ExportLanguageAsync()
    {
        try
        {
            var languageCode = (ComboUiLanguage.SelectedItem as MyComboBoxItem)?.Tag?.ToString();
            if (string.IsNullOrWhiteSpace(languageCode)
                || string.Equals(languageCode, LocalizationService.Auto, StringComparison.OrdinalIgnoreCase))
                languageCode = LocalizationService.ResolveLanguage(LocalizationService.Auto).Code;

            var savePath = await SystemDialogs.SelectSaveFileAsync(
                Lang.Text("Setup.Language.Export.Title"),
                $"{languageCode}.axaml",
                Lang.Text("Setup.Language.FileFilter"),
                Basics.ExecutableDirectory);
            if (string.IsNullOrWhiteSpace(savePath)) return;

            var assemblyName = typeof(LocalizationBackend).Assembly.GetName().Name;
            await using var source = AssetLoader.Open(
                new Uri($"avares://{assemblyName}/Localization/Languages/{languageCode}.axaml"));
            await using var target = File.Create(savePath);
            await source.CopyToAsync(target);
            HintService.Show(Hints.Success(Lang.Text("Setup.Language.Export.Success")));
            Basics.OpenPath(savePath);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "导出语言文件失败",
                LauncherLogLevel.Msgbox,
                userSummary: Lang.Text("Setup.Language.Export.Failed"));
        }
    }

    /// <summary>导入用户自定义的语言文件并立即生效。</summary>
    private async Task ImportLanguageAsync()
    {
        var filePath = await SystemDialogs.SelectFileAsync(
            Lang.Text("Setup.Language.FileFilter"),
            Lang.Text("Setup.Language.Import.Title"),
            Basics.ExecutableDirectory);
        if (string.IsNullOrWhiteSpace(filePath)) return;

        try
        {
            CustomLanguage.Import(filePath);
            LocalizationService.NotifyLanguageChanged();
            HintService.Show(Hints.Success(Lang.Text("Setup.Language.Import.Success")));
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "导入语言文件失败",
                LauncherLogLevel.Msgbox,
                userSummary: Lang.Text("Setup.Language.Import.Failed"));
        }
    }

    private static void RemoveCustomLanguage()
    {
        CustomLanguage.Remove();
        LocalizationService.NotifyLanguageChanged();
        HintService.Show(Hints.Success(Lang.Text("Setup.Language.Custom.Remove.Success"), false));
    }

    private void ReloadLanguageCombo()
    {
        ComboUiLanguage.Items.Clear();
        var autoLanguage = LocalizationService.ResolveLanguage(LocalizationService.Auto);
        var autoItem = new MyComboBoxItem
        {
            Tag = LocalizationService.Auto,
            FontFamily = LaunchFonts.BuildRepresentativeFontFamily(autoLanguage)
        };
        autoItem.Bind(
            ContentControl.ContentProperty,
            new Binding(nameof(PageSetupLauncherLanguageViewModel.AutoLanguageText))
            {
                Source = ViewModel
            });
        ComboUiLanguage.Items.Add(autoItem);
        foreach (var language in LocalizationService.SupportedLanguages)
            ComboUiLanguage.Items.Add(
                new MyComboBoxItem
                {
                    Content = language.NativeName,
                    Tag = language.Code,
                    FontFamily = LaunchFonts.BuildRepresentativeFontFamily(language)
                });

        var configValue = PageSetupLauncherLanguageViewModel.NormalizeConfigValue(
            Config.Preference.Localization.Language);
        ComboUiLanguage.SelectedIndex =
            PageSetupLauncherLanguageViewModel.ResolveLanguageIndex(configValue);
    }

    private void ReloadFormatCultureCombo()
    {
        ComboUiFormatCulture.Items.Clear();
        var autoItem = new MyComboBoxItem
        {
            Tag = LocalizationService.Auto
        };
        autoItem.SetLocalizedValue(
            ContentControl.ContentProperty,
            "Setup.Language.FormatCulture.Auto");
        ComboUiFormatCulture.Items.Add(autoItem);
        var followLanguageItem = new MyComboBoxItem
        {
            Tag = LocalizationService.FormatCultureFollowLanguage
        };
        followLanguageItem.SetLocalizedValue(
            ContentControl.ContentProperty,
            "Setup.Language.FormatCulture.FollowLanguage");
        ComboUiFormatCulture.Items.Add(followLanguageItem);

        foreach (var culture in PageSetupLauncherLanguageViewModel.GetBuiltInFormatCultures())
            ComboUiFormatCulture.Items.Add(
                new MyComboBoxItem
                {
                    Content = culture.NativeName,
                    Tag = culture.Name
                });

        var configValue = PageSetupLauncherLanguageViewModel.NormalizeConfigValue(
            Config.Preference.Localization.FormatCulture);
        if (!IsFormatCultureItemExisting(configValue)
            && PageSetupLauncherLanguageViewModel.TryGetCulture(configValue, out var customCulture))
            ComboUiFormatCulture.Items.Add(
                new MyComboBoxItem
                {
                    Content = customCulture.NativeName,
                    Tag = customCulture.Name
                });

        ComboUiFormatCulture.SelectedIndex =
            PageSetupLauncherLanguageViewModel.ResolveFormatCultureIndex(configValue);
    }

    private bool IsFormatCultureItemExisting(string tag)
    {
        return ComboUiFormatCulture
            .Items.OfType<MyComboBoxItem>()
            .Any(item => string.Equals(
                item.Tag?.ToString(),
                tag,
                StringComparison.OrdinalIgnoreCase));
    }
}