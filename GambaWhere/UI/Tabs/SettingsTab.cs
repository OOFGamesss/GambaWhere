using Dalamud.Plugin.Services;
using GambaWhere.Config;
using GambaWhere.Services;

namespace GambaWhere.UI.Tabs;

public partial class SettingsTab
{
    private readonly Configuration _config;
    private readonly ImageService _imageService;
    private readonly IPluginLog _log;
    private readonly SessionPillOverlay _pillOverlay;
    private readonly ScheduledSessionOverlay _scheduledOverlay;

    public SettingsTab(
        Configuration config,
        ImageService imageService,
        IPluginLog log,
        SessionPillOverlay pillOverlay,
        ScheduledSessionOverlay scheduledOverlay)
    {
        _config = config;
        _imageService = imageService;
        _log = log;
        _pillOverlay = pillOverlay;
        _scheduledOverlay = scheduledOverlay;
    }
}
