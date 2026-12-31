using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Services;
using GambaWhere.Models;
using GambaWhere.Services;

namespace GambaWhere.Actions;

public sealed class PlayerTargeter
{
    private const string ChatSourceTag = "Gamba Where";

    private readonly ITargetManager _targetManager;
    private readonly PlayerInfoService _playerInfo;
    private readonly IChatGui _chatGui;

    public PlayerTargeter(ITargetManager targetManager, PlayerInfoService playerInfo, IChatGui chatGui)
    {
        _targetManager = targetManager;
        _playerInfo = playerInfo;
        _chatGui = chatGui;
    }

    public PlayerIdentity? CurrentTarget()
    {
        if (_targetManager.Target is not IPlayerCharacter character)
            return null;

        return PlayerInfoService.IdentityOf(character);
    }

    public void Target(PlayerIdentity player)
    {
        var character = _playerInfo.FindNearby(player);
        if (character == null)
        {
            _chatGui.PrintError($"{player.Name} is not close enough to target.", ChatSourceTag);
            return;
        }

        _targetManager.Target = character;
    }
}
