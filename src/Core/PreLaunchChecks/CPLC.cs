using HarmonyLib;
using System;
using System.Collections.Generic;

// Custom Pre-Launch Checks, formerly the separate mod CustomPreLaunchChecks (CustomPreLaunchChecks.dll).
// The namespace and the class CPLC stay as they were: mods built against the old DLL find CPLC here through the
// small CustomPreLaunchChecks.dll that KK ships in its place (src/CPLCStub), which forwards the type to this assembly.
namespace CustomPreLaunchChecks
{
    /// <summary>
    /// Adds your own tests to the checks KSP runs before a launch from the VAB or SPH.
    /// New mods can call KerbalKonstructs.API.RegisterPreLaunchCheck instead; it is the same list.
    /// </summary>
    public class CPLC
    {
        internal static readonly List<Func<string, PreFlightTests.IPreFlightTest>> allChecks = new List<Func<string, PreFlightTests.IPreFlightTest>>();

        /// <summary>
        /// Registers a check: called with the name of the launch site for every launch from the editors,
        /// the test it returns is added to KSP's pre-flight check.
        /// </summary>
        public static void RegisterCheck(Func<string, PreFlightTests.IPreFlightTest> check)
        {
            if (check != null && !allChecks.Contains(check))
            {
                allChecks.Add(check);
            }
        }
    }


    /// <summary>
    /// Warns when the old, separate CustomPreLaunchChecks.dll is still installed instead of KK's forwarding one:
    /// it would hook the editors' pre-flight check a second time and keep its own list of checks.
    /// The old DLL has code (the class CustomPreLaunchChecks.CustomPreLaunchChecks), KK's has none.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    internal class OldCPLCCheck : UnityEngine.MonoBehaviour
    {
        private void Start()
        {
            foreach (AssemblyLoader.LoadedAssembly loaded in AssemblyLoader.loadedAssemblies)
            {
                if (loaded.name == "CustomPreLaunchChecks" && loaded.assembly.GetType("CustomPreLaunchChecks.CustomPreLaunchChecks") != null)
                {
                    string message = "The old CustomPreLaunchChecks mod is installed (" + loaded.path + "). It is part of Kerbal Konstructs now: "
                        + "please remove GameData/CustomPreLaunchChecks and reinstall Kerbal Konstructs.";
                    global::KerbalKonstructs.Core.Log.UserError(message);
                    ScreenMessages.PostScreenMessage("Kerbal Konstructs: " + message, 20f, ScreenMessageStyle.UPPER_CENTER);
                }
            }
            Destroy(this);
        }
    }


    /// <summary>
    /// Adds the registered checks to the stock pre-flight check of the editors (EditorLogic.GetStockPreFlightCheck).
    /// </summary>
    [HarmonyPatch(typeof(EditorLogic), "GetStockPreFlightCheck")]
    internal static class PreLaunchCheckPatch
    {
        static void Postfix(string __0, PreFlightCheck __result)
        {
            if (__result == null)
            {
                return;
            }
            foreach (Func<string, PreFlightTests.IPreFlightTest> check in CPLC.allChecks)
            {
                PreFlightTests.IPreFlightTest test = check.Invoke(__0);
                if (test != null)
                {
                    __result.AddTest(test);
                }
            }
        }
    }
}
