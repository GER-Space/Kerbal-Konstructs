using KSP.UI.Screens;
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Recovery on other planets and moons (KK setting "Recovery on other planets"). KSP only lets vessels landed on the
    /// home world be recovered, but its recovery itself works anywhere, so KK unlocks KSP's own Recover buttons for
    /// vessels that are landed or splashed down in a recovery zone (RecoveryZones) on another body:
    /// - flight: the altimeter's Recover button (when the vessel has stopped, like at home) and a message when the
    ///   vessel enters or leaves a zone;
    /// - tracking station: the Recover button of the selected vessel.
    /// The value is set to 100 % when the recovery is processed (KerbalKonstructs.OnProcessRecoveryProcessing).
    /// The idea comes from the Offworld Space Centers mod by yayafino (MIT license), done here without Harmony.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    internal class OffworldRecovery : MonoBehaviour
    {
        // KSP's altimeter buttons: states of setUnlock (locked, space center only, recover and space center)
        private const int stateLocked = 0;
        private const int stateSpaceCenter = 1;
        private const int stateRecover = 2;
        // stopped enough to recover (surface speed, m/s)
        private const double stoppedSpeed = 0.3;
        private const float interval = 0.25f;

        private static readonly BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo stateField = typeof(AltimeterSliderButtons).GetField("state", flags);
        private static readonly FieldInfo recoverCoroutineField = typeof(AltimeterSliderButtons).GetField("recoverCoroutine", flags);
        private static readonly FieldInfo returnCoroutineField = typeof(AltimeterSliderButtons).GetField("returnToKSCCoroutine", flags);
        private static readonly MethodInfo setUnlockMethod = typeof(AltimeterSliderButtons).GetMethod("setUnlock", flags);
        private static readonly MethodInfo updateForVesselMethod = typeof(AltimeterSliderButtons).GetMethod("UpdateForVessel", flags, null, new Type[] { typeof(Vessel) }, null);
        private static readonly FieldInfo selectedVesselField = typeof(SpaceTracking).GetField("selectedVessel", flags);

        private static bool AltimeterReflectionOk => stateField != null && recoverCoroutineField != null && returnCoroutineField != null && setUnlockMethod != null && updateForVesselMethod != null;

        private AltimeterSliderButtons altimeter;
        private Vessel lastVessel;
        private CustomSpaceCenter lastZone;
        // KK changed the altimeter's buttons: hand them back to KSP when the vessel leaves the zone
        private bool altimeterChanged;
        private float nextCheck;


        private void Awake()
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.TRACKSTATION)
            {
                Destroy(this);
            }
        }


        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + interval;
            try
            {
                if (HighLogic.LoadedScene == GameScenes.FLIGHT)
                {
                    UpdateFlight();
                }
            }
            catch (Exception e)
            {
                Log.Normal("Offworld recovery: " + e.Message);
            }
        }


        private void LateUpdate()
        {
            if (HighLogic.LoadedScene != GameScenes.TRACKSTATION)
            {
                return;
            }
            try
            {
                UpdateTrackingStation();
            }
            catch (Exception e)
            {
                Log.Normal("Offworld recovery (tracking station): " + e.Message);
            }
        }


        #region flight

        private void UpdateFlight()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            CustomSpaceCenter zone = RecoveryZones.OffworldZone(vessel, out double distance);

            if (vessel != lastVessel)
            {
                lastVessel = vessel;
                lastZone = zone;
            }
            else if (zone != lastZone)
            {
                if (zone != null)
                {
                    ScreenMessages.PostScreenMessage(zone.SpaceCenterName + ": inside the recovery zone (" + RecoveryZones.FormatDistance(distance) + ")", 4f, ScreenMessageStyle.UPPER_LEFT);
                }
                else if (lastZone != null)
                {
                    ScreenMessages.PostScreenMessage("Left the recovery zone of " + lastZone.SpaceCenterName, 3f, ScreenMessageStyle.UPPER_LEFT);
                }
                lastZone = zone;
            }

            if (!AltimeterReflectionOk)
            {
                return;
            }
            if (altimeter == null)
            {
                altimeter = FindObjectOfType<AltimeterSliderButtons>();
                if (altimeter == null)
                {
                    return;
                }
            }

            if (zone == null)
            {
                if (altimeterChanged)
                {
                    // KSP decides again (e.g. "Space Center" only)
                    altimeterChanged = false;
                    if (vessel != null)
                    {
                        updateForVesselMethod.Invoke(altimeter, new object[] { vessel });
                    }
                }
                return;
            }

            int wanted = (vessel.horizontalSrfSpeed < stoppedSpeed && !FlightDriver.Pause) ? stateRecover : stateSpaceCenter;
            if (Convert.ToInt32(stateField.GetValue(altimeter)) != wanted)
            {
                // KSP's own coroutines would lock the button again
                StopCoroutineField(recoverCoroutineField);
                StopCoroutineField(returnCoroutineField);
                setUnlockMethod.Invoke(altimeter, new object[] { wanted });
            }
            altimeterChanged = true;
        }


        private void StopCoroutineField(FieldInfo field)
        {
            if (field.GetValue(altimeter) is Coroutine coroutine)
            {
                altimeter.StopCoroutine(coroutine);
                field.SetValue(altimeter, null);
            }
        }

        #endregion


        #region tracking station

        /// <summary>
        /// KSP locks the Recover button for vessels that aren't on the home world (when a vessel is selected); it is
        /// unlocked again here for vessels in a recovery zone, unless KSP locked the whole side bar (a dialog is open)
        /// </summary>
        private void UpdateTrackingStation()
        {
            SpaceTracking tracking = SpaceTracking.Instance;
            if (tracking == null || selectedVesselField == null || tracking.RecoverButton == null)
            {
                return;
            }
            Vessel vessel = selectedVesselField.GetValue(tracking) as Vessel;
            if (vessel == null || vessel.IsRecoverable || RecoveryZones.OffworldZone(vessel, out double distance) == null)
            {
                return;
            }
            if (tracking.LeaveBtn != null && !tracking.LeaveBtn.interactable)
            {
                return;
            }
            Button recover = tracking.RecoverButton;
            if (!recover.interactable)
            {
                recover.interactable = true;
            }
        }

        #endregion
    }
}
