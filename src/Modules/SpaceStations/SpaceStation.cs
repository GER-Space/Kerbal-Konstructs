using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// A station with an orbit of its own: it isn't a vessel and isn't fixed to a planet. Its place comes from the orbit at
    /// any time. In the flight scene it has a model on a kinematic rigidbody, near the active vessel.
    /// Its up is away from the planet (what KSP takes for up as well), and the wharf opens in the direction of flight.
    /// </summary>
    internal class SpaceStation
    {
        /// <summary>
        /// The layer of the model: the one of parts. In the scenery layer (15, all other statics) KSP takes a vessel that
        /// touches it for landed on the planet.
        /// </summary>
        internal const int Layer = 0;

        /// <summary>The model is shown up to this distance from the active vessel (m)</summary>
        private const double modelRange = 50000;

        internal readonly string name;
        internal readonly string title;
        /// <summary>Only in games with KK's debug mode switched on</summary>
        internal readonly bool isDebugOnly;
        internal readonly CelestialBody body;
        internal readonly Orbit orbit;
        /// <summary>Acceleration in the wharf (m/s²)</summary>
        internal readonly float gravity;
        internal readonly StationLayout layout = new StationLayout();

        private GameObject model;
        private Rigidbody rigidbody;
        private readonly HashSet<Collider> colliders = new HashSet<Collider>();


        private SpaceStation(ConfigNode node, CelestialBody body, Orbit orbit)
        {
            this.body = body;
            this.orbit = orbit;
            name = node.GetValue("name");
            title = node.HasValue("title") ? node.GetValue("title") : name;
            float.TryParse(node.GetValue("gravity") ?? "9.81", out gravity);
            bool.TryParse(node.GetValue("debugOnly") ?? "False", out isDebugOnly);
        }


        #region config

        /// <summary>
        /// A KK_SpaceStation node, or null (with an error in the log) when it can't be used
        /// </summary>
        internal static SpaceStation FromConfig(ConfigNode node)
        {
            string name = node.GetValue("name");
            ConfigNode orbitNode = node.GetNode("Orbit");
            if (string.IsNullOrEmpty(name) || orbitNode == null)
            {
                Log.UserError("Space station without a name or an Orbit node: " + name);
                return null;
            }
            string bodyName = orbitNode.GetValue("body");
            CelestialBody body = FlightGlobals.Bodies.Find(b => b.bodyName == bodyName);
            if (body == null)
            {
                Log.UserError("Space station " + name + ": there is no planet or moon " + bodyName);
                return null;
            }

            double semiMajorAxis = Number(orbitNode, "semiMajorAxis", body.Radius + Number(orbitNode, "altitude", 0));
            double eccentricity = Number(orbitNode, "eccentricity", 0);
            string problem = OrbitProblem(body, semiMajorAxis, eccentricity);
            if (problem != null)
            {
                Log.UserError("Space station " + name + ": " + problem);
                return null;
            }
            Orbit orbit = new Orbit(Number(orbitNode, "inclination", 0), eccentricity, semiMajorAxis, Number(orbitNode, "LAN", 0),
                Number(orbitNode, "argumentOfPeriapsis", 0), Number(orbitNode, "meanAnomalyAtEpoch", 0), Number(orbitNode, "epoch", 0), body);
            return new SpaceStation(node, body, orbit);
        }


        private static double Number(ConfigNode node, string key, double standard)
        {
            string value = node.GetValue(key);
            return (value != null && double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number)) ? number : standard;
        }


        /// <summary>
        /// What is wrong with an orbit, or null. Near a planet KSP turns the game world with it (inverseRotThresholdAltitude),
        /// there a station can't stand still in it.
        /// </summary>
        private static string OrbitProblem(CelestialBody body, double semiMajorAxis, double eccentricity)
        {
            if (eccentricity < 0 || eccentricity >= 1)
            {
                return "the eccentricity must be 0 or more and less than 1";
            }
            double lowest = semiMajorAxis * (1 - eccentricity) - body.Radius;
            double lowestAllowed = Math.Max(body.inverseRotThresholdAltitude, body.atmosphere ? body.atmosphereDepth : 0) + 5000;
            if (lowest < lowestAllowed)
            {
                return "the orbit is too low, it must stay above " + (lowestAllowed / 1000).ToString("0") + " km at " + body.bodyName;
            }
            if (semiMajorAxis * (1 + eccentricity) > body.sphereOfInfluence)
            {
                return "the orbit leaves the sphere of influence of " + body.bodyName;
            }
            return null;
        }

        #endregion


        #region place

        /// <summary>Position and velocity relative to the body, in KSP's world axes</summary>
        internal void GetState(double time, out Vector3d position, out Vector3d velocity)
        {
            position = orbit.getRelativePositionAtUT(time).xzy;
            velocity = orbit.getOrbitalVelocityAtUT(time).xzy;
        }


        internal Vector3d WorldPosition(double time)
        {
            return body.position + orbit.getRelativePositionAtUT(time).xzy;
        }


        internal static Quaternion Rotation(Vector3d position, Vector3d velocity)
        {
            Vector3d up = position.normalized;
            Vector3d forward = (velocity - up * Vector3d.Dot(velocity, up)).normalized;
            return Quaternion.LookRotation(forward, up);
        }


        /// <summary>How the station turns with its orbit (rad/s)</summary>
        internal static Vector3d AngularVelocity(Vector3d position, Vector3d velocity)
        {
            return Vector3d.Cross(position, velocity) / position.sqrMagnitude;
        }


        /// <summary>
        /// Puts the model where the station is at the time. During a physics step (isPhysicsStep) it goes there in the step:
        /// before it, it is where the station was at the previous time, moved by KSP with the game world. So PhysX knows its
        /// speed, which is none while the game world is held to this station (StationManager).
        /// </summary>
        internal void Place(double time, double previousTime, bool isPhysicsStep)
        {
            GetState(time, out Vector3d position, out Vector3d velocity);
            Vector3d world = body.position + position;
            Vessel vessel = FlightGlobals.ActiveVessel;
            bool isNear = vessel != null && (world - vessel.GetWorldPos3D()).sqrMagnitude < modelRange * modelRange;
            if (!isNear)
            {
                if (model != null && model.activeSelf)
                {
                    model.SetActive(false);
                }
                return;
            }
            if (model == null)
            {
                Spawn();
            }
            if (!model.activeSelf)
            {
                model.SetActive(true);
            }

            Quaternion rotation = Rotation(position, velocity);
            if (!isPhysicsStep || vessel.packed || previousTime == time)
            {
                model.transform.SetPositionAndRotation(world, rotation);
                Physics.SyncTransforms();
                return;
            }
            GetState(previousTime, out Vector3d previous, out Vector3d previousVelocity);
            Vector3d start = body.position + previous + Krakensbane.GetFrameVelocity() * Time.fixedDeltaTime;
            model.transform.SetPositionAndRotation(start, Rotation(previous, previousVelocity));
            Physics.SyncTransforms();
            rigidbody.MovePosition(world);
            rigidbody.MoveRotation(rotation);
        }

        #endregion


        #region model

        private void Spawn()
        {
            model = new GameObject("KK_SpaceStation_" + name) { layer = Layer };
            rigidbody = model.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;
            rigidbody.mass = 10000f;
            rigidbody.interpolation = RigidbodyInterpolation.None;
            StationPlaceholder.Build(model.transform, layout);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                colliders.Add(collider);
            }
            Log.Normal("Space station spawned: " + name + ", colliders: " + colliders.Count);
        }


        internal void Remove()
        {
            if (model != null)
            {
                UnityEngine.Object.Destroy(model);
            }
            model = null;
            rigidbody = null;
            colliders.Clear();
        }


        /// <summary>The model is there (near the active vessel)</summary>
        internal bool IsShown => model != null && model.activeSelf;

        internal Transform Transform => model.transform;


        /// <summary>A part of the vessel touches the station</summary>
        internal bool IsTouchedBy(Vessel vessel)
        {
            foreach (Part part in vessel.parts)
            {
                for (int i = part.currentCollisions.Count - 1; i >= 0; i--)
                {
                    Collider collider = part.currentCollisions.KeyAt(i);
                    if (collider != null && colliders.Contains(collider))
                    {
                        return true;
                    }
                }
            }
            return false;
        }


        internal bool IsAboard(Vessel vessel)
        {
            return IsShown && vessel.mainBody == body && layout.IsAboard(Transform.InverseTransformPoint(vessel.GetWorldPos3D()));
        }


        /// <summary>The velocity of a point that is fixed to the station, in the game world (as rigidbodies have it)</summary>
        internal Vector3 PointVelocity(Vector3 world, double time)
        {
            GetState(time, out Vector3d position, out Vector3d velocity);
            Vector3d turning = Vector3d.Cross(AngularVelocity(position, velocity), (Vector3d)world - (body.position + position));
            return velocity + turning - Krakensbane.GetFrameVelocity();
        }

        #endregion
    }
}
