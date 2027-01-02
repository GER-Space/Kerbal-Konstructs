using KerbalKonstructs.Core;
using KerbalKonstructs.Utilities;
using UnityEngine;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// The icons of launch sites, tracking stations and recovery bases on the map and in the launch site lists.
    /// All icons are white with a dark outline and get their color when drawn: amber for open, grey for closed sites.
    /// The SVG sources are in Docs/Icons/MapIcons.
    /// </summary>
    internal static class MapIconTextures
    {
        internal static readonly Color openColor = new Color(1f, 0.722f, 0.188f, 1f);       // amber #FFB830
        internal static readonly Color closedColor = new Color(0.745f, 0.745f, 0.745f, 0.85f);
        // pixel size of the map icons
        internal const float iconSize = 24f;

        private const string assetPath = "KerbalKonstructs/Assets/";

        private static Texture2D rocketPad, runway, helipad, waterLaunch, other, trackingStation, recoveryBase;
        internal static Texture RocketPad => Load(ref rocketPad, "mapIconRocketPad");
        internal static Texture Runway => Load(ref runway, "mapIconRunway");
        internal static Texture Helipad => Load(ref helipad, "mapIconHelipad");
        internal static Texture WaterLaunch => Load(ref waterLaunch, "mapIconWaterLaunch");
        internal static Texture Other => Load(ref other, "mapIconOther");
        internal static Texture TrackingStation => Load(ref trackingStation, "mapIconTrackingStation");
        internal static Texture RecoveryBase => Load(ref recoveryBase, "mapIconRecoveryBase");

        internal static Texture ForCategory(LaunchSiteCategory category)
        {
            switch (category)
            {
                case LaunchSiteCategory.RocketPad:
                    return RocketPad;
                case LaunchSiteCategory.Runway:
                    return Runway;
                case LaunchSiteCategory.Helipad:
                    return Helipad;
                case LaunchSiteCategory.Waterlaunch:
                    return WaterLaunch;
                default:
                    return Other;
            }
        }

        /// <summary>
        /// The icon of a launch site: its own icon (LaunchSiteIcon) or the one of its category
        /// </summary>
        internal static Texture ForLaunchSite(KKLaunchSite site)
        {
            return (site.icon != null) ? site.icon : ForCategory(site.sitecategory);
        }

        /// <summary>
        /// Whether a site counts as open on the map: in sandbox games all sites can be used
        /// </summary>
        internal static bool IsOpen(bool isOpen)
        {
            return isOpen || !MiscUtils.isCareerGame();
        }

        private static Texture2D Load(ref Texture2D texture, string name)
        {
            if (texture == null)
            {
                texture = GameDatabase.Instance.GetTexture(assetPath + name, false);
            }
            return texture;
        }
    }
}
