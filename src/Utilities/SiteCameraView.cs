using System;
using HarmonyLib;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// The view of the Space Center scene at a launch site. A site can have a saved view (CameraPosition and
    /// CameraDirection, relative to the site's static: saved in the launch site editor from the flight camera); sites
    /// without one get a view that faces the launch site from the KSC camera's angle and about its distance to the KSC
    /// launch pad, turned to show as many of the group's buildings as possible.
    /// The view is turned into KSP's Space Center camera: it orbits a point (its heading, elevation and zoom), which
    /// sits at a height above a pivot and can be panned away from it (pos).
    /// </summary>
    internal static class SiteCameraView
    {
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, Vector3> panRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, Vector3>("pos");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, float> altitudeMinRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, float>("altitudeMin");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, float> altitudeMaxRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, float>("altitudeMax");

        // the KSC camera, as KSP set it up (CameraController.SaveStockSpaceCenterCam): its elevation and its distance
        // to the KSC launch pad
        internal static float referenceElevation = 30f;
        internal static float referenceDistance = 850f;
        // measured in a KSC Space Center scene (now or in an earlier session, kept in the cache)
        private static bool referenceKnown = false;
        private static bool referenceLoaded = false;
        private static string CacheFolder => System.IO.Path.Combine(KSPUtil.ApplicationRootPath, "GameData/KerbalKonstructs/Cache/SitePreviews");
        private static string ReferenceFile => System.IO.Path.Combine(CacheFolder, "KSCCamera.reference");
        private const float minDistance = 100f;
        // the automatic view's distance, of the KSC camera's distance to its launch pad: closer than that, a bit
        // further only to show more buildings
        private static readonly float[] distanceSteps = { 0.55f, 0.65f, 0.75f };
        private const float headingStep = 5f;
        // the automatic view: looking down 20 to 50 degrees, the site at the lower center of the screen
        private const float minElevation = 20f;
        private const float maxElevation = 50f;
        private const float elevationStep = 5f;
        private const float lowerScreen = 0.6f;
        private const string pivotName = "KK_SpaceCenterCameraPivot";
        // the site the Space Center camera was last placed at
        internal static KKLaunchSite placedSite;


        // the world cameras switched off while the camera is moved to the site
        private static readonly System.Collections.Generic.List<Camera> hiddenCameras = new System.Collections.Generic.List<Camera>();
        private static readonly string[] worldCameras = { "GalaxyCamera", "Camera ScaledSpace", "Camera 01", "Camera 00" };
        private const float maxHidden = 10f;


        /// <summary>
        /// Switches the world cameras off until ShowWorld (at the latest after 10 s)
        /// </summary>
        internal static void HideWorld(MonoBehaviour owner)
        {
            ShowWorld();
            foreach (Camera camera in Camera.allCameras)
            {
                if (Array.IndexOf(worldCameras, camera.name) >= 0 && camera.enabled)
                {
                    camera.enabled = false;
                    hiddenCameras.Add(camera);
                }
            }
            if (hiddenCameras.Count > 0)
            {
                owner.StartCoroutine(ShowLater());
                // the timer ends with the scene: they are on again for the next one
                GameEvents.onGameSceneLoadRequested.Remove(OnSceneLoadRequested);
                GameEvents.onGameSceneLoadRequested.Add(OnSceneLoadRequested);
            }
        }


        private static void OnSceneLoadRequested(GameScenes scene)
        {
            GameEvents.onGameSceneLoadRequested.Remove(OnSceneLoadRequested);
            ShowWorld();
        }


        private static System.Collections.IEnumerator ShowLater()
        {
            yield return new WaitForSecondsRealtime(maxHidden);
            ShowWorld();
        }


        /// <summary>
        /// The world cameras on again (when the camera is at the site)
        /// </summary>
        internal static void ShowWorld()
        {
            foreach (Camera camera in hiddenCameras)
            {
                if (camera != null)
                {
                    camera.enabled = true;
                }
            }
            hiddenCameras.Clear();
        }


        internal static bool HasSavedView(KKLaunchSite site)
        {
            return site != null && site.CameraDirection.sqrMagnitude > 0.001f;
        }


        /// <summary>
        /// The camera's position and direction relative to the site's static (without its scale)
        /// </summary>
        internal static void Capture(Transform site, Transform camera, out Vector3 position, out Vector3 direction)
        {
            Capture(site, camera.position, camera.forward, out position, out direction);
        }


        internal static void Capture(Transform site, Vector3 worldPosition, Vector3 worldDirection, out Vector3 position, out Vector3 direction)
        {
            Quaternion inverse = Quaternion.Inverse(site.rotation);
            position = inverse * (worldPosition - site.position);
            direction = (inverse * worldDirection).normalized;
        }


        /// <summary>
        /// The KSC camera's reference from an earlier session, if it was not measured in this one
        /// </summary>
        private static void LoadReference()
        {
            if (referenceLoaded)
            {
                return;
            }
            referenceLoaded = true;
            try
            {
                if (!System.IO.File.Exists(ReferenceFile))
                {
                    return;
                }
                string[] values = System.IO.File.ReadAllText(ReferenceFile).Split(';');
                referenceDistance = float.Parse(values[0], System.Globalization.CultureInfo.InvariantCulture);
                referenceElevation = float.Parse(values[1], System.Globalization.CultureInfo.InvariantCulture);
                referenceKnown = true;
            }
            catch (Exception e)
            {
                Log.Normal("Could not read the KSC camera reference: " + e.Message);
            }
        }


        private static string ViewFile(KKLaunchSite site)
        {
            string name = site.body.name + "_" + site.LaunchSiteName;
            foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }
            return System.IO.Path.Combine(CacheFolder, name + ".view");
        }


        private static readonly System.Globalization.CultureInfo invariant = System.Globalization.CultureInfo.InvariantCulture;


        private static bool LoadView(KKLaunchSite site, out Vector3 position, out Vector3 direction)
        {
            position = direction = Vector3.zero;
            try
            {
                string file = ViewFile(site);
                if (!System.IO.File.Exists(file))
                {
                    return false;
                }
                string[] v = System.IO.File.ReadAllText(file).Split(';');
                position = new Vector3(float.Parse(v[0], invariant), float.Parse(v[1], invariant), float.Parse(v[2], invariant));
                direction = new Vector3(float.Parse(v[3], invariant), float.Parse(v[4], invariant), float.Parse(v[5], invariant));
                return direction.sqrMagnitude > 0.001f;
            }
            catch (Exception e)
            {
                Log.Normal("Could not read the camera view of " + site.LaunchSiteName + ": " + e.Message);
                return false;
            }
        }


        /// <summary>
        /// Keeps the view a site's preview was rendered from (in local space): the Space Center camera uses it
        /// </summary>
        internal static void SaveViewOfPreview(KKLaunchSite site, Vector3 worldPosition, Vector3 worldDirection)
        {
            Capture(site.staticInstance.transform, worldPosition, worldDirection, out Vector3 position, out Vector3 direction);
            SaveView(site, position, direction);
        }


        private static void SaveView(KKLaunchSite site, Vector3 position, Vector3 direction)
        {
            try
            {
                System.IO.Directory.CreateDirectory(CacheFolder);
                System.IO.File.WriteAllText(ViewFile(site), string.Join(";", new string[] {
                    position.x.ToString("R", invariant), position.y.ToString("R", invariant), position.z.ToString("R", invariant),
                    direction.x.ToString("R", invariant), direction.y.ToString("R", invariant), direction.z.ToString("R", invariant) }));
            }
            catch (Exception e)
            {
                Log.Normal("Could not save the camera view of " + site.LaunchSiteName + ": " + e.Message);
            }
        }


        /// <summary>
        /// Puts the Space Center camera to the site's view on the home world: a pivot under the body's terrain at the
        /// site (the static's own transform may be scaled, which would scale the camera's offsets)
        /// </summary>
        internal static bool PlaceAtSite(SpaceCenterCamera2 camera, KKLaunchSite site)
        {
            if (site.staticInstance == null || site.staticInstance.gameObject == null || site.body == null || site.body.pqsController == null)
            {
                return false;
            }
            Transform siteTransform = site.staticInstance.transform;
            PQS pqs = site.body.pqsController;
            Transform pivot = pqs.transform.Find(pivotName);
            if (pivot == null)
            {
                pivot = new GameObject(pivotName).transform;
                pivot.SetParent(pqs.transform, false);
            }
            pivot.position = siteTransform.position;
            pivot.rotation = siteTransform.rotation;
            pivot.localScale = Vector3.one;

            camera.transform.parent = pivot;
            camera.transform.position = pivot.position;
            camera.initialPositionTransformName = pivotName;
            camera.pqsName = site.body.name;
            Apply(camera, site, pivot, pqs);
            return true;
        }


        /// <summary>
        /// Sets the camera (already under its pivot) to the site's view and resets it there
        /// </summary>
        internal static void Apply(SpaceCenterCamera2 camera, KKLaunchSite site, Transform pivot, PQS pqs)
        {
            Transform siteTransform = site.staticInstance.transform;
            Vector3 position, direction;
            string kind;
            if (HasSavedView(site))
            {
                position = siteTransform.position + siteTransform.rotation * site.CameraPosition;
                direction = siteTransform.rotation * site.CameraDirection.normalized;
                kind = "saved view";
            }
            else
            {
                AutomaticView(site, out position, out direction);
                kind = "automatic view";
            }

            // in the pivot's frame
            Quaternion inverse = Quaternion.Inverse(pivot.rotation);
            Vector3 c = inverse * (position - pivot.position);
            Vector3 f = (inverse * direction).normalized;

            // the camera orbits the point where it looks at the ground (the pivot's level), at most 20 km away
            float zoom = f.y < -0.05f && c.y > 0f ? Mathf.Clamp(c.y / -f.y, 20f, 20000f) : referenceDistance;
            Vector3 target = c + f * zoom;
            Vector3 pan = new Vector3(target.x, 0f, target.z);
            float heading = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float elevation = Mathf.Asin(Mathf.Clamp(-f.y, -1f, 1f)) * Mathf.Rad2Deg;

            // KSP puts the orbited point at the altitude plus the terrain height (above sea level) under it
            Vector3 ground = pivot.TransformPoint(pan);
            double terrain = pqs.GetSurfaceHeight(pqs.transform.InverseTransformPoint(ground)) - pqs.radius;
            float altitude = target.y - (float)terrain;

            camera.rotationInitial = heading;
            camera.elevationInitial = elevation;
            camera.zoomInitial = zoom;
            camera.altitudeInitial = altitude;
            // the player's controls must not jump back into KSP's limits
            camera.elevationMin = Mathf.Min(camera.elevationMin, elevation);
            camera.elevationMax = Mathf.Max(camera.elevationMax, elevation);
            camera.zoomMin = Mathf.Min(camera.zoomMin, zoom);
            camera.zoomMax = Mathf.Max(camera.zoomMax, zoom);
            altitudeMinRef(camera) = Mathf.Min(altitudeMinRef(camera), altitude);
            altitudeMaxRef(camera) = Mathf.Max(altitudeMaxRef(camera), altitude);
            camera.movementRadius = Mathf.Max(camera.movementRadius, pan.magnitude + 100f);
            camera.ResetCamera();
            panRef(camera) = pan;
            placedSite = site;

            Log.Normal("Space Center camera at " + site.LaunchSiteName + " (" + kind + "): heading " + heading.ToString("F1") + ", elevation " +
                elevation.ToString("F1") + ", distance " + zoom.ToString("F0") + ", pan " + pan.magnitude.ToString("F0") + " m");
        }


        /// <summary>
        /// A view with the launch site (its launch pad transform) at the lower center of the screen and as many of the
        /// group's statics as possible behind it, in the background. The camera is at 55 % of the KSC camera's distance
        /// to the KSC launch pad (up to 75 % if that shows more statics) and looks down at least 20 degrees; the
        /// KSC camera's angle and then the site's heading decide between equal views.
        /// </summary>
        internal static void AutomaticView(KKLaunchSite site, out Vector3 position, out Vector3 direction)
        {
            Transform siteTransform = site.staticInstance.transform;
            // the view of the site's rendered preview: the Space Center shows the same
            if (LoadView(site, out Vector3 cachedPosition, out Vector3 cachedDirection))
            {
                position = siteTransform.position + siteTransform.rotation * cachedPosition;
                direction = siteTransform.rotation * cachedDirection;
                return;
            }
            LoadReference();
            Vector3 target = siteTransform.position;
            if (!string.IsNullOrEmpty(site.LaunchPadTransform))
            {
                Transform pad = siteTransform.FindRecursive(site.LaunchPadTransform);
                if (pad != null)
                {
                    target = pad.position;
                }
            }
            Vector3 up = (target - site.body.transform.position).normalized;
            Vector3 north = Vector3.ProjectOnPlane(site.body.transform.up, up).normalized;
            if (north.sqrMagnitude < 0.5f)
            {
                north = Vector3.ProjectOnPlane(siteTransform.forward, up).normalized;
            }

            GroupCenter group = site.staticInstance.groupCenter;
            System.Collections.Generic.List<Vector3> buildings = new System.Collections.Generic.List<Vector3>();
            if (group != null)
            {
                foreach (StaticInstance instance in group.childInstances)
                {
                    if (instance == site.staticInstance)
                    {
                        continue;
                    }
                    buildings.Add(instance.gameObject != null ? instance.transform.position : group.gameObject.transform.TransformPoint(instance.RelativePosition));
                }
            }

            // the site's own heading (relative to its static), for a tie
            Vector3 siteForward = Vector3.ProjectOnPlane(Quaternion.AngleAxis(site.InitialCameraRotation, siteTransform.up) * siteTransform.forward, up).normalized;

            Camera view = FlightCamera.fetch != null && FlightCamera.fetch.mainCamera != null ? FlightCamera.fetch.mainCamera : Camera.main;
            float tanV = Mathf.Tan((view != null ? view.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * (Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f);
            // the site this far below the center of the screen (of half the screen's height)
            float siteBelow = Mathf.Atan(lowerScreen * tanV);
            float distance0 = Mathf.Max(minDistance, referenceDistance);
            float referenceAngle = Mathf.Clamp(referenceElevation, minElevation, maxElevation);

            int bestCount = -1;
            float bestTie = float.MaxValue;
            Vector3 bestForward = siteForward;
            Vector3 bestPosition = target - siteForward * distance0 * distanceSteps[0];
            float bestDistance = distance0 * distanceSteps[0];
            float bestElevation = referenceAngle;
            float bestStep = distanceSteps[0];
            foreach (float step in distanceSteps)
            {
                float distance = distance0 * step;
                for (float elevationDeg = minElevation; elevationDeg <= maxElevation; elevationDeg += elevationStep)
                {
                    float elevation = elevationDeg * Mathf.Deg2Rad;
                    for (float angle = 0f; angle < 360f; angle += headingStep)
                    {
                        Vector3 horizontal = Quaternion.AngleAxis(angle, up) * north;
                        Vector3 forward = horizontal * Mathf.Cos(elevation) - up * Mathf.Sin(elevation);
                        // the site seen below the center of the screen
                        Vector3 toSite = horizontal * Mathf.Cos(elevation + siteBelow) - up * Mathf.Sin(elevation + siteBelow);
                        Vector3 camera = target - toSite * distance;
                        Quaternion inverse = Quaternion.Inverse(Quaternion.LookRotation(forward, up));
                        float siteDepth = (inverse * (target - camera)).z;
                        int count = 0;
                        foreach (Vector3 building in buildings)
                        {
                            Vector3 v = inverse * (building - camera);
                            // behind the site, on the screen
                            if (v.z > siteDepth + 10f && Mathf.Abs(v.x) < v.z * tanH * 0.95f && Mathf.Abs(v.y) < v.z * tanV * 0.95f)
                            {
                                count++;
                            }
                        }
                        // the KSC camera's angle, then the site's heading, then the closer camera
                        float tie = Mathf.Abs(elevationDeg - referenceAngle) * 10f + Vector3.Angle(horizontal, siteForward) + step;
                        // further away only if that shows more statics
                        if (count > bestCount || (count == bestCount && step == bestStep && tie < bestTie))
                        {
                            bestCount = count;
                            bestTie = tie;
                            bestForward = forward;
                            bestPosition = camera;
                            bestDistance = distance;
                            bestElevation = elevationDeg;
                            bestStep = step;
                        }
                    }
                }
                if (bestCount >= buildings.Count)
                {
                    break;
                }
            }
            direction = bestForward;
            position = bestPosition;
            Log.Normal("Automatic camera view of " + site.LaunchSiteName + ": " + bestCount + " of " + buildings.Count + " statics behind the site, elevation " +
                bestElevation + ", " + bestDistance.ToString("F0") + " m from the site");
        }


        /// <summary>
        /// The KSC camera's elevation and its distance to the KSC launch pad, from KSP's own camera set up
        /// </summary>
        internal static void SetReference(SpaceCenterCamera2 camera, PQS pqs, Vector3 launchPad)
        {
            try
            {
                Transform pivot = pqs.transform.Find(camera.initialPositionTransformName);
                if (pivot == null)
                {
                    return;
                }
                double terrain = pqs.GetSurfaceHeight(pqs.transform.InverseTransformPoint(pivot.position)) - pqs.radius;
                Vector3 local = new Vector3(0f, camera.altitudeInitial + (float)terrain, 0f) +
                    Quaternion.AngleAxis(camera.rotationInitial, Vector3.up) * (Quaternion.AngleAxis(camera.elevationInitial, Vector3.right) * new Vector3(0f, 0f, -camera.zoomInitial));
                Vector3 position = pivot.position + pivot.rotation * local;
                referenceDistance = Mathf.Max(minDistance, Vector3.Distance(position, launchPad));
                referenceElevation = camera.elevationInitial;
                referenceKnown = true;
                referenceLoaded = true;
                System.IO.Directory.CreateDirectory(CacheFolder);
                System.IO.File.WriteAllText(ReferenceFile, referenceDistance.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";" +
                    referenceElevation.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Log.Normal("KSC camera reference: elevation " + referenceElevation + ", distance to the launch pad " + referenceDistance.ToString("F0") + " m");
            }
            catch (Exception e)
            {
                Log.Normal("No KSC camera reference: " + e.Message);
            }
        }
    }
}
