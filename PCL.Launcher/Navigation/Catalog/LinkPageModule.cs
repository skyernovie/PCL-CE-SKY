using Microsoft.Extensions.DependencyInjection;
using PCL.Core.App;
using PCL.Views.Pages.Link;
using PCL.Views.Pages.Tools;
using PCL.Views.Shell;
using static PCL.Navigation.PageDescriptorFactory;

namespace PCL.Navigation.Catalog;

public sealed class LinkPageModule : IPageModule
{
    private static SubPageDescriptor[] LinkSubPages { get; } =
    [
        Sub(
            PageIds.Link,
            SubPageIds.LinkIpv6,
            "Link.Left.Ipv6",
            "lucide/globe",
            "methods",
            0,
            (sp, _) => ActivatorUtilities.CreateInstance<PageLinkIpv6>(sp),
            () => !Config.Preference.Hide.LinkIpv6,
            true),
        Sub(
            PageIds.Link,
            SubPageIds.LinkEasyTier,
            "Tools.Left.Lobby",
            "lucide/link-2",
            "methods",
            1,
            (sp, _) => ActivatorUtilities.CreateInstance<PageToolsGameLink>(sp),
            () => !Config.Preference.Hide.LinkEasyTier,
            true),
        Sub(
            PageIds.Link,
            SubPageIds.LinkTerracotta,
            "Link.Left.Terracotta",
            "lucide/network",
            "methods",
            2,
            (sp, _) => ActivatorUtilities.CreateInstance<PageLinkTerracotta>(sp),
            () => !Config.Preference.Hide.LinkTerracotta,
            true)
    ];

    public IReadOnlyList<PageDescriptor> Pages { get; } =
    [
        new(
            PageIds.Link,
            "Main.Tab.Link",
            "lucide/bubbles",
            MainTab.Link,
            150d,
            SubPageIds.LinkIpv6,
            [
                new PageGroupDescriptor("methods", "Link.Left.Group", 0)
            ],
            LinkSubPages,
            (sp, descriptor) => ActivatorUtilities.CreateInstance<LinkPageHost>(sp, descriptor))
    ];

    public IReadOnlyList<MainTabDescriptor> MainTabs { get; } =
    [
        new(
            MainTab.Link,
            PageIds.Link,
            "Main.Tab.Link",
            "lucide/bubbles",
            3)
        {
            IsVisible = () => HiddenFeatureState.ForceShow
                || !Config.Preference.Hide.PageLink
        }
    ];
}