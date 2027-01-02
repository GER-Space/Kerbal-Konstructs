using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Vessels landed on statics on bodies without terrain (gas giants: no PQS). KSP never has landed vessels there, so
    /// some of Vessel's landed code reads mainBody.pqsController without a check (NullReferenceException in GoOffRails).
    /// On such bodies there's no terrain to correct against: the vessel stands on the statics' colliders.
    /// </summary>
    internal static class GasGiantVessel
    {
        internal static bool HasNoTerrain(CelestialBody body)
        {
            return body != null && body.pqsController == null;
        }

        // replaces "body.pqsController.minLevel" / ".maxLevel" in the transpiled methods: 0 without a PQS
        internal static int PQSMinLevel(CelestialBody body)
        {
            return body.pqsController != null ? body.pqsController.minLevel : 0;
        }

        internal static int PQSMaxLevel(CelestialBody body)
        {
            return body.pqsController != null ? body.pqsController.maxLevel : 0;
        }

        /// <summary>
        /// "ldfld CelestialBody.pqsController; ldfld PQS.minLevel / maxLevel" become "call PQSMinLevel / PQSMaxLevel"
        /// </summary>
        internal static IEnumerable<CodeInstruction> ReplaceLevelReads(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo pqsField = AccessTools.Field(typeof(CelestialBody), nameof(CelestialBody.pqsController));
            FieldInfo minField = AccessTools.Field(typeof(PQS), nameof(PQS.minLevel));
            FieldInfo maxField = AccessTools.Field(typeof(PQS), nameof(PQS.maxLevel));
            MethodInfo minMethod = AccessTools.Method(typeof(GasGiantVessel), nameof(PQSMinLevel));
            MethodInfo maxMethod = AccessTools.Method(typeof(GasGiantVessel), nameof(PQSMaxLevel));

            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int replaced = 0;
            for (int i = 0; i < code.Count - 1; i++)
            {
                if (!code[i].LoadsField(pqsField))
                {
                    continue;
                }
                MethodInfo helper = code[i + 1].LoadsField(minField) ? minMethod : (code[i + 1].LoadsField(maxField) ? maxMethod : null);
                if (helper == null)
                {
                    continue;
                }
                // keep labels and blocks of both instructions on the call
                CodeInstruction call = new CodeInstruction(OpCodes.Call, helper);
                call.labels.AddRange(code[i].labels);
                call.labels.AddRange(code[i + 1].labels);
                call.blocks.AddRange(code[i].blocks);
                call.blocks.AddRange(code[i + 1].blocks);
                code[i] = call;
                code.RemoveAt(i + 1);
                replaced++;
            }
            Log.Normal("Gas giant vessels: " + replaced + " PQS level reads replaced");
            return code;
        }
    }


    /// <summary>
    /// Vessel.CheckGroundCollision (GoOffRails of landed vessels) moves the vessel onto the terrain: none on a body without
    /// a PQS
    /// </summary>
    [HarmonyPatch(typeof(Vessel), nameof(Vessel.CheckGroundCollision))]
    internal static class GasGiantCheckGroundCollisionPatch
    {
        private static bool Prefix(Vessel __instance, ref bool __result)
        {
            if (!GasGiantVessel.HasNoTerrain(__instance.mainBody))
            {
                return true;
            }
            __result = true;
            return false;
        }
    }


    /// <summary>
    /// Vessel.getCorrectedLandedAltitude (loading landed vessels) keeps them above the terrain: none on a body without a PQS
    /// </summary>
    [HarmonyPatch(typeof(Vessel), "getCorrectedLandedAltitude")]
    internal static class GasGiantLandedAltitudePatch
    {
        private static bool Prefix(double alt, CelestialBody body, ref double __result)
        {
            if (!GasGiantVessel.HasNoTerrain(body))
            {
                return true;
            }
            __result = alt;
            return false;
        }
    }


    /// <summary>
    /// Vessel.checkLanded keeps the PQS levels of the body a vessel landed on
    /// </summary>
    [HarmonyPatch(typeof(Vessel), nameof(Vessel.checkLanded))]
    internal static class GasGiantCheckLandedPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return GasGiantVessel.ReplaceLevelReads(instructions);
        }
    }


    /// <summary>
    /// Vessel.GoOffRails compares the stored PQS levels of landed vessels with the body's
    /// </summary>
    [HarmonyPatch(typeof(Vessel), nameof(Vessel.GoOffRails))]
    internal static class GasGiantGoOffRailsPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return GasGiantVessel.ReplaceLevelReads(instructions);
        }
    }
}
