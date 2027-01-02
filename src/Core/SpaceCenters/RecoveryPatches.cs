using HarmonyLib;
using KSP.UI.Screens;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Recovery in KK's recovery zones (RecoveryZones), with KSP's own buttons and recovery.
    /// Based on the Offworld Space Centers mod by yayafino (MIT license).
    /// </summary>
    internal static class RecoveryPatches
    {
        // the zone check of the active vessel, cached: KSP's recovery coroutine asks every frame
        private static Vessel cachedVessel;
        private static bool cachedInZone;
        private static float cacheTime = -1f;
        private const float cacheDuration = 0.25f;


        /// <summary>
        /// Replaces CelestialBody.isHomeWorld in KSP's altimeter checks: the home world, or the active vessel's body
        /// when the vessel is in a recovery zone there
        /// </summary>
        internal static bool CanRecoverOn(CelestialBody body)
        {
            if (body.isHomeWorld)
            {
                return true;
            }
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null || vessel.mainBody != body)
            {
                return false;
            }
            if (vessel != cachedVessel || Time.unscaledTime - cacheTime > cacheDuration)
            {
                cachedVessel = vessel;
                cacheTime = Time.unscaledTime;
                cachedInZone = RecoveryZones.OffworldZone(vessel, out double distance) != null;
            }
            return cachedInZone;
        }


        private static readonly FieldInfo isHomeWorldField = AccessTools.Field(typeof(CelestialBody), nameof(CelestialBody.isHomeWorld));
        private static readonly MethodInfo canRecoverOnMethod = AccessTools.Method(typeof(RecoveryPatches), nameof(CanRecoverOn));

        /// <summary>
        /// Transpiler: every "body.isHomeWorld" becomes "RecoveryPatches.CanRecoverOn(body)"
        /// </summary>
        internal static IEnumerable<CodeInstruction> ReplaceHomeWorldCheck(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.LoadsField(isHomeWorldField))
                {
                    yield return new CodeInstruction(OpCodes.Call, canRecoverOnMethod).WithLabels(instruction.labels).WithBlocks(instruction.blocks);
                }
                else
                {
                    yield return instruction;
                }
            }
        }
    }


    /// <summary>
    /// Vessel.IsRecoverable (KSP: landed on the home world) is also true in a recovery zone on another body:
    /// the tracking station's Recover button and other mods follow it
    /// </summary>
    [HarmonyPatch(typeof(Vessel), nameof(Vessel.IsRecoverable), MethodType.Getter)]
    internal static class VesselIsRecoverablePatch
    {
        private static void Postfix(Vessel __instance, ref bool __result)
        {
            if (!__result && RecoveryZones.OffworldZone(__instance, out double distance) != null)
            {
                __result = true;
            }
        }
    }


    /// <summary>
    /// The altimeter's Recover button: KSP offers it (once the vessel has stopped) when it is landed on the home world,
    /// and keeps it while it stays there. Both checks also accept a recovery zone on another body.
    /// </summary>
    [HarmonyPatch(typeof(AltimeterSliderButtons), "UpdateForVessel")]
    internal static class AltimeterUpdatePatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => RecoveryPatches.ReplaceHomeWorldCheck(instructions);
    }


    [HarmonyPatch]
    internal static class AltimeterUnlockRecoveryPatch
    {
        private static MethodBase TargetMethod() => AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(AltimeterSliderButtons), "UnlockRecovery"));

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => RecoveryPatches.ReplaceHomeWorldCheck(instructions);
    }


    /// <summary>
    /// The recovery value: KSP pays 100 % for vessels at a launch pad (landedAt) and otherwise less with the distance
    /// to the KSC. A vessel in a recovery zone is recovered like at a launch pad, named after the base; the vessel's
    /// values are restored afterwards. On the home world the KK setting "Disable Remote Recovery" switches this off.
    /// </summary>
    [HarmonyPatch(typeof(VesselRecovery), "OnVesselRecovered", new[] { typeof(ProtoVessel), typeof(bool) })]
    internal static class VesselRecoveryPatch
    {
        internal class State
        {
            internal string landedAt;
            internal string displayLandedAt;
        }

        private static void Prefix(ProtoVessel pv, out State __state)
        {
            __state = null;
            CustomSpaceCenter zone = RecoveryZones.ZoneForRecovery(pv);
            if (zone == null)
            {
                return;
            }
            __state = new State { landedAt = pv.landedAt, displayLandedAt = pv.displaylandedAt };
            pv.landedAt = "LaunchPad";
            pv.displaylandedAt = zone.SpaceCenterName;
            Log.Normal("Recovering " + pv.vesselName + " at " + zone.SpaceCenterName + " (full value)");
        }

        private static void Finalizer(ProtoVessel pv, State __state)
        {
            if (__state != null)
            {
                pv.landedAt = __state.landedAt;
                pv.displaylandedAt = __state.displayLandedAt;
            }
        }
    }
}
