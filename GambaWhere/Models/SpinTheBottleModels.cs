using System.Collections.Generic;

namespace GambaWhere.Models;

public enum BottlePhase
{
    Announcing,
    Joining,
    Ready,
    Spinning,
    Landed,
}

public enum BottleTurn
{
    None,
    Spin,
    Ask,
}

public enum PromptChannel
{
    Say,
    Yell,
    Shout,
    Party,
    Alliance,
    FreeCompany,
}

public sealed record BottleState
{
    public string Salt { get; init; } = "";

    public string Host { get; init; } = "";

    public BottlePhase Phase { get; init; } = BottlePhase.Ready;

    public double JoiningSecondsLeft { get; init; }

    public bool HostSpinsOnly { get; init; }

    public IReadOnlyList<string> Roster { get; init; } = [];

    public string Asker { get; init; } = "";

    public string Answerer { get; init; } = "";

    public string Spinner { get; init; } = "";

    public int SpinNumber { get; init; }

    public int Roll { get; init; }

    public double SecondsSpinning { get; init; }

    public double SpinSeconds { get; init; }

    public BottleResult? Result { get; init; }

    public BottlePrompts? Prompts { get; init; }

    public double AgeSeconds { get; init; }
}

public sealed record BottleResult
{
    public string Spinner { get; init; } = "";

    public string NextSpinner { get; init; } = "";

    public string Asker { get; init; } = "";

    public string Landed { get; init; } = "";

    public int Roll { get; init; }

    public int LandedNumber { get; init; }
}

public sealed record BottlePrompts
{
    public PromptChannel? Channel { get; init; }

    public string Prefix { get; init; } = "";

    public string Spill { get; init; } = "";

    public string Shake { get; init; } = "";

    public string Pop { get; init; } = "";
}

public sealed record BottleFindRequest(string Code);

public sealed record BottleFindReply(string? SessionId);

public sealed record BottleJoinRequest(string SessionId, string Player);

public sealed record BottleJoinReply(string? Status, string? Ticket);

public sealed record BottleLeaveRequest(string SessionId, string Player, string Ticket);

public sealed record BottleLeaveReply(bool Leaving);
