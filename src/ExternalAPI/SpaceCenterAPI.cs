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

        /// <summary>The launch site of the off-world Space Center that is shown, or null at home.</summary>
        public static KKLaunchSite GetOffworldSpaceCenterSite()
        {
            return OffworldSpaceCenter.Active ? OffworldSpaceCenter.Site : null;
        }
    }
}
