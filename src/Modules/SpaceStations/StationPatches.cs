using HarmonyLib;
using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// Krakensbane.AddExcess adds to the speed the game world is moved with: the active vessel's speed in it. Near a space
    /// station what is missing to the station's speed, so the station stands still (StationManager).
    /// </summary>
    [HarmonyPatch(typeof(Krakensbane), nameof(Krakensbane.AddExcess))]
    internal static class StationFramePatch
    {
        private static void Prefix(ref Vector3d vel)
        {
            if (StationManager.instance != null && StationManager.instance.TryGetFrameVelocity(out Vector3d velocity))
            {
                vel = velocity - Krakensbane.GetFrameVelocity();
            }
        }
    }


    /// <summary>
    /// The place of a packed vessel, every physics step: one that is in a station's wharf stays there (StationGuests)
    /// </summary>
    [HarmonyPatch(typeof(OrbitDriver), nameof(OrbitDriver.updateFromParameters), typeof(bool))]
    internal static class StationGuestPatch
    {
        private static void Prefix(OrbitDriver __instance, out StationGuests.Guest __state)
        {
            __state = null;
            if (StationGuests.Count > 0 && __instance.vessel != null)
            {
                __state = StationGuests.Find(__instance.vessel);
                __state?.SetOrbit(__instance.vessel);
            }
        }


        private static void Postfix(OrbitDriver __instance, bool setPosition, StationGuests.Guest __state)
        {
            if (__state != null && setPosition)
            {
                __state.SetPosition(__instance.vessel);
            }
        }
    }


    /// <summary>
    /// KerbalEVA.GetL19Contact: a kerbal that isn't landed stands on something (KSP knows that only close to the ground of a
    /// planet). In a station's wharf too.
    /// </summary>
    [HarmonyPatch(typeof(KerbalEVA), "GetL19Contact")]
    internal static class StationWalkPatch
    {
        private static void Postfix(KerbalEVA __instance, ref bool __result)
        {
            if (!__result)
            {
                __result = StationManager.CanStand(__instance.part);
            }
        }
    }


    /// <summary>
    /// The camera's up in orbit is the one of the orbit. In a station's wharf it is the station's, for walking kerbals too:
    /// they take it from the camera.
    /// </summary>
    [HarmonyPatch(typeof(FlightCamera), nameof(FlightCamera.GetCameraFoR))]
    internal static class StationCameraPatch
    {
        private static void Postfix(FoRModes mode, ref Quaternion __result)
        {
            StationManager manager = StationManager.instance;
            if (mode == FoRModes.OBT_ABS && manager != null && manager.CameraWeight > 0f && manager.Held != null && manager.Held.IsShown)
            {
                __result = Quaternion.Slerp(__result, manager.Held.Transform.rotation, Mathf.SmoothStep(0f, 1f, manager.CameraWeight));
            }
        }
    }
}
