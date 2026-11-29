using KerbalKonstructs.Core;
using KSP.UI.Screens.Mapview;
using System.Reflection;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// KK's setting for icons behind the planet is KSP's own setting GameSettings.MAPNODE_BEHINDBODY_OPACITY
    /// (the opacity KSP fades its map icons to when they are behind a planet): 0 hidden, 0.5 half transparent, 1 shown.
    /// KSP copies the setting into each map icon when the icon is created, so icons that already exist get the new value
    /// through reflection (MapNode.behindBodyOpacity is private).
    /// </summary>
    internal static class StockMapNodes
    {
        internal const float hiddenOpacity = 0f;
        internal const float fadedOpacity = 0.5f;
        internal const float shownOpacity = 1f;

        private static readonly FieldInfo behindBodyOpacityField = typeof(MapNode).GetField("behindBodyOpacity", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static MapIconDraw.OccludedIcons OccludedIconsFromOpacity(float opacity)
        {
            if (opacity <= 0.001f)
            {
                return MapIconDraw.OccludedIcons.Hide;
            }
            if (opacity >= 0.999f)
            {
                return MapIconDraw.OccludedIcons.Show;
            }
            return MapIconDraw.OccludedIcons.Fade;
        }

        internal static float OpacityFromOccludedIcons(MapIconDraw.OccludedIcons mode)
        {
            switch (mode)
            {
                case MapIconDraw.OccludedIcons.Hide:
                    return hiddenOpacity;
                case MapIconDraw.OccludedIcons.Show:
                    return shownOpacity;
                default:
                    return fadedOpacity;
            }
        }

        /// <summary>
        /// Sets and saves KSP's setting, and gives it to the map icons that already exist
        /// </summary>
        internal static void SetBehindBodyOpacity(float opacity)
        {
            GameSettings.MAPNODE_BEHINDBODY_OPACITY = opacity;
            GameSettings.SaveSettings();

            if (behindBodyOpacityField == null)
            {
                Log.UserWarning("MapNode.behindBodyOpacity not found: existing stock map icons keep their opacity until the next scene");
                return;
            }
            foreach (MapNode node in MapNode.AllMapNodes)
            {
                if (node != null)
                {
                    behindBodyOpacityField.SetValue(node, opacity);
                }
            }
        }
    }
}
