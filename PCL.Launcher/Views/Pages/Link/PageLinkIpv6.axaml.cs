using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using PCL.Core.App.Localization;
using PCL.Core.UI.Hints;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Link;

/// <summary>IPv6 公网联机页：实测结论 + 地址复制 + 世界发现 + 防火墙一键放行。</summary>
public partial class PageLinkIpv6 : MyPageRight
{
    private readonly MyHint _hintStatus;

    public PageLinkIpv6()
    {
        InitializeComponent();
        PanScroll = PanContent;
        DataContext = ViewModel;
        Current = this;

        _hintStatus = this.FindControl<MyHint>("HintStatus")!;
        _hintStatus.Theme = (MyHint.Themes)ViewModel.StatusHintThemeIndex;

        this.FindControl<MyButton>("BtnReprobe")!.Click += (_, _) =>
            _ = ViewModel.RunProbeAsync();
        this.FindControl<MyButton>("BtnCopyConnection")!.Click += (_, _) =>
            _ = _CopyAsync(ViewModel.ConnectionAddress, "Link.Ipv6.Connection.Copied");
        this.FindControl<MyButton>("BtnScanWorlds")!.Click += (_, _) =>
            _ = ViewModel.ScanWorldsAsync();
        this.FindControl<MyButton>("BtnFixFirewall")!.Click += (_, _) =>
            _ = ViewModel.FixFirewallAsync();

        ViewModel.Addresses.CollectionChanged += (_, _) => RebuildAddresses();
        ViewModel.Worlds.CollectionChanged += (_, _) => RebuildWorlds();
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ViewModel.StatusHintThemeIndex))
                _hintStatus.Theme = (MyHint.Themes)ViewModel.StatusHintThemeIndex;
        };

        Loaded += (_, _) => ViewModel.Reload();
        Unloaded += (_, _) => ViewModel.CancelPending();
    }

    public static PageLinkIpv6? Current { get; private set; }

    public PageLinkIpv6ViewModel ViewModel { get; } = new();

    public void Reload()
    {
        ViewModel.Reload();
    }

    private void RebuildAddresses()
    {
        var panel = this.FindControl<StackPanel>("PanAddresses")!;
        panel.Children.Clear();
        foreach (var item in ViewModel.Addresses)
        {
            var info = item.OutboundOk
                ? $"{item.InterfaceName} · {Lang.Text("Link.Ipv6.Address.Latency", item.LatencyMs)}"
                : item.FailReason ?? "";
            if (item is { OutboundOk: true, EchoMatches: false })
                info += $" · {Lang.Text("Link.Ipv6.Probe.EchoMismatch")}";

            var row = new MyListItem
            {
                Type = MyListItem.CheckType.Clickable,
                Title = item.Address,
                Info = info,
                SvgIcon = "lucide/globe",
                IsScaleAnimationEnabled = false,
                Opacity = item.OutboundOk ? 1d : 0.55d
            };
            row.Click += (_, _) => ViewModel.SelectedAddress = item;

            if (item.OutboundOk)
            {
                var copy = new MyIconButton
                {
                    SvgIcon = "lucide/copy",
                    LogoScale = 0.9d
                };
                copy.SetLocalizedValue(ToolTip.TipProperty, "Link.Ipv6.Address.Copy");
                copy.Click += (_, _) =>
                    _ = _CopyAsync(item.Address, "Link.Ipv6.Address.Copied");
                row.Buttons = [copy];
            }

            panel.Children.Add(row);
        }
    }

    private void RebuildWorlds()
    {
        var panel = this.FindControl<StackPanel>("PanWorlds")!;
        panel.Children.Clear();
        foreach (var world in ViewModel.Worlds)
        {
            var row = new MyListItem
            {
                Type = MyListItem.CheckType.Clickable,
                Title = world.Name,
                Info = world.Port.ToString(),
                SvgIcon = "lucide/ethernet-port",
                IsScaleAnimationEnabled = false
            };
            row.Click += (_, _) => ViewModel.UseWorld(world);
            panel.Children.Add(row);
        }
    }

    private async Task _CopyAsync(string text, string successKey)
    {
        if (string.IsNullOrEmpty(text)
            || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            HintService.Show(Hints.Warning(Lang.Text("Link.Ipv6.Connection.Hint")));
            return;
        }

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