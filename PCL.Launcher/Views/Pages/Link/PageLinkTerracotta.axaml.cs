using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using PCL.Core.App.Localization;
using PCL.Core.UI.Hints;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Link;

/// <summary>
/// 陶瓦联机页：通过官方核心的本机接口创建或加入房间。
/// 界面显著标注 Terracotta 的作者与许可，符合其 AGPL 例外条款中的署名要求。
/// </summary>
public partial class PageLinkTerracotta : MyPageRight
{
    private const string RepositoryUrl = "https://github.com/burningtnt/Terracotta";
    private const string LicenseUrl = "https://github.com/burningtnt/Terracotta/blob/master/LICENSE";

    public PageLinkTerracotta()
    {
        InitializeComponent();
        PanScroll = PanContent;
        DataContext = ViewModel;
        Current = this;

        this.FindControl<MyButton>("BtnCreate")!.Click += (_, _) => _ = ViewModel.CreateRoomAsync();
        this.FindControl<MyButton>("BtnJoin")!.Click += (_, _) => _ = ViewModel.JoinRoomAsync();
        this.FindControl<MyButton>("BtnLeave")!.Click += (_, _) => _ = ViewModel.LeaveRoomAsync();
        this.FindControl<MyButton>("BtnCopyRoom")!.Click += (_, _) =>
            _ = _CopyAsync(ViewModel.RoomCode, "Link.Terracotta.Copied");
        this.FindControl<MyButton>("BtnCopyUrl")!.Click += (_, _) =>
            _ = _CopyAsync(ViewModel.DirectUrl, "Link.Terracotta.Copied");
        this.FindControl<MyTextButton>("BtnRepository")!.Click += (_, _) =>
            LauncherUi.Interaction?.OpenWebsite(RepositoryUrl);
        this.FindControl<MyTextButton>("BtnLicense")!.Click += (_, _) =>
            LauncherUi.Interaction?.OpenWebsite(LicenseUrl);

        Loaded += (_, _) => ViewModel.Reload();
        Unloaded += (_, _) => ViewModel.StopPolling();
    }

    public static PageLinkTerracotta? Current { get; private set; }

    public PageLinkTerracottaViewModel ViewModel { get; } = new();

    public void Reload()
    {
        ViewModel.Reload();
    }

    private async Task _CopyAsync(string text, string successKey)
    {
        if (string.IsNullOrEmpty(text)
            || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            return;

        try
        {
            await clipboard.SetTextAsync(text);
            HintService.Show(Hints.Success(Lang.Text(successKey)));
        }
        catch (Exception ex)
        {
            HintService.Show(Hints.Error(ex.Message));
        }
    }
}
