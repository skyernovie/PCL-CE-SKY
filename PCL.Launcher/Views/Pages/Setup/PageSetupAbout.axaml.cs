using Avalonia.Controls;
using Avalonia.Input;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Setup;

public partial class PageSetupAbout : MyPageRight
{
    public PageSetupAbout()
    {
        InitializeComponent();
        PanScroll = PanBack;
        DataContext = ViewModel;

        ItemAboutPcl.Title = Basics.Metadata.Name;
        ItemAboutPcl.Info = ViewModel.AboutInfo;

        ItemHomepage.Info = LauncherInfo.HomeUrl;
        BtnHomepage.Click += (_, _) => Basics.OpenPath(LauncherInfo.HomeUrl);

        ItemStreamer.Title = LauncherInfo.StreamerName;
        ItemStreamer.Info = Lang.Text("Setup.About.Streamer.Info") + " · " + LauncherInfo.StreamerUrl;
        BtnStreamerSite.Click += (_, _) => Basics.OpenPath(LauncherInfo.StreamerUrl);

        BtnGitHubHome.Click += (_, _) => Basics.OpenPath("https://github.com/skyernovie/PCL-CE-SKY");
    }

    public PageSetupAboutViewModel ViewModel { get; } = new();

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
    }

    public override void OnNavigatedFrom()
    {
    }

    private async void ImgPCLLogo_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        try
        {
            await ViewModel.HandleLogoClickAsync(sender);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "处理 Logo 点击失败");
        }
    }
}
