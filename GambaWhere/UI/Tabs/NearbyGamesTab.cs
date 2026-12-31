using GambaWhere.UI.Components;
using PluginUI.Components;

namespace GambaWhere.UI.Tabs;

public sealed class NearbyGamesTab
{
    private readonly NearbyGamesList _list;

    public NearbyGamesTab(NearbyGamesList list)
    {
        _list = list;
    }

    public void Draw()
    {
        UiNotice.Draw(
            "Join from here and play in the Nearby Games window, which you can open at any time with /gwnearby. "
                + "The props are only visible to players with Gamba Where.");
        _list.Draw();
    }
}
