using KerbalKonstructs.Core;

namespace KerbalKonstructs
{
    /// <summary>
    /// Where the Space Center scene is: at home, or at an off-world Space Center (a KK launch site on another body).
    /// For mods whose buildings (Astronaut Complex, R&amp;D, ...) behave differently away from home.
    /// </summary>
    public static partial class API
    {
        /// <summary>True while the Space Center scene shows an off-world Space Center instead of the KSC.</summary>
        public static bool IsOffworldSpaceCenterActive => OffworldSpaceCenter.Active;

        /// <summary>
        /// The body of the Space Center the player is at: the off-world Space Center's body while one is shown,
        /// otherwise the home body.
        /// </summary>
        public static CelestialBody GetSpaceCenterBody()
        {
            return OffworldSpaceCenter.Active && OffworldSpaceCenter.Body != null ? OffworldSpaceCenter.Body : FlightGlobals.GetHomeBody();
        }

        /// <summary>The launch site of the off-world Space Center, or null at home or when focused on a static.</summary>
        public static KKLaunchSite GetOffworldSpaceCenterSite()
        {
            return OffworldSpaceCenter.Active ? OffworldSpaceCenter.Site : null;
        }

        /// <summary>
        /// Forces this launch site for the next Space Center load without changing KK's focus settings or saved last site.
        /// Pass "LaunchPad" to select the stock KSC. The override is consumed after the view is applied.
        /// </summary>
        public static bool SetNextSpaceCenterLaunchSite(string launchSiteName)
        {
            if (KerbalKonstructs.instance == null || string.IsNullOrEmpty(launchSiteName) ||
                !LaunchSiteManager.checkLaunchSiteExists(launchSiteName))
            {
                return false;
            }
            OffworldSpaceCenter.SetNextTargetOverride(launchSiteName);
            return true;
        }

        /// <summary>
        /// Forces a static for the next Space Center load without changing KK's focus settings or saved last site.
        /// Uses automatic framing; the override is consumed after the view is applied.
        /// </summary>
        public static bool SetNextSpaceCenterStatic(string uuid)
        {
            if (KerbalKonstructs.instance == null || string.IsNullOrEmpty(uuid) ||
                !StaticDatabase.instancedByUUID.TryGetValue(uuid, out StaticInstance instance) ||
                instance.CelestialBody?.pqsController == null)
            {
                return false;
            }
            OffworldSpaceCenter.SetNextTargetOverride(OffworldSpaceCenter.StaticTargetPrefix + uuid);
            return true;
        }

        /// <summary>
        /// Sets Space Center camera limits for this session and applies them immediately if that scene is open.
        /// Distances are in meters and elevation in degrees. Omitted bounds use normal camera limits; call with
        /// no arguments to reset all limits. Returns false without making changes if the bounds are invalid.
        /// </summary>
        public static bool SetSpaceCenterCameraLimits(float? zoomMin = null, float? zoomMax = null,
            float? elevationMin = null, float? elevationMax = null, float? altitudeMin = null,
            float? altitudeMax = null, float? movementRadius = null)
        {
            return SiteCameraView.SetLimits(new SiteCameraView.CameraLimits(
                zoomMin, zoomMax, elevationMin, elevationMax, altitudeMin, altitudeMax, movementRadius));
        }
    }
}
