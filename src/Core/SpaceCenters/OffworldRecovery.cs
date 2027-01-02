using HarmonyLib;
using KSP.UI.Screens;
using System;
using System.Reflection;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Flight: a message when the active vessel enters or leaves a recovery zone on another body, and KSP's altimeter
    /// buttons decide again then (KSP only does that when the vessel's situation changes, not when it drives into a
    /// zone). The buttons themselves follow the zones through RecoveryPatches.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    internal class OffworldRecovery : MonoBehaviour
    {
        private const float interval = 0.5f;
        private static readonly MethodInfo updateForVesselMethod = AccessTools.Method(typeof(AltimeterSliderButtons), "UpdateForVessel", new[] { typeof(Vessel) });

        private AltimeterSliderButtons altimeter;
        private Vessel lastVessel;
        private CustomSpaceCenter lastZone;
        private float nextCheck;


        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + interval;

            Vessel vessel = FlightGlobals.ActiveVessel;
            CustomSpaceCenter zone = RecoveryZones.OffworldZone(vessel, out double distance);
            if (vessel != lastVessel)
            {
                lastVessel = vessel;
                lastZone = zone;
                return;
            }
            if (zone == lastZone)
            {
                return;
            }
            if (zone != null)
            {
                ScreenMessages.PostScreenMessage(zone.SpaceCenterName + ": inside the recovery zone (" + RecoveryZones.FormatDistance(distance) + ")", 4f, ScreenMessageStyle.UPPER_LEFT);
            }
            else
            {
                ScreenMessages.PostScreenMessage("Left the recovery zone of " + lastZone.SpaceCenterName, 3f, ScreenMessageStyle.UPPER_LEFT);
            }
            lastZone = zone;

            if (altimeter == null)
            {
                altimeter = FindObjectOfType<AltimeterSliderButtons>();
            }
            try
            {
                if (altimeter != null)
                {
                    updateForVesselMethod?.Invoke(altimeter, new object[] { vessel });
                }
            }
            catch (Exception e)
            {
                Log.Normal("Could not update the altimeter buttons: " + e.Message);
            }
        }
    }
}
