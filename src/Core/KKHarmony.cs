using HarmonyLib;
using System;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Applies KK's Harmony patches (the [HarmonyPatch] classes of this assembly) once, when KSP starts.
    /// Harmony comes from GameData/000_Harmony (Harmony for KSP).
    /// Each class is patched on its own: one that fails (e.g. after a KSP or mod update) doesn't stop the others.
    /// Patches of other mods' methods skip themselves (Prepare) when that mod isn't installed.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    internal class KKHarmony : MonoBehaviour
    {
        private void Awake()
        {
            // KK's shaders first: KSP loads the models next, and models can use them (PartReaderShaderPatch)
            KKGraphics.LoadShaderBundles();
            Harmony harmony = new Harmony("KerbalKonstructs");
            int failed = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(KKHarmony).Assembly))
            {
                // newer Harmony versions (KSP Retooled) take classes without the attribute too, and call their Prepare()
                if (!type.IsDefined(typeof(HarmonyAttribute), true))
                {
                    continue;
                }
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    failed++;
                    Log.UserError("Could not apply KK's Harmony patch " + type.Name + ": " + e);
                }
            }
            Log.Normal("Harmony patches applied" + (failed > 0 ? ", " + failed + " failed" : ""));
            Destroy(this);
        }
    }
}
