using System;
using System.Collections.Generic;
using System.Text.Json;

namespace PCL.Core.Link.Terracotta;

/// <summary>陶瓦联机房间状态。</summary>
public enum TerracottaPhase
{
    Unknown,
    Waiting,
    HostScanning,
    HostStarting,
    HostOk,
    GuestConnecting,
    GuestStarting,
    GuestOk,
    Exception
}

/// <summary>房间成员。</summary>
public sealed record TerracottaProfile(string Name, string Kind)
{
    /// <summary>成员身份是否为房主。</summary>
    public bool IsHost => string.Equals(Kind, "HOST", StringComparison.OrdinalIgnoreCase);
}

/// <summary>陶瓦 <c>/state</c> 的一次快照。仅保留界面需要的字段。</summary>
public sealed record TerracottaSnapshot(
    TerracottaPhase Phase,
    long Index,
    string? Room,
    string? Url,
    string? Difficulty,
    int? ExceptionType,
    IReadOnlyList<TerracottaProfile> Profiles)
{
    /// <summary>是否处于空闲状态（未开房也未加入）。</summary>
    public bool IsIdle => Phase == TerracottaPhase.Waiting;

    /// <summary>房主端是否已就绪。</summary>
    public bool IsHostReady => Phase == TerracottaPhase.HostOk;

    /// <summary>加入方是否已就绪。</summary>
    public bool IsGuestReady => Phase == TerracottaPhase.GuestOk;

    /// <summary>解析 <c>/state</c> 返回的 JSON；格式不符时抛出 <see cref="FormatException" />。</summary>
    public static TerracottaSnapshot Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var state = root.TryGetProperty("state", out var stateNode) ? stateNode.GetString() : null;
        var phase = state switch
        {
            "waiting" => TerracottaPhase.Waiting,
            "host-scanning" => TerracottaPhase.HostScanning,
            "host-starting" => TerracottaPhase.HostStarting,
            "host-ok" => TerracottaPhase.HostOk,
            "guest-connecting" => TerracottaPhase.GuestConnecting,
            "guest-starting" => TerracottaPhase.GuestStarting,
            "guest-ok" => TerracottaPhase.GuestOk,
            "exception" => TerracottaPhase.Exception,
            _ => TerracottaPhase.Unknown
        };

        var profiles = new List<TerracottaProfile>();
        if (root.TryGetProperty("profiles", out var profilesNode)
            && profilesNode.ValueKind == JsonValueKind.Array)
            foreach (var item in profilesNode.EnumerateArray())
                profiles.Add(new TerracottaProfile(
                    item.TryGetProperty("name", out var name) ? name.GetString() ?? "" : "",
                    item.TryGetProperty("kind", out var kind) ? kind.GetString() ?? "" : ""));

        return new TerracottaSnapshot(
            phase,
            root.TryGetProperty("index", out var index) && index.TryGetInt64(out var value) ? value : 0,
            root.TryGetProperty("room", out var room) ? room.GetString() : null,
            root.TryGetProperty("url", out var url) ? url.GetString() : null,
            root.TryGetProperty("difficulty", out var difficulty) ? difficulty.GetString() : null,
            root.TryGetProperty("type", out var type) && type.TryGetInt32(out var typeValue) ? typeValue : null,
            profiles);
    }
}
