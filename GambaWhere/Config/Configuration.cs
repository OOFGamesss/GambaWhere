using System;
using System.Collections.Generic;
using Dalamud.Configuration;
using GambaWhere.Alerting;
using GambaWhere.Games;
using GambaWhere.Models;

namespace GambaWhere.Config;

[Serializable]
public class Configuration : IPluginConfiguration
{
    private static readonly TimeSpan KnownRuleSourceRefreshInterval = TimeSpan.FromHours(1);

    private readonly object _knownRuleSourceGate = new();

    public int Version { get; set; } = 1;

    public List<ActiveSessionSnapshot> ActiveSessions { get; set; } = new();

    public bool AutoSessionDetection { get; set; } = true;

    public Dictionary<string, List<GamePreset>> Presets { get; set; } = new();

    public List<DiscordWebhookEntry> DiscordWebhooks { get; set; } = new();

    public string? BoosterKey { get; set; }

    public List<AlertRule> Alerts { get; set; } = new();
    public bool AlertToastEnabled { get; set; } = false;
    public bool AlertSoundEnabled { get; set; } = false;
    public int AlertSoundEffectId { get; set; } = 1;
    public bool AlertPauseInDuty { get; set; } = false;

    public bool PillOverlayEnabled { get; set; } = true;
    public float PillPositionX { get; set; } = 50f;
    public float PillPositionY { get; set; } = 50f;

    public List<ScheduledSessionSnapshot> ScheduledSessions { get; set; } = new();

    public List<KnownRuleSource> KnownRuleSources { get; set; } = new();

    public bool ScheduledOverlayEnabled { get; set; } = true;
    public int ScheduledLeadMinutes { get; set; } = 15;
    public float ScheduledOverlayX { get; set; } = -1f;
    public float ScheduledOverlayY { get; set; } = -1f;

    public bool MinimapHostIconsEnabled { get; set; } = true;

    public Dictionary<string, bool> MinimapHostGameTypeEnabled { get; set; } = new();

    public bool NearbyGamesEnabled { get; set; } = true;
    public bool NearbyWindowOpensItself { get; set; } = true;
    public bool PropsEnabled { get; set; } = true;
    public bool PropSoundEnabled { get; set; } = true;
    public int PropSoundVolume { get; set; } = 100;
    public string PropServerAddress { get; set; } = string.Empty;
    public string SpinTheBottleServerAddress { get; set; } = string.Empty;
    public string LotteryServerAddress { get; set; } = string.Empty;
    public string LotterySession { get; set; } = string.Empty;
    public bool LotteryBestFirst { get; set; } = true;

    public List<string> FavouriteVenues { get; set; } = new();

    public List<GambaProfile> Profiles { get; set; } = new();
    public string? SelectedProfileId { get; set; }

    public List<RecruitmentPostToken> RecruitmentPosts { get; set; } = new();

    public List<GameStoreGame> CachedStoreGames { get; set; } = new();
    public DateTime? StoreGamesUpdatedAt { get; set; }

    public List<GameTypeDto> CachedGameTypes { get; set; } = new();
    public DateTime? CategoriesUpdatedAt { get; set; }

    public bool ShowNsfwRecruitment { get; set; }

    public Dictionary<string, string> ThemeOverrides { get; set; } = new();

    public string? CustomIdleBannerFileName { get; set; }
    public string? CustomActiveBannerFileName { get; set; }

    public bool IsMinimapGameTypeEnabled(string gameType) =>
        !MinimapHostGameTypeEnabled.TryGetValue(gameType, out var enabled) || enabled;

    public void Save() => global::GambaWhere.GambaWhere.PluginInterface.SavePluginConfig(this);

    public void RememberRuleSource(string name, string category)
    {
        var now = DateTime.UtcNow;
        bool save;

        lock (_knownRuleSourceGate)
        {
            var known = KnownRuleSources.Find(
                s => string.Equals(s.Name, name, StringComparison.Ordinal)
                     && string.Equals(s.Category, category, StringComparison.Ordinal));

            if (known == null)
            {
                KnownRuleSources.Add(new KnownRuleSource
                {
                    Name = name,
                    Category = category,
                    LastSeenUtc = now
                });
                save = true;
            }
            else
            {
                save = now - known.LastSeenUtc >= KnownRuleSourceRefreshInterval;
                if (save)
                    known.LastSeenUtc = now;
            }
        }

        if (save)
            Save();
    }

    public List<string> KnownRuleSourceNames(string category)
    {
        lock (_knownRuleSourceGate)
        {
            var names = new List<string>();
            foreach (var known in KnownRuleSources)
                if (string.Equals(known.Category, category, StringComparison.Ordinal))
                    names.Add(known.Name);

            return names;
        }
    }

    public void EnsureDefaultPresets()
    {
        var configs = PresetRules.CreateRuleConfigs();
        var keys = GameCategories.Keys;

        for (var i = 0; i < keys.Length; i++)
        {
            if (Presets.TryGetValue(keys[i], out var list) && list.Count > 0)
                continue;

            Presets[keys[i]] = new List<GamePreset>
            {
                new() { Name = "Default", RuleValues = configs[i].SaveToPreset() }
            };
        }
    }
}
