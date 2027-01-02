using HarmonyLib;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// KSP's EditorEnumExtensions.GetFacility maps a launch site to the launch pad or runway facility.
    /// Replaced by KKSpaceCenter.GetFacility, which also remembers the launch site that was used.
    /// </summary>
    [HarmonyPatch(typeof(EditorEnumExtensions), nameof(EditorEnumExtensions.GetFacility))]
    internal static class GetFacilityPatch
    {
        static bool Prefix(PSystemSetup.SpaceCenterFacility __0, ref SpaceCenterFacility __result)
        {
            __result = KKSpaceCenter.GetFacility(__0);
            return false;
        }
    }

    static class KKSpaceCenter
    {
        public static SpaceCenterFacility GetFacility(this PSystemSetup.SpaceCenterFacility spaceCenterFac)
        {

            KerbalKonstructs.instance.lastLaunchSiteUsed = spaceCenterFac.name;
            switch (spaceCenterFac.editorFacility)
            {
                case EditorFacility.VAB:
                    return SpaceCenterFacility.LaunchPad;
                case EditorFacility.SPH:
                    return SpaceCenterFacility.Runway;
                default:
                    return SpaceCenterFacility.LaunchPad;
            }
        }
    }
}
