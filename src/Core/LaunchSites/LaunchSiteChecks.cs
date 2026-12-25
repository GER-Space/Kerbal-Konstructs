using CustomPreLaunchChecks;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;


namespace KerbalKonstructs.Core
{
    internal class LaunchSiteChecks
    {
        /// <summary>
        /// Registers KK's own pre-launch checks. KSP's FindVesselsLandedAt is replaced by the Harmony patches
        /// at the end of this file (FindVesselsLandedAtPatch, FindVesselsLandedAtListPatch).
        /// </summary>
        internal static void PrepareSystem()
        {
            CPLC.RegisterCheck(GetSizeCheck);
            CPLC.RegisterCheck(GetMassCheck);
            CPLC.RegisterCheck(GetPartCheck);

        }


        public static PreFlightTests.IPreFlightTest GetSizeCheck(string launchSiteName)
        {
            return new KKPrelaunchSizeCheck(launchSiteName);
        }
        public static PreFlightTests.IPreFlightTest GetMassCheck(string launchSiteName)
        {
            return new KKPrelaunchMassCheck(launchSiteName);
        }
        public static PreFlightTests.IPreFlightTest GetPartCheck(string launchSiteName)
        {
            return new KKPrelaunchPartCheck(launchSiteName);
        }


        /// <summary>
        ///  Checks the size of non-Squad LaunchSites
        /// </summary>
        public class KKPrelaunchSizeCheck : PreFlightTests.IPreFlightTest
        {

            private Vector3 shipSize;
            private KKLaunchSite launchSite;

            private bool allowLaunch = false;


            public KKPrelaunchSizeCheck(string launchSiteName)
            {
                if (HighLogic.LoadedScene == GameScenes.EDITOR)
                {
                    shipSize = ShipConstruction.CalculateCraftSize(EditorLogic.fetch.ship);
                    launchSite = LaunchSiteManager.GetLaunchSiteByName(launchSiteName);
                }
                else
                {
                    allowLaunch = true;
                }
            }

            public bool Test()
            {
                if (allowLaunch)
                {
                    return true;
                }

                if (launchSite == null)
                {
                    return true;
                }

                if (launchSite.isSquad)
                {
                    return true;
                }
                if (shipSize == Vector3.zero)
                {
                    return false;
                }

                bool retval = false;
                if (launchSite.LaunchSiteWidth == 0f || launchSite.LaunchSiteWidth > Math.Round(shipSize.x, 1))
                {
                    retval = true;
                }
                if (retval && (launchSite.LaunchSiteLength == 0f || (launchSite.LaunchSiteLength > Math.Round(shipSize.z, 1))))
                {
                    retval = true;
                }
                else
                {
                    retval = false;
                }
                if (retval && (launchSite.LaunchSiteHeight == 0f || (launchSite.LaunchSiteHeight > Math.Round(shipSize.y, 1))))
                {
                    retval = true;
                }
                else
                {
                    retval = false;
                }

                return retval;
            }

            public string GetWarningTitle()
            {
                return ("KK Launch Size Check");
            }


            public string GetWarningDescription()
            {
                return ("Max allowed size is " + launchSite.LaunchSiteWidth + "m x " + launchSite.LaunchSiteLength + "m x " + launchSite.LaunchSiteHeight + "\n"
                    + "Vessel size: " + Math.Round(shipSize.x, 1) + "m x " + Math.Round(shipSize.z, 1) + "m x " + Math.Round(shipSize.y, 1) + "m");
            }

            public string GetProceedOption()
            {
                return null;
            }

            public string GetAbortOption()
            {
                return "Craft is too big for: " + launchSite.LaunchSiteName;
            }
        }



        /// <summary>
        ///  Checks the size of non-Squad LaunchSites
        /// </summary>
        public class KKPrelaunchMassCheck : PreFlightTests.IPreFlightTest
        {

            private float shipMass;
            private KKLaunchSite launchSite;

            private bool allowLaunch = false;


            public KKPrelaunchMassCheck(string launchSiteName)
            {
                if (HighLogic.LoadedScene == GameScenes.EDITOR)
                {
                    shipMass = EditorLogic.fetch.ship.GetTotalMass();
                    launchSite = LaunchSiteManager.GetLaunchSiteByName(launchSiteName);
                }
                else
                {
                    allowLaunch = true;
                }
            }

            public bool Test()
            {
                if (allowLaunch)
                {
                    return true;
                }

                if (launchSite == null)
                {
                    return true;
                }

                if (launchSite.isSquad)
                {
                    return true;
                }
                if (shipMass == 0f)
                {
                    return false;
                }

                if (launchSite.MaxCraftMass == 0f || launchSite.MaxCraftMass > Math.Round(shipMass, 1))
                {
                    return true;
                }
                else
                {
                    return false;
                }

            }



            public string GetWarningTitle()
            {
                return ("KK Vessel Mass Check");
            }


            public string GetWarningDescription()
            {
                return ("Max allowed Mass is " + launchSite.MaxCraftMass + "t\n"
                    + "Vessel Mass: " + Math.Round(shipMass, 1) + "t");
            }

            public string GetProceedOption()
            {
                return null;
            }

            public string GetAbortOption()
            {
                return "Craft is too heavy for: " + launchSite.LaunchSiteName;
            }
        }


        /// <summary>
        ///  Checks the size of non-Squad LaunchSites
        /// </summary>
        public class KKPrelaunchPartCheck : PreFlightTests.IPreFlightTest
        {

            private int shipParts;
            private KKLaunchSite launchSite;

            private bool allowLaunch = false;


            public KKPrelaunchPartCheck(string launchSiteName)
            {
                if (HighLogic.LoadedScene == GameScenes.EDITOR)
                {
                    shipParts = EditorLogic.fetch.ship.parts.Count;
                    launchSite = LaunchSiteManager.GetLaunchSiteByName(launchSiteName);
                }
                else
                {
                    allowLaunch = true;
                }
            }

            public bool Test()
            {
                if (allowLaunch || launchSite == null || launchSite.isSquad)
                {
                    return true;
                }

                if (shipParts == 0)
                {
                    return false;
                }

                if (launchSite.MaxCraftParts == 0 || launchSite.MaxCraftParts > shipParts)
                {
                    return true;
                }
                else
                {
                    return false;
                }

            }

            public string GetWarningTitle()
            {
                return ("KK Vessel Part Check");
            }

            public string GetWarningDescription()
            {
                return ("Max allowed parts are " + launchSite.MaxCraftParts + "\n"
                    + "Vessel part count: " + shipParts);
            }

            public string GetProceedOption()
            {
                return null;
            }

            public string GetAbortOption()
            {
                return "Craft is too complex for: " + launchSite.LaunchSiteName;
            }
        }

        /// <summary>
        /// ReplaceMent for finding vessels
        /// </summary>
        /// <param name="flightState"></param>
        /// <param name="landedAt"></param>
        /// <param name="count"></param>
        /// <param name="name"></param>
        /// <param name="idx"></param>
        /// <param name="vType"></param>
        public static void FindVesselsLandedAtKK(FlightState flightState, string landedAt, out int count, out string name, out int idx, out VesselType vType)
        {
            float maxDistance = 100f;

            int vesselIndex = 0;
            KKLaunchSite launchSite = LaunchSiteManager.GetLaunchSiteByName(landedAt);
            count = 0;
            name = string.Empty;
            idx = 0;
            vType = VesselType.Debris;

            if (flightState != null)
            {
                foreach (ProtoVessel vessel in flightState.protoVessels)
                {
                    if (vessel == null)
                    {
                        continue;
                    }

                    if (VesselAtLaunchSite(vessel, launchSite, maxDistance, landedAt))
                    {
                        count++;
                        name = vessel.vesselName;
                        idx = vesselIndex;
                        vType = vessel.vesselType;
                        break;
                    }
                    vesselIndex++;
                }
            }
        }

        public static List<ProtoVessel> FindVesselsLandedAt2(FlightState flightState, string landedAt)
        {
            float maxDistance = 100f;
            List<ProtoVessel> list = new List<ProtoVessel>();
            if (flightState != null)
            {
                KKLaunchSite launchSite = LaunchSiteManager.GetLaunchSiteByName(landedAt);

                foreach (ProtoVessel vessel in flightState.protoVessels)
                {
                    if (vessel == null)
                    {
                        continue;
                    }

                    if (VesselAtLaunchSite(vessel, launchSite, maxDistance, landedAt))
                    {
                        list.Add(vessel);
                    }
                }
            }
            return list;
        }

        public static bool VesselAtLaunchSite(ProtoVessel vessel, KKLaunchSite launchSite, float maxDistance, string landedAt)
        {
            if (launchSite == null || launchSite.isSquad)
            {
                if (vessel.landedAt.Contains(landedAt))
                {
                    return true;
                }
                else if (launchSite == null)
                {
                    Log.Normal($"Launchsite is null, did not find vessel ({vessel.vesselName}) at Squad launchsite");
                    return false;
                }
            }

            if (vessel.situation != Vessel.Situations.SPLASHED && vessel.situation != Vessel.Situations.LANDED && vessel.situation != Vessel.Situations.PRELAUNCH)
            {
                return false;
            }
            if (vessel.orbitSnapShot.ReferenceBodyIndex != launchSite.body.flightGlobalsIndex)
            {
                return false;
            }
            if (!GetSpawnLatLon(launchSite, out double siteLatitude, out double siteLongitude))
            {
                // one of KSP's own sites without a spawn point KK knows: only the name counts, like in KSP
                return false;
            }

            double distance = SurfaceDistance(launchSite.body, vessel.latitude, vessel.longitude, siteLatitude, siteLongitude);
            if (distance < maxDistance)
            {
                Log.Normal($"Found Vessel ({vessel.vesselName}) at Launchsite with distance: " + distance);
                return true;
            }
            return false;
        }

        /// <summary>
        /// The lat / lon of the point vessels are launched from (the site's static, when that has no such transform).
        /// Not from the world position: that is a float, and bodies far away from the scene's origin are in steps of up
        /// to kilometers there. Instead it is the group center's (double) plus the position relative to it.
        /// False for KSP's own sites without a spawn point.
        /// </summary>
        private static bool GetSpawnLatLon(KKLaunchSite launchSite, out double latitude, out double longitude)
        {
            latitude = 0d;
            longitude = 0d;
            StaticInstance instance = launchSite.staticInstance;

            Transform spawnPoint = null;
            if (!string.IsNullOrEmpty(launchSite.LaunchPadTransform) && instance.mesh != null)
            {
                spawnPoint = instance.mesh.transform.Find(launchSite.LaunchPadTransform);
            }
            if (spawnPoint == null)
            {
                if (launchSite.isStockSite)
                {
                    return false;
                }
                spawnPoint = instance.gameObject.transform;
            }

            // position in the group, up to the object that carries the group's statics
            GroupCenter center = instance.groupCenter;
            Transform groupTransform = center?.anchorTransform;
            Vector3 position = Vector3.zero;
            Transform current = spawnPoint;
            while (current != null && current != groupTransform)
            {
                position = current.localPosition + current.localRotation * Vector3.Scale(current.localScale, position);
                current = current.parent;
            }

            if (current == null)
            {
                // KSP's own objects (KSC2, Making History) are not in KK's groups; they are on the home world
                launchSite.body.GetLatLonAlt(spawnPoint.position, out latitude, out longitude, out double _);
                return true;
            }

            Vector3d centerPosition = launchSite.body.GetWorldSurfacePosition(center.RefLatitude, center.RefLongitude, center.RadiusOffset);
            Vector3d offset = groupTransform.rotation * Vector3.Scale(groupTransform.lossyScale, position);
            launchSite.body.GetLatLonAlt(centerPosition + offset, out latitude, out longitude, out double _);
            return true;
        }

        /// <summary>
        /// The distance between two points (in degrees) along the surface of a body, in meters at sea level
        /// </summary>
        internal static double SurfaceDistance(CelestialBody body, double latitudeA, double longitudeA, double latitudeB, double longitudeB)
        {
            // haversine: also precise for a few meters
            double sinLat = Math.Sin((latitudeB - latitudeA) * Math.PI / 360d);
            double sinLon = Math.Sin((longitudeB - longitudeA) * Math.PI / 360d);
            double h = sinLat * sinLat + Math.Cos(latitudeA * Math.PI / 180d) * Math.Cos(latitudeB * Math.PI / 180d) * sinLon * sinLon;
            return 2d * body.Radius * Math.Asin(Math.Min(1d, Math.Sqrt(h)));
        }
    }


    /// <summary>
    /// KSP's ShipConstruction.FindVesselsLandedAt (the overload with the out parameters) only knows the stock sites:
    /// replaced by LaunchSiteChecks.FindVesselsLandedAtKK, which finds vessels on KK's launch sites too.
    /// </summary>
    [HarmonyPatch]
    internal static class FindVesselsLandedAtPatch
    {
        static MethodBase TargetMethod()
        {
            return typeof(ShipConstruction).GetMethods(BindingFlags.Static | BindingFlags.Public)
                .FirstOrDefault(mi => mi.Name == "FindVesselsLandedAt" && mi.GetParameters().Length == 6);
        }

        static bool Prefix(FlightState __0, string __1, ref int __2, ref string __3, ref int __4, ref VesselType __5)
        {
            LaunchSiteChecks.FindVesselsLandedAtKK(__0, __1, out __2, out __3, out __4, out __5);
            return false;
        }
    }


    /// <summary>
    /// KSP's ShipConstruction.FindVesselsLandedAt (the overload returning the list) only knows the stock sites:
    /// replaced by LaunchSiteChecks.FindVesselsLandedAt2, which finds vessels on KK's launch sites too.
    /// </summary>
    [HarmonyPatch]
    internal static class FindVesselsLandedAtListPatch
    {
        static MethodBase TargetMethod()
        {
            return typeof(ShipConstruction).GetMethods(BindingFlags.Static | BindingFlags.Public)
                .FirstOrDefault(mi => mi.Name == "FindVesselsLandedAt" && mi.GetParameters().Length == 2);
        }

        static bool Prefix(FlightState __0, string __1, ref List<ProtoVessel> __result)
        {
            __result = LaunchSiteChecks.FindVesselsLandedAt2(__0, __1);
            return false;
        }
    }
}