using HarmonyLib;
using KerbalKonstructs.UI2;
using KSP.Localization;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// "Focus last LaunchSite" for launch sites on other planets and moons: the real Space Center scene runs on that
    /// body, at the site (KK setting "Focus launch sites on other planets").
    ///
    /// KSP sets the Space Center scene up from three fields of PSystemSetup: the PQS mod of the body to activate and to
    /// use as the rotating frame (cb), the PQS (pqs) and the transform the floating origin goes to (scTransform). KSP
    /// stored the home world there, but SetSpaceCentre() uses whatever they hold. Right before it runs, KK points them
    /// at the site's body and at an anchor transform under that body's PQS, on the ground at the site, and puts them
    /// back when the next scene is requested. The Space Center camera finds its PQS and pivot by name: they are set
    /// before it starts. KSP's vessel markers and "warp to morning" are made for the site too (Harmony patches below).
    ///
    /// KSP's buildings stay at the KSC: their buttons in KSP's building picker open the facilities (BuildingPickerPatch).
    /// Based on the Offworld Space Centers mod by yayafino (MIT license).
    /// </summary>
    internal static class OffworldSpaceCenter
    {
        internal static bool Active { get; private set; }
        internal static KKLaunchSite Site { get; private set; }
        internal static StaticInstance FocusStatic { get; private set; }
        internal static string TargetName => Site?.LaunchSiteName ?? FocusStatic?.model?.title ?? "Static";
        internal static CelestialBody Body { get; private set; }
        internal static Transform Anchor { get; private set; }
        internal static bool HasPendingTargetOverride => !string.IsNullOrEmpty(pendingTargetOverride);
        internal static bool HasSceneTargetOverride { get; private set; }
        internal static KKLaunchSite SceneTargetSite { get; private set; }
        internal static StaticInstance SceneTargetStatic { get; private set; }
        // The saved last target is normally a launch-site name; this prefix tags a static UUID instead.
        internal const string StaticTargetPrefix = "KKStatic:";

        private static string pendingTargetOverride;
        private static readonly FieldInfo cbField = AccessTools.Field(typeof(PSystemSetup), "cb");
        private static readonly FieldInfo pqsField = AccessTools.Field(typeof(PSystemSetup), "pqs");
        private static readonly FieldInfo scTransformField = AccessTools.Field(typeof(PSystemSetup), "scTransform");

        private static object savedCb, savedPqs, savedScTransform;
        private static PQSMod_CelestialBodyTransform targetCb;
        private static bool swapped;

        // the camera's pivot height above the ground, as KK uses at home
        private const float cameraHeight = 45f;

        private static bool ReflectionOk => cbField != null && pqsField != null && scTransformField != null;

        private static KKCustomParameters0 Settings => HighLogic.CurrentGame?.Parameters.CustomParams<KKCustomParameters0>();


        #region scene

        /// <summary>
        /// GameEvents.onGameSceneLoadRequested: every scene starts from the home world
        /// </summary>
        internal static void OnSceneLoadRequested(GameScenes scene)
        {
            BuildingLeftClickPatch.Release();
            if (scene == GameScenes.MAINMENU)
            {
                ConsumeTargetOverride();
            }
            HasSceneTargetOverride = false;
            SceneTargetSite = null;
            SceneTargetStatic = null;
            Restore();
        }

        internal static void SetNextTargetOverride(string targetName)
        {
            pendingTargetOverride = targetName;
        }

        internal static void ConsumeTargetOverride()
        {
            pendingTargetOverride = null;
        }


        /// <summary>
        /// PSystemSetup.SetSpaceCentre (prefix): the Space Center scene is moved to the last launch site if it is on
        /// another body
        /// </summary>
        internal static void OnSetSpaceCentre(PSystemSetup setup)
        {
            if (swapped)
            {
                return;
            }
            try
            {
                KKLaunchSite requestedSite = SpaceCenterFocus.RequestedSite;
                KKCustomParameters0 settings = Settings;
                bool isExplicitOverride = HasPendingTargetOverride || requestedSite != null;
                if (!isExplicitOverride &&
                    (settings == null || !settings.focusLastLaunchSite || !settings.focusOffworldLaunchSites))
                {
                    return;
                }
                string name = HasPendingTargetOverride ? pendingTargetOverride :
                    requestedSite != null ? requestedSite.LaunchSiteName : LastLaunchSiteName();
                KKLaunchSite site = IsStaticTarget(name) ? null : LaunchSiteManager.GetLaunchSiteByName(name);
                StaticInstance instance = site?.staticInstance ?? GetTargetStatic(name);
                if (isExplicitOverride && (site != null || instance != null))
                {
                    SceneTargetSite = site;
                    SceneTargetStatic = IsStaticTarget(name) ? instance : null;
                    HasSceneTargetOverride = true;
                    Log.Normal("Applying one-time Space Center target " + name);
                }

                CelestialBody body = instance?.CelestialBody ?? site?.body;
                if (body != null && !body.isHomeWorld && body.pqsController != null)
                {
                    if (instance == null)
                    {
                        Log.UserWarning("Could not resolve the static anchor for Space Center target " + name);
                        ClearSceneTargetOverride();
                        return;
                    }
                    if (!ReflectionOk)
                    {
                        Log.UserWarning("Could not move the Space Center to " + name + ": required KSP fields were not found");
                        ClearSceneTargetOverride();
                        return;
                    }
                    Prepare(setup, instance, site);
                    if (isExplicitOverride && !Active)
                    {
                        ClearSceneTargetOverride();
                    }
                }
                else if (isExplicitOverride && instance == null && site == null)
                {
                    Log.UserWarning("Could not resolve one-time Space Center target " + name);
                }
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not move the Space Center to the last launch site: " + e);
                Restore();
            }
        }

        private static void ClearSceneTargetOverride()
        {
            HasSceneTargetOverride = false;
            SceneTargetSite = null;
            SceneTargetStatic = null;
        }


        internal static bool IsStaticTarget(string name)
        {
            return name != null && name.StartsWith(StaticTargetPrefix, StringComparison.Ordinal);
        }

        internal static StaticInstance GetTargetStatic(string name)
        {
            return IsStaticTarget(name) &&
                StaticDatabase.instancedByUUID.TryGetValue(name.Substring(StaticTargetPrefix.Length), out StaticInstance instance)
                ? instance : null;
        }


        /// <summary>
        /// KK loads its settings from the save in the Space Center scene, after it was set up: right after the game was
        /// loaded (from the main menu) they are read from the save instead
        /// </summary>
        private static string LastLaunchSiteName()
        {
            if (KerbalKonstructs.gameTime == -1d && HighLogic.CurrentGame != null)
            {
                foreach (ProtoScenarioModule module in HighLogic.CurrentGame.scenarios)
                {
                    if (module == null || module.moduleName != "KerbalKonstructsSettings")
                    {
                        continue;
                    }
                    ConfigNode settings = module.GetData()?.GetNode("KKSettings");
                    string name = settings?.GetValue("lastLaunchSiteUsed");
                    if (!string.IsNullOrEmpty(name))
                    {
                        return name;
                    }
                }
            }
            return KerbalKonstructs.instance.lastLaunchSiteUsed;
        }


        private static void Prepare(PSystemSetup setup, StaticInstance instance, KKLaunchSite site)
        {
            CelestialBody body = instance.CelestialBody;
            PQS pqs = body.pqsController;
            PQSMod_CelestialBodyTransform cbMod = null;
            foreach (PQSMod_CelestialBodyTransform mod in pqs.GetComponentsInChildren<PQSMod_CelestialBodyTransform>(true))
            {
                if (cbMod == null || mod.sphere == pqs)
                {
                    cbMod = mod;
                }
            }
            if (cbMod == null)
            {
                Log.UserWarning("No PQSMod_CelestialBodyTransform on " + body.name + ": the Space Center stays at the KSC");
                return;
            }

            Anchor = CreateAnchor(instance, pqs, site?.LaunchSiteName ?? instance.UUID);
            savedCb = cbField.GetValue(setup);
            savedPqs = pqsField.GetValue(setup);
            savedScTransform = scTransformField.GetValue(setup);
            cbField.SetValue(setup, cbMod);
            pqsField.SetValue(setup, pqs);
            scTransformField.SetValue(setup, Anchor);

            // the camera looks for an active PQS: KSP may have switched the body's off
            if (!pqs.gameObject.activeSelf)
            {
                Log.Normal("PQS " + pqs.name + " was switched off: switching it on");
                pqs.gameObject.SetActive(true);
            }

            targetCb = cbMod;
            swapped = true;
            Site = site;
            FocusStatic = instance;
            Body = body;
            Active = true;
            Log.Normal("Space Center scene moved to " + TargetName + " on " + body.name + " (PQS " + pqs.name + ", active " + pqs.gameObject.activeInHierarchy +
                ", started " + pqs.isStarted + ", body transform mod on " + (cbMod.sphere != null ? cbMod.sphere.name : "no sphere yet") + ")");
        }


        /// <summary>
        /// PSystemSetup.SetSpaceCentre (postfix): KSP force-activates the body's PQS, but a PQS that starts for the first
        /// time resets that flag while it sets up (PQSMod_CelestialBodyTransform.OnSetup), so the terrain never comes on.
        /// The flag is set again and the sphere activated, targeted at the camera.
        /// </summary>
        internal static void AfterSetSpaceCentre()
        {
            if (!Active || targetCb == null || Body == null)
            {
                return;
            }
            PQS pqs = Body.pqsController;
            try
            {
                pqs.isDisabled = false;
                if (!pqs.gameObject.activeInHierarchy)
                {
                    pqs.gameObject.SetActive(true);
                }
                if (FlightCamera.fetch != null)
                {
                    pqs.SetTarget(FlightCamera.fetch.transform);
                }
                if (!pqs.isActive)
                {
                    pqs.ActivateSphere();
                }
                // after the sphere started: its setup resets the flag
                targetCb.forceActivate = true;
                // the reference frame: KSP reverses only the body's own orbit, which is enough for a planet of the sun.
                // For a moon its planet's orbit must be reversed too (as in flight), otherwise the sun stays where it
                // is and the sky doesn't move during time warp.
                SetReverseOrbits(true);
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not switch on the terrain of " + Body.name + ": " + e);
            }
            Log.Normal("After SetSpaceCentre: PQS " + pqs.name + " active " + pqs.gameObject.activeInHierarchy + ", sphere active " + pqs.isActive +
                ", started " + pqs.isStarted + ", force " + targetCb.forceActivate + ", anchor under " + (Anchor.parent != null ? Anchor.parent.name : "nothing"));
        }


        /// <summary>
        /// The orbits from the body up to the sun's planet are reversed: the body stays still and its planet and the sun
        /// move around it (KSP does the same for the active vessel's body in flight, OrbitPhysicsManager.SetReverseOrbit)
        /// </summary>
        private static void SetReverseOrbits(bool reverse)
        {
            for (CelestialBody body = Body; body != null && body.orbitDriver != null && body.referenceBody != null && body.referenceBody != body; body = body.referenceBody)
            {
                body.orbitDriver.reverse = reverse;
            }
        }


        /// <summary>
        /// Puts PSystemSetup back on the home world
        /// </summary>
        private static void Restore()
        {
            if (swapped)
            {
                try
                {
                    PSystemSetup setup = PSystemSetup.Instance;
                    if (setup != null)
                    {
                        cbField.SetValue(setup, savedCb);
                        pqsField.SetValue(setup, savedPqs);
                        scTransformField.SetValue(setup, savedScTransform);
                    }
                    if (targetCb != null)
                    {
                        targetCb.forceActivate = false;
                    }
                    if (Body != null)
                    {
                        Body.inverseRotation = false;
                        SetReverseOrbits(false);
                        // the sphere was switched on for the scene (AfterSetSpaceCentre): left on, it stayed active in
                        // the next scenes, and a flight on the home world was pitch black at night
                        PQS pqs = Body.pqsController;
                        if (pqs != null && pqs.isActive)
                        {
                            pqs.DeactivateSphere();
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.UserWarning("Could not move the Space Center back to the home world: " + e.Message);
                }
            }
            swapped = false;
            savedCb = savedPqs = savedScTransform = null;
            targetCb = null;
            Active = false;
            Site = null;
            FocusStatic = null;
            Body = null;
            Anchor = null;
        }


        /// <summary>
        /// A plain transform under the body's PQS, on the ground at the site, +Y up and turned like the site's static.
        /// Not a PQSCity: PQSCity switches its children off whenever the sphere resets, which would switch off the
        /// camera nested under it.
        /// </summary>
        private static Transform CreateAnchor(StaticInstance instance, PQS pqs, string targetName)
        {
            string name = "KK_SpaceCenter_" + targetName.Replace(' ', '_');
            Transform existing = pqs.transform.Find(name);
            GameObject anchor;
            if (existing != null)
            {
                anchor = existing.gameObject;
                // the previous scene's camera added one; the new camera adds its own
                foreach (SurfaceObject surfaceObject in anchor.GetComponents<SurfaceObject>())
                {
                    UnityEngine.Object.DestroyImmediate(surfaceObject);
                }
            }
            else
            {
                anchor = new GameObject(name);
                anchor.transform.SetParent(pqs.transform, false);
            }
            Vector3d radial = instance.CelestialBody.GetRelSurfaceNVector(instance.RefLatitude, instance.RefLongitude).normalized;
            double height = pqs.radius;
            try
            {
                double surface = pqs.GetSurfaceHeight(radial);
                if (!double.IsNaN(surface) && !double.IsInfinity(surface) && surface > 0d)
                {
                    height = surface;
                }
            }
            catch (Exception e)
            {
                Log.Normal("No terrain height at " + targetName + ", using the sea level: " + e.Message);
            }
            terrainAltitude = (float)(height - pqs.radius);
            anchor.transform.localPosition = (Vector3)(radial * height);
            anchor.transform.localRotation = Quaternion.FromToRotation(Vector3.up, anchor.transform.localPosition.normalized) * Quaternion.AngleAxis(instance.RotationAngle, Vector3.up);
            anchor.transform.localScale = Vector3.one;
            return anchor.transform;
        }

        private static float terrainAltitude;

        #endregion


        #region camera

        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, PQS> cameraPqs = AccessTools.FieldRefAccess<SpaceCenterCamera2, PQS>("pqs");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, Transform> cameraPivot = AccessTools.FieldRefAccess<SpaceCenterCamera2, Transform>("initialPosition");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, Transform> cameraSelf = AccessTools.FieldRefAccess<SpaceCenterCamera2, Transform>("t");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, Transform> cameraTransform = AccessTools.FieldRefAccess<SpaceCenterCamera2, Transform>("cameraTransform");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, SurfaceObject> cameraSurfacePivot = AccessTools.FieldRefAccess<SpaceCenterCamera2, SurfaceObject>("srfPivot");
        private static readonly MethodInfo onSceneSwitchMethod = AccessTools.Method(typeof(SpaceCenterCamera2), "OnSceneSwitch");


        /// <summary>
        /// SpaceCenterCamera2.Start (prefix, runs first): at a site on another body the camera is started here, at the
        /// site, and KSP's Start (and other mods' replacements of it) are skipped. KSP's Start finds the PQS and its
        /// pivot by name; Kopernicus replaces it with one that always uses the home world's PQS and the KSC's height,
        /// which left the camera without a pivot in space. This does what both do, for the site's body and anchor.
        /// </summary>
        /// <returns>false when the camera was started here</returns>
        internal static bool StartCamera(SpaceCenterCamera2 camera)
        {
            if (!Active || Anchor == null || Body == null)
            {
                return true;
            }
            try
            {
                PQS pqs = Body.pqsController;
                camera.pqsName = pqs.gameObject.name;
                camera.initialPositionTransformName = Anchor.name;
                camera.rotationInitial = Site?.InitialCameraRotation ?? 0f;
                // the camera adds the terrain height at the pivot to the altitude: 45 m above the ground
                camera.altitudeInitial = cameraHeight - terrainAltitude;
                cameraPqs(camera) = pqs;
                cameraSelf(camera) = camera.transform;
                GameEvents.onGameSceneLoadRequested.Add(AccessTools.MethodDelegate<EventData<GameScenes>.OnEvent>(onSceneSwitchMethod, camera));

                cameraPivot(camera) = Anchor;
                camera.transform.NestToParent(Anchor);
                Transform cameraHolder = new GameObject("CameraTransform").transform;
                cameraHolder.NestToParent(camera.transform);
                cameraTransform(camera) = cameraHolder;
                FlightCamera.fetch.transform.NestToParent(cameraHolder);
                FlightCamera.fetch.updateActive = false;
                FlightCamera.fetch.gameObject.SetActive(true);
                camera.ResetCamera();
                // the site's saved view, or one chosen to show the site and its group's buildings
                SiteCameraView.Apply(camera, FocusStatic, Site, Anchor, pqs);
                // keeps the pivot on the ground while the floating origin moves (KSP's camera does the same)
                cameraSurfacePivot(camera) = SurfaceObject.Create(Anchor.gameObject, FlightGlobals.currentMainBody, 3, KFSMUpdateMode.FIXEDUPDATE);
                Log.Normal("Space Center camera started at " + TargetName + " on " + Body.name);
                return false;
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not start the Space Center camera at " + TargetName + ": " + e);
                return true;
            }
        }

        #endregion
    }


    /// <summary>
    /// Space Center scene at a site on another body: the site's name on screen, dawn for "warp to next morning", and the
    /// floating origin at the site
    /// </summary>
    [KSPAddon(KSPAddon.Startup.SpaceCentre, false)]
    internal class OffworldSpaceCenterScene : MonoBehaviour
    {
        // the site is kept closer than this to the world origin
        private const float maxOriginDistance = 1000f;

        private double savedDawn;
        private bool dawnChanged;


        private void Start()
        {
            if (!OffworldSpaceCenter.Active)
            {
                return;
            }
            ScreenMessages.PostScreenMessage(OffworldSpaceCenter.TargetName + " Space Center", 4f, ScreenMessageStyle.UPPER_CENTER);
            // "warp to next morning": dawn at the site (KSP's local time there, see WarpToMorningPatch)
            savedDawn = KSP.UI.UIWarpToNextMorning.timeOfDawn;
            KSP.UI.UIWarpToNextMorning.timeOfDawn = WarpToMorningPatch.dawn;
            dawnChanged = true;
        }


        /// <summary>
        /// KSP puts the world origin at the Space Center when it sets the scene up. At a site on a moon the reversed orbits
        /// (OffworldSpaceCenter.AfterSetSpaceCentre) then move the bodies: the site ended up thousands of km from the
        /// origin, where Unity's float positions are coarse and the shadows flickered in stripes. The origin is moved back
        /// to the site (as KSP does at the KSC) whenever the site is too far from it.
        /// </summary>
        private void LateUpdate()
        {
            Transform anchor = OffworldSpaceCenter.Anchor;
            if (OffworldSpaceCenter.Active && anchor != null && anchor.position.sqrMagnitude > maxOriginDistance * maxOriginDistance)
            {
                FloatingOrigin.SetOffset(anchor.position);
            }
        }


        private void OnDestroy()
        {
            if (dawnChanged)
            {
                KSP.UI.UIWarpToNextMorning.timeOfDawn = savedDawn;
            }
        }
    }
}
