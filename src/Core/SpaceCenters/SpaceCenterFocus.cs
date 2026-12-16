namespace KerbalKonstructs.Core
{
    /// <summary>
    /// A launch site the next Space Center scene shows, asked for by a mod (API.SetNextSpaceCenterLaunchSite): once,
    /// whatever the "focus last launch site" settings say, and without changing the last launch site.
    /// Read while the scene is set up (OffworldSpaceCenter for a site on another body, CameraController for one on the
    /// home world) and cleared when KK has set the scene up (KerbalKonstructs.OnLevelWasLoad) or the main menu loads.
    /// </summary>
    internal static class SpaceCenterFocus
    {
        private static string requestedName = null;

        internal static void Request(string launchSiteName)
        {
            requestedName = launchSiteName;
        }


        internal static void Clear()
        {
            requestedName = null;
        }


        internal static bool HasRequest => !string.IsNullOrEmpty(requestedName);


        /// <summary>
        /// The requested launch site, null without a request (or if the site was removed since)
        /// </summary>
        internal static KKLaunchSite RequestedSite => HasRequest ? LaunchSiteManager.GetLaunchSiteByName(requestedName) : null;
    }
}
