using CommunityToolkit.Mvvm.ComponentModel;
using PCL.Core.ViewModel;
using PCL.Navigation;

namespace PCL;

/// <summary>联机页面左侧导航栏的视图模型。</summary>
public partial class PageLinkLeftViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial SubPageId SelectedPage { get; set; } = SubPageIds.LinkIpv6;

    public static SubPageId FirstVisible()
    {
        return PageCatalog.RequirePage(PageIds.Link).FirstVisibleSubPage();
    }

    public void Select(SubPageId subPage)
    {
        SelectedPage = subPage;
    }
}