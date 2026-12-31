using System;
using System.Text;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;
using GambaWhere.Alerting;
using GambaWhere.Config;
using GambaWhere.Services;

namespace GambaWhere.Events;

public sealed class PlayerAlertContextMenu : IDisposable
{
    private const string MenuLabel = "Add to Gamba Where Alerts";
    private const string WatchedHostsRuleName = "Watched Hosts";
    private const string ChatSourceTag = "Gamba Where";
    private const ushort PurplePrefix = 541;

    private readonly IContextMenu _contextMenu;
    private readonly Configuration _config;
    private readonly IChatGui _chatGui;
    private readonly PlayerInfoService _playerInfo;

    public PlayerAlertContextMenu(
        IContextMenu contextMenu,
        Configuration config,
        IChatGui chatGui,
        PlayerInfoService playerInfo)
    {
        _contextMenu = contextMenu;
        _config = config;
        _chatGui = chatGui;
        _playerInfo = playerInfo;

        _contextMenu.OnMenuOpened += OnMenuOpened;
    }

    private void OnMenuOpened(IMenuOpenedArgs args)
    {
        if (args.MenuType != ContextMenuType.Default) return;
        if (args.Target is not MenuTargetDefault target) return;
        if (!IsPlayerTarget(args, target)) return;

        var name = CleanName(target.TargetName);
        if (name.Length == 0) return;

        var world = target.TargetHomeWorld.RowId != 0 ? target.TargetHomeWorld.Value.Name.ToString() : null;
        if (string.IsNullOrWhiteSpace(world)) world = null;

        var characterName = world == null ? name : $"{name} {world}";

        if (string.Equals(characterName, _playerInfo.GetCharacterName(), StringComparison.OrdinalIgnoreCase))
            return;

        if (HostNameMatcher.IsWatched(_config.Alerts, characterName))
            return;

        args.AddMenuItem(new MenuItem
        {
            Name = new SeString(new TextPayload(MenuLabel)),
            PrefixChar = 'G',
            PrefixColor = PurplePrefix,
            OnClicked = _ => AddWatchedHost(name, world),
        });
    }

    private void AddWatchedHost(string name, string? world)
    {
        var rule = _config.Alerts.Find(r => string.Equals(r.Name, WatchedHostsRuleName, StringComparison.OrdinalIgnoreCase));
        if (rule == null)
        {
            rule = new AlertRule { Name = WatchedHostsRuleName };
            _config.Alerts.Add(rule);
        }

        rule.HostNames.Add(HostNameMatcher.BuildEntry(name, world));
        _config.Save();

        _chatGui.Print($"Added {name} ({world ?? HostNameMatcher.AnyWorld}) to Gamba Where alerts.", ChatSourceTag);
    }

    private static string CleanName(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return string.Empty;

        var builder = new StringBuilder(name.Length);

        foreach (var ch in name)
        {
            if (char.IsLetter(ch) || char.IsWhiteSpace(ch) || ch == '\'' || ch == '-')
                builder.Append(ch);
        }

        return builder.ToString().Trim();
    }

    private static bool IsPlayerTarget(IMenuOpenedArgs args, MenuTargetDefault target)
    {
        if (args.AddonName == "ChatLog")
            return target.TargetContentId != 0 && !string.IsNullOrEmpty(target.TargetName);

        return args.AddonName == null && target.TargetObject?.ObjectKind == ObjectKind.Pc;
    }

    public void Dispose()
    {
        _contextMenu.OnMenuOpened -= OnMenuOpened;
    }
}
