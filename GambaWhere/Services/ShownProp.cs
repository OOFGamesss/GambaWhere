using Dalamud.Plugin.Services;
using PropKit.Props;
using PropKit.Sound;

namespace GambaWhere.Services;

public sealed class ShownProp
{
    private readonly PropActor? _actor;
    private readonly MachineActor? _machine;

    public ShownProp(
        string key,
        string sessionCheck,
        PlacedProp prop,
        PropKind kind,
        CustomModels customModels,
        IDataManager dataManager,
        IPluginLog log)
    {
        Key = key;
        SessionCheck = sessionCheck;
        Prop = prop;
        ModelCount = kind.PartCount;

        if (kind.HasParts)
            _machine = new MachineActor(kind, customModels, dataManager, log);
        else
            _actor = new PropActor(kind, customModels, dataManager, log);
    }

    public string Key { get; }

    public string SessionCheck { get; }

    public PlacedProp Prop { get; set; }

    public int ModelCount { get; }

    public bool HasMovingParts => _machine != null;

    public bool IsShowingStandIn => _machine?.IsShowingStandIn ?? _actor!.IsShowingStandIn;

    public void Show(float elapsed, bool isAnimated)
    {
        if (_machine != null)
            _machine.Show(Prop, elapsed, isAnimated);
        else
            _actor!.Show(Prop.Position, Prop.CurrentYaw, Prop.Size);
    }

    public void Hide()
    {
        _machine?.Hide();
        _actor?.Hide();
    }

    public HeardProp Hear() => new(Key, Prop, _machine?.Motion);

    public bool HasLanded(int ball) => _machine?.Motion is not { } motion || motion.HasLanded(ball);
}
