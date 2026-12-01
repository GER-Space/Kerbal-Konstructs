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
        // the point the camera looks at, this far below the center of the picture (of half its height)
        private const float focusLower = 0.15f;
        // the base's main cluster: statics within this many times the median distance from its middle (at least 150 m)
        private const float clusterFactor = 2.5f;
        private const float clusterMinimum = 150f;
        // statics of the group this close to the site are framed
        private const float groupRange = 1500f;
        private const float maxDistance = 1500f;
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
        /// A pleasant view of the launch site and its base, like an aerial photo: the camera looks at a point halfway
        /// between the site's center (its model's middle; a runway's spawn point is at one end) and the middle of the
        /// group's statics (weighted by their size), a bit below the center of the picture. It looks down about 25
        /// degrees (20 to 35), only as far away as the site and the base's main cluster need to fit (outliers like vehicles
        /// at the far end of a runway may be cut off), and is turned to see as much of the base as possible, spread across
        /// the picture, with the site in it.
        /// </summary>
        internal static void AutomaticView(KKLaunchSite site, out Vector3 position, out Vector3 direction)
        {
            Transform siteTransform = site.staticInstance.transform;
            Vector3 siteCenter = Center(site.staticInstance, siteTransform.position);
            Vector3 up = (siteCenter - site.body.transform.position).normalized;
            Vector3 north = Vector3.ProjectOnPlane(site.body.transform.up, up).normalized;
            if (north.sqrMagnitude < 0.5f)
            {
                north = Vector3.ProjectOnPlane(siteTransform.forward, up).normalized;
            }
            float siteSize = Mathf.Clamp(Size(site.staticInstance), 10f, 60f);

            // the base: the group's statics near the site, weighted by their size
            System.Collections.Generic.List<Vector3> points = new System.Collections.Generic.List<Vector3>();
            System.Collections.Generic.List<float> weights = new System.Collections.Generic.List<float>();
            float totalWeight = 0f;
            Vector3 weighted = Vector3.zero;
            GroupCenter group = site.staticInstance.groupCenter;
            if (group != null)
            {
                foreach (StaticInstance instance in group.childInstances)
                {
                    if (instance == site.staticInstance)
                    {
                        continue;
                    }
                    Vector3 point = instance.gameObject != null ? Center(instance, instance.transform.position) : group.gameObject.transform.TransformPoint(instance.RelativePosition);
                    if (Vector3.Distance(point, siteCenter) > groupRange)
                    {
                        continue;
                    }
                    float weight = Mathf.Clamp(Size(instance), 2f, 80f);
                    points.Add(point);
                    weights.Add(weight);
                    totalWeight += weight;
                    weighted += point * weight;
                }
            }
            Vector3 baseCenter = totalWeight > 0f ? weighted / totalWeight : siteCenter;
            Vector3 focus = Vector3.Lerp(siteCenter, baseCenter, 0.5f);

            // what has to fit: the site and the base's main cluster (not what lies far out)
            System.Collections.Generic.List<Vector3> important = new System.Collections.Generic.List<Vector3> { siteCenter };
            if (points.Count > 0)
            {
                System.Collections.Generic.List<float> distances = new System.Collections.Generic.List<float>();
                foreach (Vector3 point in points)
                {
                    distances.Add(Vector3.Distance(point, baseCenter));
                }
                distances.Sort();
                float limit = Mathf.Max(clusterMinimum, distances[distances.Count / 2] * clusterFactor);
                foreach (Vector3 point in points)
                {
                    if (Vector3.Distance(point, baseCenter) <= limit)
                    {
                        important.Add(point);
                    }
                }
            }

            // the site's own heading (relative to its static) decides a tie
            Vector3 siteForward = Vector3.ProjectOnPlane(Quaternion.AngleAxis(site.InitialCameraRotation, siteTransform.up) * siteTransform.forward, up).normalized;

            Camera view = FlightCamera.fetch != null && FlightCamera.fetch.mainCamera != null ? FlightCamera.fetch.mainCamera : Camera.main;
            float tanV = Mathf.Tan((view != null ? view.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * (Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f);
            float focusBelow = Mathf.Atan(focusLower * tanV);
            float nearest = Mathf.Max(minDistance, siteSize * 3f);

            float bestScore = float.MinValue;
            Vector3 bestPosition = focus - siteForward * nearest;
            Vector3 bestDirection = siteForward;
            float bestDistance = nearest, bestElevation = preferredElevation, bestVisible = 0f;
            foreach (float elevationDeg in elevations)
            {
                float elevation = elevationDeg * Mathf.Deg2Rad;
                for (float angle = 0f; angle < 360f; angle += headingStep)
                {
                    Vector3 horizontal = Quaternion.AngleAxis(angle, up) * north;
                    Vector3 forward = horizontal * Mathf.Cos(elevation) - up * Mathf.Sin(elevation);
                    Vector3 toFocus = horizontal * Mathf.Cos(elevation + focusBelow) - up * Mathf.Sin(elevation + focusBelow);
                    Quaternion inverse = Quaternion.Inverse(Quaternion.LookRotation(forward, up));

                    // the closest distance at which the site and the base's main cluster fit the frame
                    float distance = nearest;
                    while (!Fits(important, focus - toFocus * distance, inverse, tanH, tanV) && distance < maxDistance)
                    {
                        distance = Mathf.Min(maxDistance, distance * 1.1f);
                    }
                    Vector3 camera = focus - toFocus * distance;

                    float visible = 0f, minX = 0f, maxX = 0f;
                    for (int i = 0; i < points.Count; i++)
                    {
                        if (OnScreen(points[i], camera, inverse, tanH, tanV, 1f, out float x))
                        {
                            visible += weights[i];
                            minX = Mathf.Min(minX, x);
                            maxX = Mathf.Max(maxX, x);
                        }
                    }
                    bool siteInView = OnScreen(siteCenter, camera, inverse, tanH, tanV, 0.9f, out float _);
                    float share = totalWeight > 0f ? visible / totalWeight : 1f;
                    float spread = (maxX - minX) * 0.5f;
                    float score = 2f * share + 0.8f * spread + (siteInView ? 0.5f : 0f) - 0.4f * (distance / maxDistance)
                        - 0.02f * Mathf.Abs(elevationDeg - preferredElevation) - 0.002f * Vector3.Angle(horizontal, siteForward) / 180f;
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
            Log.Normal("Automatic camera view of " + site.LaunchSiteName + ": " + points.Count + " statics around (" + (important.Count - 1) + " framed), " +
                (bestVisible * 100f).ToString("F0") + " % in view, elevation " + bestElevation + ", " + bestDistance.ToString("F0") + " m from the focus");
        }


        /// <summary>
        /// The point is on the screen (within a part of it): its horizontal screen position, -1 to 1
        /// </summary>
        private static bool OnScreen(Vector3 point, Vector3 camera, Quaternion inverse, float tanH, float tanV, float part, out float x)
        {
            Vector3 v = inverse * (point - camera);
            x = 0f;
            if (v.z < 1f)
            {
                return false;
            }
            x = v.x / (v.z * tanH);
            float y = v.y / (v.z * tanV);
            return Mathf.Abs(x) <= part && Mathf.Abs(y) <= part;
        }


        /// <summary>
        /// The middle of a static's model (its renderers' bounds), at the height of its origin
        /// </summary>
        private static Vector3 Center(StaticInstance instance, Vector3 origin)
        {
            if (instance == null || instance.gameObject == null)
            {
                return origin;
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
            if (!any)
            {
                return origin;
            }
            // the middle, moved down (along the surface's up) to the static's origin
            Vector3 up = (origin - instance.CelestialBody.transform.position).normalized;
            return bounds.center - up * Vector3.Dot(bounds.center - origin, up);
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
