using System;
using System.Text.Json;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using GambaWhere.Models;
using GambaWhere.Utility;
using PropKit.Web;

namespace GambaWhere.API;

public sealed class SpinTheBottleClient : IDisposable
{
    private const string LiveAddress = "https://api.oofgames.fyi/v1/minigames-emporium/";
    private const string SocketPath = "ws/stb";
    private const string SessionHeader = "X-Session-Id";
    private const string StateType = "state";
    private const string EndedType = "session_ended";

    private readonly IPluginLog _log;
    private readonly ServiceClient _service;

    public SpinTheBottleClient(string customAddress, IPluginLog log)
    {
        _log = log;
        _service = new ServiceClient(ServiceAddress.Choose(customAddress, LiveAddress), log);
    }

    public Task<ServiceReply<BottleFindReply>> FindByCodeAsync(string code) =>
        _service.PostAsync<BottleFindReply>("stb/find/code", new BottleFindRequest(code));

    public Task<ServiceReply<BottleJoinReply>> JoinAsync(string sessionId, string player) =>
        _service.PostAsync<BottleJoinReply>("stb/session/join", new BottleJoinRequest(sessionId, player));

    public Task<ServiceReply<BottleLeaveReply>> LeaveAsync(string sessionId, string player, string ticket) =>
        _service.PostAsync<BottleLeaveReply>("stb/session/leave", new BottleLeaveRequest(sessionId, player, ticket));

    public LiveSocket<BottleState> Follow(string sessionId)
    {
        var address = ServiceAddress.ForSocket(_service.Address, SocketPath);
        var socket = new LiveSocket<BottleState>(address, SessionHeader, sessionId, ReadMessage, _log);
        socket.Start();
        return socket;
    }

    private static LiveMessage<BottleState>? ReadMessage(JsonElement message)
    {
        if (!message.TryGetProperty("type", out var type) || !message.TryGetProperty("data", out var data))
            return null;

        if (type.ValueEquals(EndedType))
            return new LiveMessage<BottleState>(null, ReadReason(data), DateTime.Now);

        if (!type.ValueEquals(StateType))
            return null;

        var state = data.Deserialize<BottleState>(ServiceJson.Options);
        if (state == null || !BottleStateCheck.IsSafe(state))
            return null;

        return new LiveMessage<BottleState>(state, "", DateTime.Now);
    }

    private static string ReadReason(JsonElement data)
    {
        var hasReason = data.TryGetProperty("reason", out var reason) && reason.ValueKind == JsonValueKind.String;
        var text = hasReason ? reason.GetString() : null;
        return string.IsNullOrEmpty(text) ? EndedType : text;
    }

    public void Dispose() => _service.Dispose();
}
