using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Platform;
using PCL.Core.UI.Hints;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Setup;

/// <summary>
/// 反馈页：本启动器没有反馈平台，问题与日志统一通过 QQ 邮箱收集。 邮箱地址与日志位置提示由本页直接展示。
/// </summary>
public partial class PageSetupFeedback : MyPageRight
{
    private const string FeedbackEmail = "zhcool520@qq.com";

    public PageSetupFeedback()
    {
        InitializeComponent();
        PanScroll = PanBack;

        TxtEmail.Text = FeedbackEmail;
        BtnCopyEmail.Click += (_, _) => _ = CopyEmailAsync();
        BtnSendEmail.Click += (_, _) => Basics.OpenPath($"mailto:{FeedbackEmail}");
        BtnOpenLogFolder.Click += (_, _) => PageSetupLogViewModel.OpenLogDirectory();
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
    }

    public override void OnNavigatedFrom()
    {
    }

    private static async Task CopyEmailAsync()
    {
        if (ApplicationRuntime.GetService<IClipboardService>() is not { } clipboard)
        {
            HintService.Show(Hints.Error(Lang.Text("Common.Hint.CopyFailed")));
            return;
        }

        await clipboard.SetTextAsync(FeedbackEmail);
        HintService.Show(Hints.Success(Lang.Text("Common.Hint.Copied")));
    }
}
