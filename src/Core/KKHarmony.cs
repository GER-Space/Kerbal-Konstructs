using HarmonyLib;
using System;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Applies KK's Harmony patches (the [HarmonyPatch] classes of this assembly) once, when KSP starts.
    /// Harmony comes from GameData/000_Harmony (Harmony for KSP).
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    internal class KKHarmony : MonoBehaviour
    {
        private void Awake()
        {
            try
            {
                new Harmony("KerbalKonstructs").PatchAll(typeof(KKHarmony).Assembly);
                Log.Normal("Harmony patches applied");
            }
            catch (Exception e)
            {
                Log.UserError("Could not apply KK's Harmony patches: " + e);
            }
            Destroy(this);
        }
    }
}
