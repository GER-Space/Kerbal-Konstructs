using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// The tractor beam of a station with one berth: pulls a ship in and sets it down, holds it there, and brings it out
    /// again. It moves all parts of the ship together, as if it was one solid body, so nothing bends or breaks.
    /// </summary>
    internal class StationBeam
    {
        /// <summary>Faster than this, relative to the station, the beam can't catch a ship (m/s)</summary>
        internal const float maxCatchSpeed = 15f;

        /// <summary>The strongest pull (m/s² and rad/s²)</summary>
        private const float maxAcceleration = 4f;
        private const float maxTurnAcceleration = 0.5f;
        /// <summary>In the berth it holds the ship firmly</summary>
        private const float holdAcceleration = 15f;
        private const float holdTurnAcceleration = 5f;
        /// <summary>The fastest turn (rad/s)</summary>
        private const float maxTurn = 0.25f;

        private const string controlLock = "KK_StationBeam";

        private readonly SpaceStation station;

        /// <summary>The ship in the beam or in the berth, or null</summary>
        internal Vessel Ship { get; private set; }

        private BeamPath path;
        // the ship's "control from here" when the beam took it: what is its front stays the same on the way
        private Transform reference;
        // the ship's orientation in the berth, in the station's coordinates
        private Quaternion targetRotation;
        private Vector3 berthedCenter;
        private bool hasLock = false;


        internal StationBeam(SpaceStation station)
        {
            this.station = station;
        }


        internal BeamPath.Step Step => (path != null) ? path.step : BeamPath.Step.Done;
        internal bool IsMoving => Ship != null && Step != BeamPath.Step.Berthed;

        internal bool Holds(Vessel vessel) => Ship != null && vessel == Ship;
        internal bool IsBerthed(Vessel vessel) => Holds(vessel) && Step == BeamPath.Step.Berthed;


        #region requests

        /// <summary>Why the beam can't pull the vessel in now, or null when it can</summary>
        internal string Refusal(Vessel vessel, bool onBelly)
        {
            if (vessel.isEVA)
            {
                return "Kerbals can fly in by themselves";
            }
            if (Ship != null)
            {
                return Holds(vessel) ? "The beam already holds this ship" : "The berth is taken by " + Ship.GetDisplayName();
            }
            Vessel parked = StationGuests.InBerth(station);
            if (parked != null && parked != vessel)
            {
                // too far away for the beam to hold it, but it's there
                return "The berth is taken by " + parked.GetDisplayName();
            }
            if (vessel.packed)
            {
                return "Not during time warp";
            }
            if (!station.layout.IsInBeam(station.Transform.InverseTransformPoint(vessel.CoM)))
            {
                return "Fly into the dotted cone in front of the wharf";
            }
            float speed = Speed(vessel);
            if (speed > maxCatchSpeed)
            {
                return "Too fast: " + speed.ToString("0") + " m/s, the beam catches up to " + maxCatchSpeed.ToString("0") + " m/s";
            }
            Bounds size = Measure(vessel, TargetRotation(vessel, onBelly));
            if (!station.layout.Fits(size.size))
            {
                return "The ship is too large for the berth" + (onBelly ? "" : ", try it on its belly");
            }
            return null;
        }


        /// <summary>The vessel's speed relative to the station (m/s)</summary>
        internal float Speed(Vessel vessel)
        {
            return (vessel.rb_velocity - station.PointVelocity(vessel.CoM, Planetarium.GetUniversalTime())).magnitude;
        }


        internal void PullIn(Vessel vessel, bool onBelly)
        {
            Take(vessel, TargetRotation(vessel, onBelly), BeamPath.Step.Approach);
        }


        /// <summary>Brings the ship in the berth out</summary>
        internal void BringOut()
        {
            if (Ship != null && Step == BeamPath.Step.Berthed)
            {
                Take(Ship, targetRotation, BeamPath.Step.Lift);
            }
        }


        /// <summary>Lets the ship go, wherever it is</summary>
        internal void Stop()
        {
            if (Ship != null)
            {
                Ship.OnFlyByWire -= NoControl;
            }
            Ship = null;
            path = null;
            reference = null;
            SetLock(false);
        }


        private void Take(Vessel vessel, Quaternion rotation, BeamPath.Step step)
        {
            Stop();
            StationGuests.Remove(vessel.id);
            Ship = vessel;
            reference = vessel.ReferenceTransform;
            targetRotation = rotation;
            Bounds size = Measure(vessel, rotation);
            path = new BeamPath(station.layout, -size.min.y, size.max.z, step);
            vessel.ActionGroups.SetGroup(KSPActionGroup.SAS, false);
            vessel.ActionGroups.SetGroup(KSPActionGroup.RCS, false);
            vessel.OnFlyByWire += NoControl;
            if (vessel == FlightGlobals.ActiveVessel)
            {
                FlightInputHandler.state.mainThrottle = 0f;
            }
        }


        // the engines and reaction wheels don't work against the beam
        private static void NoControl(FlightCtrlState state)
        {
            state.Neutralize();
            state.mainThrottle = 0f;
        }


        // no time warp while the beam moves the ship
        private void SetLock(bool isLocked)
        {
            if (isLocked == hasLock)
            {
                return;
            }
            hasLock = isLocked;
            if (isLocked)
            {
                InputLockManager.SetControlLock(ControlTypes.TIMEWARP, controlLock);
            }
            else
            {
                InputLockManager.RemoveControlLock(controlLock);
            }
        }

        #endregion


        #region moving

        /// <summary>Every physics step</summary>
        internal void Update()
        {
            if (Ship == null)
            {
                // (destroyed, or none)
                if (path != null)
                {
                    Stop();
                }
                FindBerthed();
                return;
            }
            if (Ship.state == Vessel.State.DEAD || !Ship.loaded)
            {
                Stop();
                return;
            }
            if (Ship.packed)
            {
                // time warp: one in the berth stays there (StationGuests), on the way the beam lets go
                if (Step != BeamPath.Step.Berthed)
                {
                    Stop();
                }
                return;
            }
            if (reference == null)
            {
                // the part is gone
                reference = Ship.ReferenceTransform;
            }

            Transform frame = station.Transform;
            Vector3 center = frame.InverseTransformPoint(Ship.CoM);
            Quaternion turn = targetRotation * Quaternion.Inverse(Quaternion.Inverse(frame.rotation) * reference.rotation);
            turn.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }
            if (float.IsInfinity(axis.x) || float.IsNaN(axis.x))
            {
                axis = Vector3.up;
                angle = 0f;
            }

            BeamPath.Step before = path.step;
            path.Advance(center, Mathf.Abs(angle) < 3f, station.IsTouchedBy(Ship));
            SetLock(path.step != BeamPath.Step.Berthed && Ship == FlightGlobals.ActiveVessel);
            if (path.step == BeamPath.Step.Done)
            {
                MiscUtils.HUDMessage(Ship.GetDisplayName() + " released", 5, 2);
                Stop();
                return;
            }
            bool isBerthed = path.step == BeamPath.Step.Berthed;
            if (isBerthed && before != path.step)
            {
                berthedCenter = center;
                // where it stands now is its orientation: on uneven landing legs it can be a little different
                targetRotation = Quaternion.Inverse(frame.rotation) * reference.rotation;
                angle = 0f;
                MiscUtils.HUDMessage(Ship.GetDisplayName() + " is in the berth", 5, 2);
            }

            Vector3 speed = isBerthed ? Vector3.ClampMagnitude((berthedCenter - center) * 2f, 0.5f) : path.Velocity(center);
            Vector3 turning = axis * Mathf.Clamp(angle * Mathf.Deg2Rad * 0.8f, -maxTurn, maxTurn);
            Move(frame.TransformDirection(speed), frame.TransformDirection(turning), isBerthed);
        }


        /// <summary>A ship that was in the berth when the game was saved or time was warped</summary>
        private void FindBerthed()
        {
            foreach (Vessel vessel in FlightGlobals.VesselsLoaded)
            {
                if (vessel.packed || vessel.state == Vessel.State.DEAD)
                {
                    continue;
                }
                StationGuests.Guest guest = StationGuests.Berthed(vessel);
                if (guest == null || guest.stationName != station.name || !station.IsAboard(vessel))
                {
                    continue;
                }
                Transform frame = station.Transform;
                Take(vessel, Quaternion.Inverse(frame.rotation) * vessel.ReferenceTransform.rotation, BeamPath.Step.Berthed);
                berthedCenter = frame.InverseTransformPoint(vessel.CoM);
                return;
            }
        }


        /// <summary>
        /// Brings all parts of the ship to the speed they have in a solid body that moves and turns like this, relative to
        /// the station
        /// </summary>
        private void Move(Vector3 velocity, Vector3 turning, bool isHeld)
        {
            double now = Planetarium.GetUniversalTime();
            station.GetState(now, out Vector3d position, out Vector3d orbitVelocity);
            velocity += station.PointVelocity(Ship.CoM, now);
            turning += (Vector3)SpaceStation.AngularVelocity(position, orbitVelocity);
            float maxChange = (isHeld ? holdAcceleration : maxAcceleration) * Time.fixedDeltaTime;
            float maxTurnChange = (isHeld ? holdTurnAcceleration : maxTurnAcceleration) * Time.fixedDeltaTime;

            // the change of the ship as a whole is limited, and the same for all parts. How the parts move against each
            // other is taken out completely.
            Vector3 shipTurning = Ship.ReferenceTransform.rotation * Ship.angularVelocity;
            Vector3 newVelocity = Ship.rb_velocity + Vector3.ClampMagnitude(velocity - Ship.rb_velocity, maxChange);
            Vector3 newTurning = shipTurning + Vector3.ClampMagnitude(turning - shipTurning, maxTurnChange);
            foreach (Part part in Ship.parts)
            {
                Move(part.rb, newVelocity, newTurning);
                Move(part.servoRb, newVelocity, newTurning);
            }
        }


        private void Move(Rigidbody body, Vector3 velocity, Vector3 turning)
        {
            if (body == null || body.isKinematic)
            {
                return;
            }
            Vector3 target = velocity + Vector3.Cross(turning, body.worldCenterOfMass - Ship.CoM);
            body.AddForce(target - body.velocity, ForceMode.VelocityChange);
            body.AddTorque(turning - body.angularVelocity, ForceMode.VelocityChange);
        }

        #endregion


        #region ship

        /// <summary>
        /// The ship's orientation in the berth, in the station's coordinates: upright like on a launch pad (turned the
        /// shortest way), or on its belly with the nose to the opening
        /// </summary>
        private Quaternion TargetRotation(Vessel vessel, bool onBelly)
        {
            // KSP: a ship's nose is its up, and its belly is its forward
            if (onBelly)
            {
                return Quaternion.LookRotation(Vector3.down, Vector3.forward);
            }
            Quaternion rotation = Quaternion.Inverse(station.Transform.rotation) * vessel.ReferenceTransform.rotation;
            return Quaternion.FromToRotation(rotation * Vector3.up, Vector3.up) * rotation;
        }


        /// <summary>
        /// The ship's size around its center of mass, when it has the orientation (in the station's coordinates)
        /// </summary>
        private static Bounds Measure(Vessel vessel, Quaternion rotation)
        {
            Quaternion toTarget = rotation * Quaternion.Inverse(vessel.ReferenceTransform.rotation);
            Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
            List<Collider> colliders = new List<Collider>();
            foreach (Part part in vessel.parts)
            {
                part.GetComponentsInChildren(colliders);
                foreach (Collider collider in colliders)
                {
                    if (!collider.enabled || collider.isTrigger)
                    {
                        continue;
                    }
                    GetBox(collider, out Bounds box, out Matrix4x4 toWorld);
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                        bounds.Encapsulate(toTarget * (toWorld.MultiplyPoint3x4(corner) - vessel.CoM));
                    }
                }
            }
            return bounds;
        }


        /// <summary>A box around a collider, as tight as it is easy to get</summary>
        private static void GetBox(Collider collider, out Bounds box, out Matrix4x4 toWorld)
        {
            toWorld = collider.transform.localToWorldMatrix;
            if (collider is MeshCollider mesh && mesh.sharedMesh != null)
            {
                box = mesh.sharedMesh.bounds;
            }
            else if (collider is BoxCollider cube)
            {
                box = new Bounds(cube.center, cube.size);
            }
            else
            {
                box = collider.bounds;
                toWorld = Matrix4x4.identity;
            }
        }

        #endregion
    }
}
