using System;
using System.Collections.Generic;
using GambaWhere.Models;

namespace GambaWhere.Services;

public interface IPropGame : IDisposable
{
    string SessionCheck { get; }

    string Title { get; }

    string HostName { get; }

    PropGameStage Stage { get; }

    bool HasStarted { get; }

    bool IsYourTurn { get; }

    string ClosingText { get; }

    void Update();

    void LearnNames(IReadOnlyList<string> names);

    void Leave();
}
