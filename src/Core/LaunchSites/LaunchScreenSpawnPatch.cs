using HarmonyLib;
using KSP.UI.Screens;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// A click on a launch site facility in the Space Center fires GameEvents.onGUILaunchScreenSpawn
    /// (LaunchSiteFacility.showShipSelection). KSP's VSDSceneSpawner handles it: it sets the editor facility, fills
    /// EditorDriver's valid launch sites (setupValidLaunchSites) and adds the launch dialog, whose launch site picker
    /// (UILaunchsiteController) lists the valid sites in its Start, a frame later.
    /// KK listened to the event as well and, as the order of the handlers isn't known (KSP's would overwrite KK's
    /// sites), waited 2 seconds and rebuilt the picker. After KSP's handler KK's sites are added at once, before the
    /// picker reads them.
    /// </summary>
    [HarmonyPatch(typeof(VSDSceneSpawner), "onVSDSpawn")]
    internal static class LaunchScreenSpawnPatch
    {
        private static void Postfix(GameEvents.VesselSpawnInfo info)
        {
            if (KerbalKonstructs.instance == null || info.callingFacility == null)
            {
                return;
            }
            try
            {
                KerbalKonstructs.instance.OnLaunchScreenSpawned(info);
            }
            catch (System.Exception e)
            {
                Log.UserWarning("Could not add KK's launch sites to the launch dialog: " + e);
            }
        }
    }
}
