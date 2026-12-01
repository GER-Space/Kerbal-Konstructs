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

        // the automatic view (see AutomaticView)
        private const float headingStep = 5f;
        private const float preferredElevation = 25f;
        private static readonly float[] elevations = { 20f, 25f, 30f, 35f };
        // the launch site on the lower third line of the picture
        private const float lowerThird = 1f / 3f;
        // statics of the group this close to the site are framed
        private const float groupRange = 1500f;
        private const float maxDistance = 1200f;
        private const float minDistance = 120f;
        // the frame the statics should fit in (of the half width and height)
        private const float frameMargin = 0.85f;
        // a saved view that does not look down: its distance to the orbited point
        private const float horizonDistance = 500f;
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
            Quaternion inverse = Quaternion.Inverse(site.rotation);
            position = inverse * (camera.position - site.position);
            direction = (inverse * camera.forward).normalized;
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
            float zoom = f.y < -0.05f && c.y > 0f ? Mathf.Clamp(c.y / -f.y, 20f, 20000f) : horizonDistance;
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
        /// A pleasant view of the launch site and its base, like an aerial photo: the launch site (its launch pad
        /// transform) is the subject, at the center on the lower third line of the picture, and the group's statics around
        /// it fill the frame. The camera looks down about 25 degrees (20 to 35), only as far away as the base needs to fit
        /// (never so far that the site gets small), and is turned to see as much of the base as possible, spread across the
        /// picture, without a building in front of the site.
        /// </summary>
        internal static void AutomaticView(KKLaunchSite site, out Vector3 position, out Vector3 direction)
        {
            Transform siteTransform = site.staticInstance.transform;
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

            // the site's size, and the base: the group's statics near it, weighted by their size
            float siteRadius = Mathf.Clamp(Size(site.staticInstance), 10f, 150f);
            System.Collections.Generic.List<Vector3> points = new System.Collections.Generic.List<Vector3>();
            System.Collections.Generic.List<float> radii = new System.Collections.Generic.List<float>();
            float totalWeight = 0f;
            GroupCenter group = site.staticInstance.groupCenter;
            if (group != null)
            {
                foreach (StaticInstance instance in group.childInstances)
                {
                    if (instance == site.staticInstance)
                    {
                        continue;
                    }
                    Vector3 point = instance.gameObject != null ? instance.transform.position : group.gameObject.transform.TransformPoint(instance.RelativePosition);
                    if (Vector3.Distance(point, target) > groupRange)
                    {
                        continue;
                    }
                    float radius = Mathf.Clamp(Size(instance), 2f, 80f);
                    points.Add(point);
                    radii.Add(radius);
                    totalWeight += radius;
                }
            }

            // the site's own heading (relative to its static) decides a tie
            Vector3 siteForward = Vector3.ProjectOnPlane(Quaternion.AngleAxis(site.InitialCameraRotation, siteTransform.up) * siteTransform.forward, up).normalized;

            Camera view = FlightCamera.fetch != null && FlightCamera.fetch.mainCamera != null ? FlightCamera.fetch.mainCamera : Camera.main;
            float tanV = Mathf.Tan((view != null ? view.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * (Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f);
            float siteBelow = Mathf.Atan(lowerThird * tanV);
            float nearest = Mathf.Max(minDistance, siteRadius * 3f);
            float farthest = Mathf.Max(nearest, Mathf.Min(maxDistance, siteRadius * 15f));

            float bestScore = float.MinValue;
            Vector3 bestPosition = target - siteForward * nearest;
            Vector3 bestDirection = siteForward;
            float bestDistance = nearest, bestElevation = preferredElevation, bestVisible = 0f;
            foreach (float elevationDeg in elevations)
            {
                float elevation = elevationDeg * Mathf.Deg2Rad;
                for (float angle = 0f; angle < 360f; angle += headingStep)
                {
                    Vector3 horizontal = Quaternion.AngleAxis(angle, up) * north;
                    Vector3 forward = horizontal * Mathf.Cos(elevation) - up * Mathf.Sin(elevation);
                    Vector3 toSite = horizontal * Mathf.Cos(elevation + siteBelow) - up * Mathf.Sin(elevation + siteBelow);
                    Quaternion inverse = Quaternion.Inverse(Quaternion.LookRotation(forward, up));

                    // the closest distance at which the base fits the frame
                    float distance = nearest;
                    while (true)
                    {
                        if (Fits(points, target - toSite * distance, inverse, tanH, tanV) || distance >= farthest)
                        {
                            break;
                        }
                        distance = Mathf.Min(farthest, distance * 1.1f);
                    }
                    Vector3 camera = target - toSite * distance;
                    float siteDepth = (inverse * (target - camera)).z;

                    float visible = 0f, occluded = 0f, minX = 0f, maxX = 0f;
                    for (int i = 0; i < points.Count; i++)
                    {
                        Vector3 v = inverse * (points[i] - camera);
                        if (v.z < 1f)
                        {
                            continue;
                        }
                        float x = v.x / (v.z * tanH);
                        float y = v.y / (v.z * tanV);
                        if (Mathf.Abs(x) <= 1f && Mathf.Abs(y) <= 1f)
                        {
                            visible += radii[i];
                            minX = Mathf.Min(minX, x);
                            maxX = Mathf.Max(maxX, x);
                        }
                        // in front of the site and in its way: closer to the camera, overlapping it on the picture
                        if (v.z < siteDepth - siteRadius)
                        {
                            Vector3 s = inverse * (target - camera);
                            float apart = Vector2.Distance(new Vector2(v.x / v.z, v.y / v.z), new Vector2(s.x / s.z, s.y / s.z));
                            float overlap = (radii[i] / v.z + siteRadius / s.z) - apart;
                            if (overlap > 0f)
                            {
                                occluded += radii[i];
                            }
                        }
                    }
                    float share = totalWeight > 0f ? visible / totalWeight : 1f;
                    float spread = (maxX - minX) * 0.5f;
                    float score = 2f * share + 0.6f * spread - 1.5f * (totalWeight > 0f ? occluded / totalWeight : 0f)
                        - 0.4f * (distance / farthest) - 0.02f * Mathf.Abs(elevationDeg - preferredElevation)
                        - 0.002f * Vector3.Angle(horizontal, siteForward) / 180f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPosition = camera;
                        bestDirection = forward;
                        bestDistance = distance;
                        bestElevation = elevationDeg;
                        bestVisible = share;
                    }
                }
            }
            position = bestPosition;
            direction = bestDirection;
            Log.Normal("Automatic camera view of " + site.LaunchSiteName + ": " + points.Count + " statics around, " + (bestVisible * 100f).ToString("F0") +
                " % in view, elevation " + bestElevation + ", " + bestDistance.ToString("F0") + " m from the site");
        }


        /// <summary>
        /// All points inside the frame (with a margin)
        /// </summary>
        private static bool Fits(System.Collections.Generic.List<Vector3> points, Vector3 camera, Quaternion inverse, float tanH, float tanV)
        {
            foreach (Vector3 point in points)
            {
                Vector3 v = inverse * (point - camera);
                if (v.z < 1f || Mathf.Abs(v.x) > v.z * tanH * frameMargin || Mathf.Abs(v.y) > v.z * tanV * frameMargin)
                {
                    return false;
                }
            }
            return true;
        }


        /// <summary>
        /// About half the size of a static (its renderers' bounds; 10 m if it is not spawned)
        /// </summary>
        private static float Size(StaticInstance instance)
        {
            if (instance == null || instance.gameObject == null)
            {
                return 10f;
            }
            Bounds bounds = new Bounds();
            bool any = false;
            foreach (Renderer renderer in instance.gameObject.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer)
                {
                    continue;
                }
                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            return any ? bounds.extents.magnitude : 10f;
        }
    }
}
