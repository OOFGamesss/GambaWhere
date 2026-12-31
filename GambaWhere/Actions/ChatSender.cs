using System;
using Dalamud.Plugin.Services;
using ECommons.Automation;

namespace GambaWhere.Actions;

public sealed class ChatSender
{
    private const string ChatSourceTag = "Gamba Where";

    private readonly IChatGui _chatGui;
    private readonly IPluginLog _log;

    public ChatSender(IChatGui chatGui, IPluginLog log)
    {
        _chatGui = chatGui;
        _log = log;
    }

    public void Send(string command)
    {
        try
        {
            Chat.ExecuteCommand(command);
        }
        catch (Exception exception)
        {
            _log.Error(exception, "Could not post a line the player asked for");
            _chatGui.PrintError("That could not be posted. Type it in chat instead.", ChatSourceTag);
        }
    }
}
