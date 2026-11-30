using KerbalKonstructs.Modules;
using System;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Recovery zones: the circles of the recovery radius (KK setting) around KK's space centers (launch sites and
    /// recovery bases; in career games only open ones). Inside a zone a vessel is recovered at full value, and on another
    /// planet or moon (KK setting "Recovery on other planets") it can be recovered at all (RecoveryPatches).
    /// The idea comes from the Offworld Space Centers mod by yayafino (MIT license).
    /// </summary>
    internal static class RecoveryZones
    {
        private static KKCustomParameters0 Settings => HighLogic.CurrentGame?.Parameters.CustomParams<KKCustomParameters0>();

        /// <summary>
        /// Recovery radius in meters
        /// </summary>
        internal static double Radius => (Settings != null) ? Settings.recoveryRadius : 2500d;

        internal static bool OffworldEnabled => Settings != null && Settings.enableOffworldRecovery;


        /// <summary>
        /// The nearest space center on the body and its distance (great circle at sea level), or null
        /// </summary>
        internal static CustomSpaceCenter Nearest(CelestialBody body, double latitude, double longitude, out double distance)
        {
            distance = double.PositiveInfinity;
            if (body == null)
            {
                return null;
            }
            bool career = CareerUtils.isCareerGame;
            Vector3d position = body.GetRelSurfaceNVector(latitude, longitude);
            CustomSpaceCenter nearest = null;
            foreach (CustomSpaceCenter spaceCenter in SpaceCenterManager.spaceCenters)
            {
                StaticInstance instance = spaceCenter.staticInstance;
                if (instance == null || instance.CelestialBody != body)
                {
                    continue;
                }
                try
                {
                    if (career && !spaceCenter.isOpen)
                    {
                        continue;
                    }
                }
                catch (Exception)
                {
                    continue;
                }
                double siteDistance = Distance(body, position, instance.RefLatitude, instance.RefLongitude);
                if (siteDistance < distance)
                {
                    distance = siteDistance;
                    nearest = spaceCenter;
                }
            }
            return nearest;
        }


        /// <summary>
        /// Great circle distance at sea level
        /// </summary>
        internal static double Distance(CelestialBody body, double latitude1, double longitude1, double latitude2, double longitude2)
        {
            return Distance(body, body.GetRelSurfaceNVector(latitude1, longitude1), latitude2, longitude2);
        }


        private static double Distance(CelestialBody body, Vector3d position, double latitude, double longitude)
        {
            double cos = Vector3d.Dot(position, body.GetRelSurfaceNVector(latitude, longitude));
            return Math.Acos(Math.Max(-1d, Math.Min(1d, cos))) * body.Radius;
        }


        /// <summary>
        /// The space center whose recovery zone the position is in, or null
        /// </summary>
        internal static CustomSpaceCenter ZoneAt(CelestialBody body, double latitude, double longitude, out double distance)
        {
            CustomSpaceCenter nearest = Nearest(body, latitude, longitude, out distance);
            return (nearest != null && distance <= Radius) ? nearest : null;
        }


        /// <summary>
        /// A landed or splashed vessel on another planet or moon, in a recovery zone (with the setting on)
        /// </summary>
        internal static CustomSpaceCenter OffworldZone(Vessel vessel, out double distance)
        {
            distance = double.PositiveInfinity;
            if (!OffworldEnabled || vessel == null || vessel.mainBody == null || vessel.mainBody.isHomeWorld || !vessel.LandedOrSplashed || vessel.state == Vessel.State.DEAD)
            {
                return null;
            }
            return ZoneAt(vessel.mainBody, vessel.latitude, vessel.longitude, out distance);
        }


        /// <summary>
        /// The zone a vessel being recovered is in (landed, splashed or on the launch pad), or null. On the home world
        /// the KK setting "Disable Remote Recovery" switches the zones off, on other bodies "Recovery on other planets".
        /// </summary>
        internal static CustomSpaceCenter ZoneForRecovery(ProtoVessel protoVessel)
        {
            if (protoVessel == null || HighLogic.CurrentGame == null)
            {
                return null;
            }
            Vessel.Situations situation = protoVessel.situation;
            if (situation != Vessel.Situations.LANDED && situation != Vessel.Situations.SPLASHED && situation != Vessel.Situations.PRELAUNCH)
            {
                return null;
            }
            CelestialBody body = BodyOf(protoVessel);
            if (body == null || (body.isHomeWorld ? KerbalKonstructs.instance.disableRemoteRecovery : !OffworldEnabled))
            {
                return null;
            }
            return ZoneAt(body, protoVessel.latitude, protoVessel.longitude, out double distance);
        }


        internal static CelestialBody BodyOf(ProtoVessel protoVessel)
        {
            if (protoVessel == null)
            {
                return null;
            }
            if (protoVessel.vesselRef != null && protoVessel.vesselRef.mainBody != null)
            {
                return protoVessel.vesselRef.mainBody;
            }
            int index = (protoVessel.orbitSnapShot != null) ? protoVessel.orbitSnapShot.ReferenceBodyIndex : -1;
            return (index >= 0 && index < FlightGlobals.Bodies.Count) ? FlightGlobals.Bodies[index] : null;
        }


        internal static string FormatDistance(double meters)
        {
            return (meters < 1000d) ? meters.ToString("N0") + " m" : (meters / 1000d).ToString("N1") + " km";
        }
    }
}
