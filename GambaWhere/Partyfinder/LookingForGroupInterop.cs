using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace GambaWhere.Partyfinder;

public sealed unsafe class LookingForGroupInterop
{
    private readonly IPluginLog _log;

    public LookingForGroupInterop(IPluginLog log) => _log = log;

    public bool IsAgentAvailable => Agent != null;

    public bool IsWindowOpen
    {
        get
        {
            var agent = Agent;
            return agent != null && ((AgentInterface*)agent)->IsAgentActive();
        }
    }

    private static AgentLookingForGroup* Agent => AgentLookingForGroup.Instance();

    public void CloseWindow()
    {
        var agent = Agent;
        if (agent == null)
            return;

        var agentInterface = (AgentInterface*)agent;
        if (agentInterface->IsAgentActive())
            agentInterface->Hide();
    }

    public bool OpenWindow()
    {
        var agent = Agent;
        if (agent == null)
        {
            _log.Warning("[PF] LookingForGroup agent was null; cannot open window.");
            return false;
        }

        var agentInterface = (AgentInterface*)agent;
        if (!agentInterface->IsAgentActive())
            agentInterface->Show();

        return true;
    }

    public void BrowseListings(byte areaTab, byte category)
    {
        var agent = Agent;
        if (agent == null)
            return;

        agent->SearchAreaTab = areaTab;
        agent->RequestCategoryListings(category);
    }

    public bool OpenListing(ulong listingId)
    {
        var agent = Agent;
        return agent != null && agent->OpenListing(listingId);
    }
}
