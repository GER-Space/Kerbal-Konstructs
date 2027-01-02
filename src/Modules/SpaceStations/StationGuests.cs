using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// The vessels in the stations' wharfs. KSP moves a packed vessel (time warp, loading, far away) on its own orbit, which
    /// would take it slowly out of the station and through its walls. These vessels are put back to their place in the
    /// wharf in every step, with the orbit that belongs to it. They are saved with the game.
    /// </summary>
    internal static class StationGuests
    {
        /// <summary>A vessel that is faster than this in the wharf isn't there to stay (m/s)</summary>
        private const float maxSpeed = 3f;

        internal class Guest
        {
            internal string stationName;
            /// <summary>The vessel's root in the station's coordinates</summary>
            internal Vector3 position;
            internal Quaternion rotation;
            /// <summary>The beam holds it in the berth</summary>
            internal bool isBerthed;


            private SpaceStation Station => StationManager.stations.Find(station => station.name == stationName);


            private bool GetPlace(out SpaceStation station, out Vector3d stationPosition, out Vector3d stationVelocity, out Quaternion stationRotation)
            {
                station = Station;
                if (station == null)
                {
                    stationPosition = stationVelocity = Vector3d.zero;
                    stationRotation = Quaternion.identity;
                    return false;
                }
                station.GetState(Planetarium.GetUniversalTime(), out stationPosition, out stationVelocity);
                stationRotation = SpaceStation.Rotation(stationPosition, stationVelocity);
                return true;
            }


            /// <summary>The orbit of the vessel's center of mass at its place, and the vessel's rotation</summary>
            internal void SetOrbit(Vessel vessel)
            {
                if (!GetPlace(out SpaceStation station, out Vector3d stationPosition, out Vector3d stationVelocity, out Quaternion stationRotation))
                {
                    return;
                }
                Quaternion vesselRotation = stationRotation * rotation;
                Vector3d center = stationRotation * position + vesselRotation * vessel.localCoM;
                Vector3d turning = Vector3d.Cross(SpaceStation.AngularVelocity(stationPosition, stationVelocity), center);
                vessel.SetRotation(vesselRotation, false);
                vessel.orbit.UpdateFromStateVectors((stationPosition + center).xzy, (stationVelocity + turning).xzy, station.body, Planetarium.GetUniversalTime());
            }


            internal void SetPosition(Vessel vessel)
            {
                if (GetPlace(out SpaceStation station, out Vector3d stationPosition, out Vector3d _, out Quaternion stationRotation))
                {
                    vessel.SetPosition(station.body.position + stationPosition + (Vector3d)(stationRotation * position));
                }
            }
        }

        private static readonly Dictionary<Guid, Guest> guests = new Dictionary<Guid, Guest>();

        internal static int Count => guests.Count;


        /// <summary>The vessel's place, or null. Only for a packed vessel; a loose one moves by itself.</summary>
        internal static Guest Find(Vessel vessel)
        {
            if (!guests.TryGetValue(vessel.id, out Guest guest) || (vessel.loaded && !vessel.packed))
            {
                return null;
            }
            if (FlightGlobals.overrideOrbit && vessel == FlightGlobals.ActiveVessel)
            {
                // moved to another orbit (cheat menu)
                guests.Remove(vessel.id);
                return null;
            }
            return guest;
        }


        /// <summary>The place the vessel had in a berth when it was packed or saved, or null</summary>
        internal static Guest Berthed(Vessel vessel)
        {
            return (guests.TryGetValue(vessel.id, out Guest guest) && guest.isBerthed) ? guest : null;
        }


        /// <summary>The vessel that was in the berth of a station when it was packed or saved, or null</summary>
        internal static Vessel InBerth(SpaceStation station)
        {
            foreach (KeyValuePair<Guid, Guest> entry in guests)
            {
                if (entry.Value.isBerthed && entry.Value.stationName == station.name)
                {
                    Vessel vessel = FlightGlobals.Vessels.Find(one => one != null && one.id == entry.Key);
                    if (vessel != null)
                    {
                        return vessel;
                    }
                }
            }
            return null;
        }


        internal static void Remove(Guid vessel)
        {
            guests.Remove(vessel);
        }


        /// <summary>
        /// Keeps a loose vessel's place, when it is in the wharf of the station and (nearly) at rest there
        /// </summary>
        internal static void Capture(Vessel vessel, SpaceStation station, StationBeam beam)
        {
            guests.Remove(vessel.id);
            if (station == null || !vessel.loaded || !station.IsAboard(vessel))
            {
                return;
            }
            Vector3 speed = vessel.rb_velocity - station.PointVelocity(vessel.CoM, Planetarium.GetUniversalTime());
            if (speed.sqrMagnitude > maxSpeed * maxSpeed)
            {
                return;
            }
            Transform root = vessel.vesselTransform;
            guests[vessel.id] = new Guest
            {
                stationName = station.name,
                position = station.Transform.InverseTransformPoint(root.position),
                rotation = Quaternion.Inverse(station.Transform.rotation) * root.rotation,
                isBerthed = beam != null && beam.IsBerthed(vessel),
            };
        }


        #region save game

        internal static void Save(ConfigNode node)
        {
            StationManager manager = StationManager.instance;
            if (manager != null && FlightGlobals.ready)
            {
                foreach (Vessel vessel in FlightGlobals.VesselsLoaded)
                {
                    if (!vessel.packed)
                    {
                        Capture(vessel, manager.Held, manager.Beam);
                    }
                }
            }
            foreach (KeyValuePair<Guid, Guest> entry in guests)
            {
                // (vessels that were recovered or destroyed)
                if (FlightGlobals.ready && !FlightGlobals.Vessels.Exists(vessel => vessel != null && vessel.id == entry.Key))
                {
                    continue;
                }
                ConfigNode guest = node.AddNode("Guest");
                guest.AddValue("vessel", entry.Key.ToString("N"));
                guest.AddValue("station", entry.Value.stationName);
                guest.AddValue("position", KSPUtil.WriteVector(entry.Value.position));
                guest.AddValue("rotation", KSPUtil.WriteQuaternion(entry.Value.rotation));
                guest.AddValue("isBerthed", entry.Value.isBerthed);
            }
        }


        internal static void Load(ConfigNode node)
        {
            guests.Clear();
            foreach (ConfigNode entry in node.GetNodes("Guest"))
            {
                if (!Guid.TryParse(entry.GetValue("vessel"), out Guid id) || !entry.HasValue("station") || !entry.HasValue("position") || !entry.HasValue("rotation"))
                {
                    Core.Log.UserWarning("Save game: a vessel in a space station can't be read: " + entry.GetValue("vessel"));
                    continue;
                }
                bool.TryParse(entry.GetValue("isBerthed"), out bool isBerthed);
                guests[id] = new Guest
                {
                    stationName = entry.GetValue("station"),
                    position = KSPUtil.ParseVector3(entry.GetValue("position")),
                    rotation = KSPUtil.ParseQuaternion(entry.GetValue("rotation")),
                    isBerthed = isBerthed,
                };
            }
        }

        #endregion
    }


    /// <summary>Saves the vessels in the stations (StationGuests)</summary>
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT)]
    public class KKStationScenario : ScenarioModule
    {
        public override void OnLoad(ConfigNode node)
        {
            StationGuests.Load(node);
        }


        public override void OnSave(ConfigNode node)
        {
            StationGuests.Save(node);
        }
    }
}
