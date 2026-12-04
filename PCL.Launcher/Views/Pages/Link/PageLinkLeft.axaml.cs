using Avalonia.Controls;
using Avalonia.Layout;
using PCL.Navigation;
using PCL.UI.Controls;
using PCL.UI.Controls.Navigation;
using PCL.Views.Pages.Tools;
using PCL.Views.Shell;

namespace PCL.Views.Pages.Link;

/// <summary>联机页左栏：由页面描述生成 IPv6 / 联机大厅导航项，并附加樱花映射外链项。</summary>
public partial class PageLinkLeft : MyPageLeft
{
    private static readonly PageDescriptor Page = PageCatalog.RequirePage(PageIds.Link);
    private readonly List<(SubPageId Sub, MyListItem Item)> _items = [];
    private bool _isSynchronizing;

    public PageLinkLeft()
    {
        InitializeComponent();
        AnimatedControl = PanItem;
        BuildItems();
        AttachedToVisualTree += (_, _) =>
        {
            HiddenFeatureState.Changed += OnHiddenStateChanged;
            ApplyHiddenState();
        };
        DetachedFromVisualTree += (_, _) => HiddenFeatureState.Changed -= OnHiddenStateChanged;
    }

    public PageLinkLeftViewModel ViewModel { get; } = new();

    public event Action<SubPageId>? PageSelected;

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        ApplyHiddenState();
    }

    public override void OnNavigatedFrom()
    {
    }

    public void Select(SubPageId subPage)
    {
        ViewModel.Select(Page.NormalizeSubPage(subPage));
        _isSynchronizing = true;
        try
        {
            PageNavigationListBuilder.Select(_items, ViewModel.SelectedPage);
        }
        finally
        {
            _isSynchronizing = false;
        }

        ApplyHiddenState();
    }

    private void OnHiddenStateChanged()
    {
        BuildItems();
        Select(ViewModel.SelectedPage);
        ApplyHiddenState();
    }

    public void ApplyHiddenState()
    {
        var visible = Page
            .VisibleSubPages(HiddenFeatureState.ForceShow)
            .Select(item => item.Id)
            .ToHashSet();
        foreach (var (sub, item) in _items)
            item.IsVisible = visible.Contains(sub);
    }

    public static SubPageId FirstVisible()
    {
        return Page.FirstVisibleSubPage();
    }

    public static bool IsSubPageHidden(SubPageId subPage)
    {
        return Page.VisibleSubPages().All(item => item.Id != subPage);
    }

    private void BuildItems()
    {
        var result = PageNavigationListBuilder.Build(
            Page,
            PanItem,
            HiddenFeatureState.ForceShow,
            sub =>
            {
                if (_isSynchronizing) return;
                ViewModel.Select(sub);
                PageSelected?.Invoke(sub);
            },
            onRefresh: sub =>
            {
                Select(sub);
                PageSelected?.Invoke(sub);
                if (sub == SubPageIds.LinkEasyTier)
                    PageToolsGameLink.Current?.Reload();
                else if (sub == SubPageIds.LinkIpv6)
                    PageLinkIpv6.Current?.Reload();
                else if (sub == SubPageIds.LinkTerracotta)
                    PageLinkTerracotta.Current?.Reload();
            });
        _items.Clear();
        _items.AddRange(result.Items);
        BuildSakuraItem();
    }

    private void BuildSakuraItem()
    {
        var sakura = new MyListItem
        {
            Type = MyListItem.CheckType.Clickable,
            IsScaleAnimationEnabled = false,
            MinPaddingRight = 35,
            Height = 36d,
            VerticalAlignment = VerticalAlignment.Top,
            SvgIcon = "lucide/external-link"
        };
        sakura.SetLocalizedValue(MyListItem.TitleProperty, "Link.Left.Sakura");
        sakura.SetLocalizedValue(ToolTip.TipProperty, "Link.Left.Sakura.ToolTip");
        sakura.Click += (_, _) =>
            LauncherUi.Interaction?.OpenWebsite("https://www.natfrp.com/");
        PanItem.Children.Add(sakura);
    }
}