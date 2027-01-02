using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// The space stations in the flight scene: keeps their models at their place, and the game world still around the
    /// station the active vessel is at.
    ///
    /// KSP moves the game world against the active vessel's speed (Krakensbane). Near a station it is moved with the
    /// station's speed instead (StationFramePatch), so the station stands still like the ground on a planet, and ships and
    /// kerbals can stand and walk in it. Vessels and orbits aren't affected: KSP always counts the world's speed in.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    internal class StationManager : MonoBehaviour
    {
        /// <summary>The game world is held to a station from this distance on (m), and released a bit farther away</summary>
        private const double holdRange = 2000;
        private const double releaseRange = 2300;
        /// <summary>... and only for a vessel that isn't faster than this, relative to the station (m/s)</summary>
        private const double holdSpeed = 300;
        /// <summary>The window opens by itself at this distance (m)</summary>
        private const double windowRange = 5000;

        internal static StationManager instance;

        /// <summary>The stations of this game</summary>
        internal static readonly List<SpaceStation> stations = new List<SpaceStation>();

        /// <summary>The station the game world is held to, or null</summary>
        internal SpaceStation Held { get; private set; }

        /// <summary>The tractor beam of the held station</summary>
        internal StationBeam Beam { get; private set; }

        /// <summary>The station nearest to the active vessel at the same planet, and its distance</summary>
        internal SpaceStation Nearest { get; private set; }
        internal double NearestDistance { get; private set; }

        /// <summary>How much the camera has turned to the station's up: 1 in the wharf, 0 outside (StationCameraPatch)</summary>
        internal float CameraWeight { get; private set; }

        // the time of this physics step and of the one before (the same, when the time has jumped or is warped)
        private double stepTime = double.NaN;
        private double previousTime = double.NaN;

        private Krakensbane krakensbane;
        private double normalMaxVSqr;
        private bool normalDriftCompensation;
        private BeamCone cone;
        private SpaceStation windowOfferedFor;
        private readonly List<Rigidbody> kerbalBodies = new List<Rigidbody>();


        #region scene

        private void Awake()
        {
            instance = this;
            stations.Clear();
            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("KK_SpaceStation"))
            {
                SpaceStation station = SpaceStation.FromConfig(node);
                if (station != null && (!station.isDebugOnly || KerbalKonstructs.instance.debugMode))
                {
                    stations.Add(station);
                }
            }
            if (stations.Count == 0)
            {
                enabled = false;
                return;
            }
            TimingManager.FixedUpdateAdd(TimingManager.TimingStage.ObscenelyEarly, BeforePhysics);
            TimingManager.FixedUpdateAdd(TimingManager.TimingStage.BetterLateThanNever, AfterPhysics);
            GameEvents.onFloatingOriginShift.Add(OnFloatingOriginShift);
            GameEvents.onVesselGoOnRails.Add(OnVesselGoOnRails);
        }


        private void OnDestroy()
        {
            TimingManager.FixedUpdateRemove(TimingManager.TimingStage.ObscenelyEarly, BeforePhysics);
            TimingManager.FixedUpdateRemove(TimingManager.TimingStage.BetterLateThanNever, AfterPhysics);
            GameEvents.onFloatingOriginShift.Remove(OnFloatingOriginShift);
            GameEvents.onVesselGoOnRails.Remove(OnVesselGoOnRails);
            Release();
            foreach (SpaceStation station in stations)
            {
                station.Remove();
            }
            StationWindow.instance.Close();
            instance = null;
        }


        private static bool IsReady => FlightGlobals.ready && FlightGlobals.ActiveVessel != null;

        #endregion


        #region game world

        /// <summary>
        /// The speed KSP should move the game world with (relative to the planet), when it is held to a station: the
        /// station's in the middle of the physics step, which is exactly how far it goes in the step.
        /// </summary>
        internal bool TryGetFrameVelocity(out Vector3d velocity)
        {
            velocity = Vector3d.zero;
            if (Held == null || FlightGlobals.ActiveVessel == null || FlightGlobals.ActiveVessel.mainBody != Held.body)
            {
                return false;
            }
            // KSP's clock may have been set to this step already, or not
            double now = Planetarium.GetUniversalTime();
            double half = Time.fixedDeltaTime * 0.5;
            Held.GetState((now == stepTime) ? now + half : now - half, out Vector3d _, out velocity);
            return true;
        }


        /// <summary>Before KSP moves the game world: which station is it held to</summary>
        private void BeforePhysics()
        {
            if (!IsReady)
            {
                return;
            }
            FindNearest();
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (Held != null && (Held != Nearest || NearestDistance > releaseRange || !CanHold(vessel, Held)))
            {
                Release();
            }
            if (Held == null && Nearest != null && NearestDistance < holdRange && CanHold(vessel, Nearest))
            {
                Hold(Nearest);
            }
        }


        private static bool CanHold(Vessel vessel, SpaceStation station)
        {
            if (vessel.state == Vessel.State.DEAD || vessel.LandedOrSplashed || vessel.mainBody != station.body || station.body.inverseRotation || FlightGlobals.overrideOrbit)
            {
                return false;
            }
            station.GetState(Planetarium.GetUniversalTime(), out Vector3d _, out Vector3d velocity);
            return (vessel.obt_velocity - velocity).sqrMagnitude < holdSpeed * holdSpeed;
        }


        private void FindNearest()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            double now = Planetarium.GetUniversalTime();
            SpaceStation nearest = null;
            double nearestDistance = double.MaxValue;
            foreach (SpaceStation station in stations)
            {
                if (station.body != vessel.mainBody)
                {
                    continue;
                }
                double distance = (station.WorldPosition(now) - vessel.GetWorldPos3D()).magnitude;
                if (distance < nearestDistance)
                {
                    nearest = station;
                    nearestDistance = distance;
                }
            }
            Nearest = nearest;
            NearestDistance = nearestDistance;
        }


        private void Hold(SpaceStation station)
        {
            if (krakensbane == null)
            {
                krakensbane = FindObjectOfType<Krakensbane>();
                if (krakensbane == null)
                {
                    return;
                }
            }
            Held = station;
            Beam = new StationBeam(station);
            cone = new BeamCone(station);
            // KSP moves the world only above a speed: here always
            normalMaxVSqr = krakensbane.MaxVSqr;
            krakensbane.MaxVSqr = -1;
            // this correction puts a vessel back on its orbit, in the wharf it would pull it over the deck
            normalDriftCompensation = VesselPrecalculate.allowDriftCompensation;
            VesselPrecalculate.allowDriftCompensation = false;
            Log.Normal("Game world held to the space station " + station.name);
        }


        private void Release()
        {
            if (Held == null)
            {
                return;
            }
            Beam.Stop();
            Beam = null;
            cone.Remove();
            cone = null;
            if (krakensbane != null)
            {
                krakensbane.MaxVSqr = normalMaxVSqr;
            }
            VesselPrecalculate.allowDriftCompensation = normalDriftCompensation;
            Log.Normal("Game world released from the space station " + Held.name);
            Held = null;
        }

        #endregion


        #region physics

        /// <summary>After KSP has moved the game world and the vessels: the stations' models, and the forces in them</summary>
        private void AfterPhysics()
        {
            if (!IsReady)
            {
                return;
            }
            double now = Planetarium.GetUniversalTime();
            if (now != stepTime)
            {
                previousTime = stepTime;
                stepTime = now;
                // a jump, time warp, or the first step
                if (!(System.Math.Abs(stepTime - previousTime - Time.fixedDeltaTime) < 0.001))
                {
                    previousTime = stepTime;
                }
            }
            PlaceStations(true);

            if (Held == null || !Held.IsShown)
            {
                return;
            }
            Beam.Update();
            ApplyGravity();
        }


        private void OnFloatingOriginShift(Vector3d offset, Vector3d nonFrame)
        {
            if (IsReady)
            {
                PlaceStations(Time.inFixedTimeStep);
            }
        }


        private void PlaceStations(bool isPhysicsStep)
        {
            double now = Planetarium.GetUniversalTime();
            foreach (SpaceStation station in stations)
            {
                station.Place(now, (now == stepTime) ? previousTime : now, isPhysicsStep);
            }
        }


        /// <summary>
        /// Artificial gravity: pulls everything in the wharf to the deck, except the vessels the beam holds
        /// </summary>
        private void ApplyGravity()
        {
            Vector3 gravity = -Held.Transform.up * Held.gravity;
            foreach (Vessel vessel in FlightGlobals.VesselsLoaded)
            {
                if (vessel.packed || vessel.state == Vessel.State.DEAD || Beam.Holds(vessel) || !Held.IsAboard(vessel))
                {
                    continue;
                }
                if (vessel.isEVA)
                {
                    // (a fallen kerbal has one rigidbody for each limb)
                    vessel.GetComponentsInChildren(kerbalBodies);
                    foreach (Rigidbody body in kerbalBodies)
                    {
                        Pull(body, gravity);
                    }
                    continue;
                }
                foreach (Part part in vessel.parts)
                {
                    Pull(part.rb, gravity);
                    Pull(part.servoRb, gravity);
                }
            }
        }


        private static void Pull(Rigidbody body, Vector3 acceleration)
        {
            if (body != null && !body.isKinematic)
            {
                body.AddForce(acceleration, ForceMode.Acceleration);
            }
        }


        /// <summary>A vessel is packed (time warp, or too far away): one in a wharf stays there (StationGuests)</summary>
        private void OnVesselGoOnRails(Vessel vessel)
        {
            if (FlightGlobals.overrideOrbit)
            {
                // it is being moved to another orbit
                StationGuests.Remove(vessel.id);
                return;
            }
            StationGuests.Capture(vessel, Held, Beam);
        }

        #endregion


        #region view

        private void LateUpdate()
        {
            if (!IsReady)
            {
                return;
            }
            Vessel vessel = FlightGlobals.ActiveVessel;
            bool isAboard = Held != null && Held.IsAboard(vessel);
            CameraWeight = Mathf.MoveTowards(CameraWeight, isAboard ? 1f : 0f, Time.unscaledDeltaTime);
            if (Held == null)
            {
                CameraWeight = 0f;
            }
            if (cone != null)
            {
                cone.Update(vessel, Beam);
            }

            SpaceStation near = (Nearest != null && NearestDistance < windowRange) ? Nearest : null;
            if (near != windowOfferedFor)
            {
                windowOfferedFor = near;
                if (near != null)
                {
                    StationWindow.instance.Open();
                }
            }
        }


        /// <summary>A kerbal in the wharf that touches something can stand and walk there (StationWalkPatch)</summary>
        internal static bool CanStand(Part kerbal)
        {
            if (instance == null || instance.Held == null || kerbal.vessel == null || !instance.Held.IsAboard(kerbal.vessel))
            {
                return false;
            }
            for (int i = kerbal.currentCollisions.Count - 1; i >= 0; i--)
            {
                if (kerbal.currentCollisions.KeyAt(i) != null)
                {
                    return true;
                }
            }
            return false;
        }

        #endregion
    }
}
