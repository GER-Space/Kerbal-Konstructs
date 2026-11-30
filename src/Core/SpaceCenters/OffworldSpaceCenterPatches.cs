using HarmonyLib;
using KSP.UI;
using KSP.UI.Screens;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Harmony patches of the Space Center scene at a launch site on another body (OffworldSpaceCenter).
    /// Based on the Offworld Space Centers mod by yayafino (MIT license).
    /// </summary>
    [HarmonyPatch(typeof(PSystemSetup), "SetSpaceCentre")]
    internal static class SetSpaceCentrePatch
    {
        private static void Prefix(PSystemSetup __instance)
        {
            OffworldSpaceCenter.OnSetSpaceCentre(__instance);
        }
    }


    [HarmonyPatch(typeof(SpaceCenterCamera2), "Start")]
    internal static class SpaceCenterCameraStartPatch
    {
        private static void Prefix(SpaceCenterCamera2 __instance)
        {
            OffworldSpaceCenter.OnCameraStart(__instance);
        }
    }


    /// <summary>
    /// KSP puts a "Fly / Recover" marker over every vessel landed on the home world; at a site on another body the
    /// markers are made for the vessels landed at the site instead (KSP's markers, buttons and dismiss handler)
    /// </summary>
    [HarmonyPatch(typeof(KSCVesselMarkers), "SpawnVesselMarkers")]
    internal static class VesselMarkersPatch
    {
        private static readonly AccessTools.FieldRef<KSCVesselMarkers, List<KSCVesselMarker>> markersField = AccessTools.FieldRefAccess<KSCVesselMarkers, List<KSCVesselMarker>>("markers");
        // vessels this close to the site get a marker (at least the recovery radius)
        private const double minRange = 5000d;
        private const int maxWaitFrames = 900;

        private static bool Prefix(KSCVesselMarkers __instance)
        {
            if (!OffworldSpaceCenter.Active)
            {
                return true;
            }
            __instance.StartCoroutine(SpawnAtSite(__instance));
            return false;
        }

        private static IEnumerator SpawnAtSite(KSCVesselMarkers vesselMarkers)
        {
            // the markers keep the main camera when they start: wait for the scene's camera
            for (int i = 0; i < maxWaitFrames && Camera.main == null; i++)
            {
                yield return null;
            }
            if (vesselMarkers == null || Camera.main == null || !OffworldSpaceCenter.Active)
            {
                yield break;
            }
            List<KSCVesselMarker> markers = markersField(vesselMarkers);
            Callback<Vessel, KSCVesselMarker.DismissAction> onDismiss = AccessTools.MethodDelegate<Callback<Vessel, KSCVesselMarker.DismissAction>>(
                AccessTools.Method(typeof(KSCVesselMarkers), "OnMarkerDismiss"), vesselMarkers);
            StaticInstance site = OffworldSpaceCenter.Site.staticInstance;
            CelestialBody body = OffworldSpaceCenter.Body;
            double range = Math.Max(RecoveryZones.Radius, minRange);
            foreach (Vessel vessel in FlightGlobals.Vessels)
            {
                if (vessel == null || vessel.mainBody != body || !vessel.LandedOrSplashed ||
                    vessel.vesselType == VesselType.DeployedSciencePart || vessel.vesselType == VesselType.DroppedPart)
                {
                    continue;
                }
                if (RecoveryZones.Distance(body, vessel.latitude, vessel.longitude, site.RefLatitude, site.RefLongitude) > range)
                {
                    continue;
                }
                try
                {
                    KSCVesselMarker marker = KSCVesselMarker.Create(vessel, onDismiss);
                    if (marker != null)
                    {
                        markers.Add(marker);
                    }
                }
                catch (Exception e)
                {
                    Log.Normal("No vessel marker for " + vessel.vesselName + ": " + e.Message);
                }
            }
        }
    }


    /// <summary>
    /// KSP's "warp to next morning" uses the local time at the KSC and the home world's day: at a site on another body
    /// it uses the site's local time and that body's solar day
    /// </summary>
    [HarmonyPatch(typeof(UIWarpToNextMorning), "Setup", new[] { typeof(double) }, new[] { ArgumentType.Ref })]
    internal static class WarpToMorningPatch
    {
        // the part of the local day KSP warps to
        private const double dawn = 0.3d;
        private const double margin = 60d;

        private static bool Prefix(ref double timeToDaylight)
        {
            if (!OffworldSpaceCenter.Active || HighLogic.LoadedScene != GameScenes.SPACECENTER || Sun.Instance == null)
            {
                return true;
            }
            CelestialBody body = OffworldSpaceCenter.Body;
            StaticInstance site = OffworldSpaceCenter.Site.staticInstance;
            double localTime = Sun.Instance.GetLocalTimeAtPosition(site.RefLatitude, site.RefLongitude, body);
            double day = SolarDay(body);
            if (double.IsNaN(localTime) || double.IsNaN(day) || double.IsInfinity(day) || day <= 0d)
            {
                return true;
            }
            timeToDaylight = UtilMath.WrapAround(dawn - localTime, 0d, 1d) * day + margin;
            return false;
        }

        /// <summary>
        /// The solar day: the rotation combined with the planet's (for a moon its planet's) year, 1 / (1/rotation - 1/year)
        /// </summary>
        private static double SolarDay(CelestialBody body)
        {
            double rotation = body.rotationPeriod;
            if (rotation == 0d || double.IsNaN(rotation))
            {
                return double.NaN;
            }
            CelestialBody sun = Planetarium.fetch?.Sun;
            CelestialBody planet = body;
            for (int i = 0; i < 16 && planet.referenceBody != null && planet.referenceBody != planet && planet.referenceBody != sun; i++)
            {
                planet = planet.referenceBody;
            }
            double year = (planet.orbit != null && planet.referenceBody != planet) ? planet.orbit.period : 0d;
            double inverse = 1d / rotation - ((year > 0d) ? 1d / year : 0d);
            return (Math.Abs(inverse) < 1e-12) ? Math.Abs(rotation) : Math.Abs(1d / inverse);
        }
    }
}
