using System;
using HarmonyLib;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// The view of the Space Center scene at a launch site. A site can have a saved view (CameraPosition and
    /// CameraDirection, relative to the site's static: saved in the launch site editor from the flight camera); sites
    /// without one get an automatic view composed like an aerial photo of the site and its base (see AutomaticView).
    /// The view is turned into KSP's Space Center camera: it orbits a point (its heading, elevation and zoom), which
    /// sits at a height above a pivot and can be panned away from it (pos).
    /// </summary>
    internal static class SiteCameraView
    {
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, Vector3> panRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, Vector3>("pos");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, float> altitudeMinRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, float>("altitudeMin");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, float> altitudeMaxRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, float>("altitudeMax");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, float> zoomRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, float>("zoom");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, float> elevationRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, float>("elevationAngle");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, float> altitudeRef = AccessTools.FieldRefAccess<SpaceCenterCamera2, float>("altitude");

        internal struct CameraLimits
        {
            internal readonly float? ZoomMin, ZoomMax, ElevationMin, ElevationMax, AltitudeMin, AltitudeMax, Radius;

            internal CameraLimits(float? zoomMin, float? zoomMax, float? elevationMin, float? elevationMax,
                float? altitudeMin, float? altitudeMax, float? radius)
            {
                ZoomMin = zoomMin;
                ZoomMax = zoomMax;
                ElevationMin = elevationMin;
                ElevationMax = elevationMax;
                AltitudeMin = altitudeMin;
                AltitudeMax = altitudeMax;
                Radius = radius;
            }

            internal bool IsEmpty => !ZoomMin.HasValue && !ZoomMax.HasValue && !ElevationMin.HasValue &&
                !ElevationMax.HasValue && !AltitudeMin.HasValue && !AltitudeMax.HasValue && !Radius.HasValue;

            internal bool IsValid => ValidBounds(ZoomMin, ZoomMax) && ValidBounds(ElevationMin, ElevationMax) &&
                ValidBounds(AltitudeMin, AltitudeMax) && Finite(Radius) && !(Radius < 0f) && !(ZoomMin < 0f) && !(ZoomMax < 0f);

            private static bool ValidBounds(float? min, float? max) => Finite(min) && Finite(max) && !(min > max);

            private static bool Finite(float? value) =>
                !value.HasValue || (!float.IsNaN(value.Value) && !float.IsInfinity(value.Value));
        }

        private static CameraLimits requestedLimits, normalLimits;
        private static SpaceCenterCamera2 limitedCamera;

        internal static bool SetLimits(CameraLimits limits)
        {
            if (!limits.IsValid)
            {
                return false;
            }
            requestedLimits = limits;
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                ApplyLimits(CameraController.GetSceneSpaceCenterCam());
            }
            return true;
        }

        internal static void ApplyLimits(SpaceCenterCamera2 camera)
        {
            if (camera == null)
            {
                return;
            }
            bool wasLimited = limitedCamera == camera;
            RestoreLimits(camera);
            if (requestedLimits.IsEmpty)
            {
                if (wasLimited)
                {
                    ClampView(camera);
                }
                return;
            }

            normalLimits = new CameraLimits(camera.zoomMin, camera.zoomMax, camera.elevationMin, camera.elevationMax,
                altitudeMinRef(camera), altitudeMaxRef(camera), camera.movementRadius);
            limitedCamera = camera;
            ApplyBounds(requestedLimits.ZoomMin, requestedLimits.ZoomMax, ref camera.zoomMin, ref camera.zoomMax);
            ApplyBounds(requestedLimits.ElevationMin, requestedLimits.ElevationMax, ref camera.elevationMin, ref camera.elevationMax);
            ApplyBounds(requestedLimits.AltitudeMin, requestedLimits.AltitudeMax, ref altitudeMinRef(camera), ref altitudeMaxRef(camera));
            camera.movementRadius = requestedLimits.Radius ?? camera.movementRadius;
            ClampView(camera);
        }

        private static void ApplyBounds(float? min, float? max, ref float lower, ref float upper)
        {
            lower = min ?? Mathf.Min(lower, max ?? upper);
            upper = max ?? Mathf.Max(upper, lower);
        }

        private static void RestoreLimits(SpaceCenterCamera2 camera)
        {
            if (limitedCamera != camera)
            {
                return;
            }
            camera.zoomMin = normalLimits.ZoomMin.Value;
            camera.zoomMax = normalLimits.ZoomMax.Value;
            camera.elevationMin = normalLimits.ElevationMin.Value;
            camera.elevationMax = normalLimits.ElevationMax.Value;
            altitudeMinRef(camera) = normalLimits.AltitudeMin.Value;
            altitudeMaxRef(camera) = normalLimits.AltitudeMax.Value;
            camera.movementRadius = normalLimits.Radius.Value;
            limitedCamera = null;
        }

        private static void ClampView(SpaceCenterCamera2 camera)
        {
            zoomRef(camera) = Mathf.Clamp(zoomRef(camera), camera.zoomMin, camera.zoomMax);
            elevationRef(camera) = Mathf.Clamp(elevationRef(camera), camera.elevationMin, camera.elevationMax);
            altitudeRef(camera) = Mathf.Clamp(altitudeRef(camera), altitudeMinRef(camera), altitudeMaxRef(camera));
            panRef(camera) = Vector3.ClampMagnitude(panRef(camera), camera.movementRadius);
        }

        [HarmonyPatch(typeof(SpaceCenterCamera2), nameof(SpaceCenterCamera2.ResetCamera))]
        private static class ResetCameraPatch
        {
            private static void Postfix(SpaceCenterCamera2 __instance)
            {
                if (__instance == limitedCamera)
                {
                    ClampView(__instance);
                }
            }
        }

        // the automatic view (see AutomaticView)
        private const float headingStep = 5f;
        private const float preferredElevation = 30f;
        private static readonly float[] elevations = { 25f, 30f, 35f, 40f };
        // the camera looks at a point this far from the subject towards the middle of the base's main cluster
        private const float focusToBase = 0.4f;
        // the base's main cluster: structures within this many times the median distance from its middle (at least 150 m)
        private const float clusterFactor = 2f;
        private const float clusterMinimum = 150f;
        // statics of the group this close to the site are framed
        private const float groupRange = 1500f;
        private const float maxDistance = 1800f;
        private const float minDistance = 150f;
        // the frame the subject and the cluster should fit in (of the half width and height)
        private const float frameMargin = 0.8f;
        // a three-quarter view: this angle (degrees) between the view and the site's long axis
        private const float diagonalAngle = 40f;
        // structures: at least this high and this big (half diagonal, m); flat statics (taxiways, ground tiles,
        // approach lights) and small ones (vehicles, flags, wind socks) are not framed
        private const float structureHeight = 4f;
        private const float structureSize = 6f;
        // a runway's subject point keeps this far from its ends
        private const float runwayEndMargin = 150f;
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
                GameEvents.onGameSceneLoadRequested.Remove(sceneListener.OnSceneLoadRequested);
                GameEvents.onGameSceneLoadRequested.Add(sceneListener.OnSceneLoadRequested);
            }
        }


        /// <summary>
        /// The scene load handler on an object: KSP's EventData can't take static methods (EvtDelegate reads the
        /// delegate's Target.GetType(), a NullReferenceException for a static method)
        /// </summary>
        private sealed class SceneListener
        {
            internal void OnSceneLoadRequested(GameScenes scene)
            {
                GameEvents.onGameSceneLoadRequested.Remove(OnSceneLoadRequested);
                ShowWorld();
            }
        }

        private static readonly SceneListener sceneListener = new SceneListener();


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


        /// <summary>
        /// The site's view was changed (API): when the Space Center scene shows the site, its camera goes to the new
        /// view at once; the site's preview is rendered again
        /// </summary>
        internal static void ViewChanged(KKLaunchSite site)
        {
            bool shown = HighLogic.LoadedScene == GameScenes.SPACECENTER && placedSite == site;
            if (shown)
            {
                SpaceCenterCamera2 camera = CameraController.GetSceneSpaceCenterCam();
                try
                {
                    if (camera == null)
                    {
                        shown = false;
                    }
                    else if (OffworldSpaceCenter.Active && OffworldSpaceCenter.Site == site && OffworldSpaceCenter.Anchor != null)
                    {
                        Apply(camera, site, OffworldSpaceCenter.Anchor, OffworldSpaceCenter.Body.pqsController);
                    }
                    else
                    {
                        shown = PlaceAtSite(camera, site);
                    }
                }
                catch (Exception e)
                {
                    shown = false;
                    Log.UserWarning("Could not move the Space Center camera to the new view of " + site.LaunchSiteName + ": " + e.Message);
                }
            }
            SitePreview.ViewChanged(site, shown);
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
        internal static bool PlaceAtStatic(SpaceCenterCamera2 camera, StaticInstance instance, KKLaunchSite site)
        {
            CelestialBody body = instance?.CelestialBody;
            if (instance?.gameObject == null || body?.pqsController == null)
            {
                return false;
            }
            Transform siteTransform = instance.transform;
            PQS pqs = body.pqsController;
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
            camera.pqsName = body.name;
            Apply(camera, instance, site, pivot, pqs);
            return true;
        }


        /// <summary>
        /// Sets the camera (already under its pivot) to the site's view and resets it there
        /// </summary>
        internal static void Apply(SpaceCenterCamera2 camera, StaticInstance instance, KKLaunchSite site, Transform pivot, PQS pqs)
        {
            RestoreLimits(camera);
            Transform siteTransform = instance.transform;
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
                AutomaticView(instance, site?.InitialCameraRotation ?? 0f, site, out position, out direction);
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
            ApplyLimits(camera);
            placedSite = site;

            Log.Normal("Space Center camera at " + (site?.LaunchSiteName ?? instance.UUID) + " (" + kind + "): heading " + heading.ToString("F1") + ", elevation " +
                elevation.ToString("F1") + ", distance " + zoom.ToString("F0") + ", pan " + pan.magnitude.ToString("F0") + " m");
        }


        /// <summary>
        /// A pleasant view of the launch site and its base, composed like a drone photographer's aerial shot:
        /// - the launch site is the subject: it sits on a lower third of the picture (a runway is shown by the part next
        ///   to the base's buildings, not its middle),
        /// - the base's buildings stand behind it and fill the rest of the picture,
        /// - seen at a three-quarter angle (about 40 degrees off the site's axis, so a runway is a diagonal line leading
        ///   into the picture), looking down 25 to 40 degrees,
        /// - only as far away as the subject and the base's main cluster of buildings need to fit; only structures count
        ///   (flat statics like taxiways, ground tiles and approach lights and small ones like vehicles and flags don't).
        /// A site that is a whole KSP city (KSC2, Making History's sites: no KK model) is its launch pad's part of the
        /// city (the first part of LaunchPadTransform), and the city's other buildings are its base.
        /// </summary>
        internal static void AutomaticView(KKLaunchSite site, out Vector3 position, out Vector3 direction)
        {
            AutomaticView(site.staticInstance, site.InitialCameraRotation, site, out position, out direction);
        }

        private static void AutomaticView(StaticInstance siteInstance, float initialRotation, KKLaunchSite site, out Vector3 position, out Vector3 direction)
        {
            Transform siteTransform = siteInstance.transform;
            CelestialBody body = siteInstance.CelestialBody;

            // a KSP city: the launch pad's part of it
            Transform city = CityOf(siteInstance);
            Transform siteRoot = siteTransform;
            Transform pad = null;
            if (site != null && city != null && !string.IsNullOrEmpty(site.LaunchPadTransform))
            {
                pad = siteTransform.Find(site.LaunchPadTransform);
                if (pad != null)
                {
                    string first = site.LaunchPadTransform.Split('/')[0];
                    Transform part = siteTransform.Find(first);
                    siteRoot = part != null ? part : pad;
                }
            }

            Vector3 up = (siteTransform.position - body.transform.position).normalized;
            Vector3 north = Vector3.ProjectOnPlane(body.transform.up, up).normalized;
            if (north.sqrMagnitude < 0.5f)
            {
                north = Vector3.ProjectOnPlane(siteTransform.forward, up).normalized;
            }

            // the site: its model's middle and its long axis
            Vector3 siteCenter = pad != null ? pad.position : siteTransform.position;
            Vector3 siteAxis = Vector3.ProjectOnPlane((pad != null ? pad : siteTransform).forward, up).normalized;
            if (siteAxis.sqrMagnitude < 0.5f)
            {
                siteAxis = north;
            }
            float halfLength = 10f, halfWidth = 10f;
            if (Measure(siteRoot, out Vector3 center, out Vector3 extents))
            {
                siteCenter = center;
                Vector3 alongX = siteRoot.TransformVector(new Vector3(extents.x, 0f, 0f));
                Vector3 alongZ = siteRoot.TransformVector(new Vector3(0f, 0f, extents.z));
                bool xLonger = alongX.magnitude > alongZ.magnitude;
                halfLength = Mathf.Max(alongX.magnitude, alongZ.magnitude);
                halfWidth = Mathf.Min(alongX.magnitude, alongZ.magnitude);
                Vector3 axis = Vector3.ProjectOnPlane(xLonger ? alongX : alongZ, up);
                if (axis.sqrMagnitude > 0.01f)
                {
                    siteAxis = axis.normalized;
                }
            }
            bool linear = halfLength > 4f * Mathf.Max(halfWidth, 1f);

            // the base: the group's structures near the site, weighted by their size
            System.Collections.Generic.List<Vector3> points = new System.Collections.Generic.List<Vector3>();
            System.Collections.Generic.List<float> weights = new System.Collections.Generic.List<float>();
            GroupCenter group = siteInstance.groupCenter;
            if (group != null)
            {
                foreach (StaticInstance instance in group.childInstances)
                {
                    if (instance == siteInstance)
                    {
                        continue;
                    }
                    Vector3 point;
                    float weight;
                    if (instance.gameObject != null && Measure(instance, out Vector3 middle, out Vector3 size))
                    {
                        Vector3 scale = instance.transform.lossyScale;
                        Vector3 scaled = new Vector3(size.x * Mathf.Abs(scale.x), size.y * Mathf.Abs(scale.y), size.z * Mathf.Abs(scale.z));
                        // flat or small statics are no structures, but other launch sites (pads, helipads) are
                        bool structure = (scaled.y * 2f >= structureHeight && scaled.magnitude >= structureSize) || instance.launchSite != null;
                        if (!structure)
                        {
                            continue;
                        }
                        point = middle;
                        weight = Mathf.Clamp(scaled.magnitude, 2f, 80f);
                    }
                    else
                    {
                        point = group.anchorTransform.TransformPoint(instance.RelativePosition);
                        weight = 10f;
                    }
                    if (Vector3.Distance(point, siteCenter) > groupRange)
                    {
                        continue;
                    }
                    points.Add(point);
                    weights.Add(weight);
                }
            }
            // a KSP city's own buildings (each of its meshes), but not the launch pad's part
            int cityStructures = 0;
            if (city != null)
            {
                cityStructures = AddCityStructures(city, pad != null ? siteRoot : null, up, siteCenter, points, weights);
            }
            Vector3 baseCenter = WeightedCenter(points, weights, siteCenter);

            // the subject: a runway's part next to the base, other sites their middle
            Vector3 hero = siteCenter;
            if (linear && points.Count > 0)
            {
                float reach = Mathf.Max(0f, halfLength - runwayEndMargin);
                hero = siteCenter + siteAxis * Mathf.Clamp(Vector3.Dot(baseCenter - siteCenter, siteAxis), -reach, reach);
            }

            // the base's main cluster (not what lies far out)
            System.Collections.Generic.List<Vector3> cluster = new System.Collections.Generic.List<Vector3>();
            System.Collections.Generic.List<float> clusterWeights = new System.Collections.Generic.List<float>();
            if (points.Count > 0)
            {
                System.Collections.Generic.List<float> distances = new System.Collections.Generic.List<float>();
                foreach (Vector3 point in points)
                {
                    distances.Add(Vector3.Distance(point, baseCenter));
                }
                distances.Sort();
                float limit = Mathf.Max(clusterMinimum, distances[distances.Count / 2] * clusterFactor);
                for (int i = 0; i < points.Count; i++)
                {
                    if (Vector3.Distance(points[i], baseCenter) <= limit)
                    {
                        cluster.Add(points[i]);
                        clusterWeights.Add(weights[i]);
                    }
                }
            }
            float clusterWeight = 0f;
            foreach (float weight in clusterWeights)
            {
                clusterWeight += weight;
            }
            Vector3 focus = cluster.Count > 0 ? Vector3.Lerp(hero, WeightedCenter(cluster, clusterWeights, hero), focusToBase) : hero;
            System.Collections.Generic.List<Vector3> important = new System.Collections.Generic.List<Vector3>(cluster) { hero };

            // the site's own heading (relative to its static) decides a tie
            Vector3 siteForward = Vector3.ProjectOnPlane(Quaternion.AngleAxis(initialRotation, siteTransform.up) * siteTransform.forward, up).normalized;

            Camera view = FlightCamera.fetch != null && FlightCamera.fetch.mainCamera != null ? FlightCamera.fetch.mainCamera : Camera.main;
            float tanV = Mathf.Tan((view != null ? view.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * (Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f);

            float bestScore = float.MinValue;
            Vector3 bestPosition = focus - siteForward * minDistance;
            Vector3 bestDirection = siteForward;
            float bestDistance = minDistance, bestElevation = preferredElevation, bestVisible = 0f;
            foreach (float elevationDeg in elevations)
            {
                float elevation = elevationDeg * Mathf.Deg2Rad;
                for (float angle = 0f; angle < 360f; angle += headingStep)
                {
                    Vector3 horizontal = Quaternion.AngleAxis(angle, up) * north;
                    Vector3 forward = horizontal * Mathf.Cos(elevation) - up * Mathf.Sin(elevation);
                    Quaternion inverse = Quaternion.Inverse(Quaternion.LookRotation(forward, up));

                    // the closest distance at which the subject and the base's main cluster fit the frame
                    float distance = minDistance;
                    while (!Fits(important, focus - forward * distance, inverse, tanH, tanV) && distance < maxDistance)
                    {
                        distance = Mathf.Min(maxDistance, distance * 1.07f);
                    }
                    Vector3 camera = focus - forward * distance;

                    // as much of the cluster in the picture as possible
                    float visible = 0f;
                    for (int i = 0; i < cluster.Count; i++)
                    {
                        if (ToScreen(cluster[i], camera, inverse, tanH, tanV, out Vector2 screen) && Mathf.Abs(screen.x) <= 1f && Mathf.Abs(screen.y) <= 1f)
                        {
                            visible += clusterWeights[i];
                        }
                    }
                    float share = clusterWeight > 0f ? visible / clusterWeight : 1f;

                    // the subject on a lower third
                    float thirds = -2f;
                    if (ToScreen(hero, camera, inverse, tanH, tanV, out Vector2 heroScreen))
                    {
                        thirds = -Mathf.Min(Vector2.Distance(heroScreen, new Vector2(-1f / 3f, -1f / 3f)), Vector2.Distance(heroScreen, new Vector2(1f / 3f, -1f / 3f)));
                    }

                    // the base behind the subject
                    bool depth = points.Count > 0 && (inverse * (baseCenter - camera)).z > (inverse * (hero - camera)).z;

                    // a three-quarter view of the site
                    float offAxis = Vector3.Angle(horizontal, siteAxis);
                    if (offAxis > 90f)
                    {
                        offAxis = 180f - offAxis;
                    }
                    float diagonal = -Mathf.Abs(offAxis - diagonalAngle) / 50f;

                    float score = 2f * share + thirds + (depth ? 0.4f : 0f) + 0.6f * diagonal - 0.5f * (distance / maxDistance)
                        - 0.01f * Mathf.Abs(elevationDeg - preferredElevation) - 0.002f * Vector3.Angle(horizontal, siteForward) / 180f;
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
            Log.Normal("Automatic camera view of " + (site?.LaunchSiteName ?? siteInstance.UUID) + ": " + points.Count + " structures around (" + cluster.Count + " framed" +
                (city != null ? ", " + cityStructures + " of the city " + city.name + (pad != null ? ", pad " + site.LaunchPadTransform : ", no pad found") : "") + "), " +
                (bestVisible * 100f).ToString("F0") + " % in view, elevation " + bestElevation + ", " + bestDistance.ToString("F0") + " m from the focus" +
                (linear ? ", subject " + Vector3.Distance(hero, siteCenter).ToString("F0") + " m from the runway's middle" : ""));
        }


        /// <summary>
        /// The point's position on the screen (-1 to 1 inside), if it is in front of the camera
        /// </summary>
        private static bool ToScreen(Vector3 point, Vector3 camera, Quaternion inverse, float tanH, float tanV, out Vector2 screen)
        {
            Vector3 v = inverse * (point - camera);
            screen = Vector2.zero;
            if (v.z < 1f)
            {
                return false;
            }
            screen = new Vector2(v.x / (v.z * tanH), v.y / (v.z * tanV));
            return true;
        }


        /// <summary>
        /// The weighted middle of the points (or the fallback without any)
        /// </summary>
        private static Vector3 WeightedCenter(System.Collections.Generic.List<Vector3> points, System.Collections.Generic.List<float> weights, Vector3 fallback)
        {
            Vector3 sum = Vector3.zero;
            float total = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                sum += points[i] * weights[i];
                total += weights[i];
            }
            return total > 0f ? sum / total : fallback;
        }


        /// <summary>
        /// The KSP city (PQSCity2 or PQSCity) a static without a KK model is (KSC2, Making History's sites), or null
        /// </summary>
        private static Transform CityOf(StaticInstance instance)
        {
            if (instance.model != null || instance.gameObject == null)
            {
                return null;
            }
            PQSCity2 city2 = instance.gameObject.GetComponentInParent<PQSCity2>();
            if (city2 != null)
            {
                return city2.transform;
            }
            PQSCity city = instance.gameObject.GetComponentInParent<PQSCity>();
            return city != null ? city.transform : null;
        }


        /// <summary>
        /// A KSP city's structures (each of its meshes, as KSP's cities have no statics), without the launch pad's part,
        /// near the site; returns how many were added
        /// </summary>
        private static int AddCityStructures(Transform city, Transform padPart, Vector3 up, Vector3 siteCenter,
            System.Collections.Generic.List<Vector3> points, System.Collections.Generic.List<float> weights)
        {
            int added = 0;
            foreach (MeshFilter filter in city.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null && filter.GetComponent<MeshRenderer>() != null &&
                    AddCityStructure(filter.transform, filter.sharedMesh.bounds, padPart, up, siteCenter, points, weights))
                {
                    added++;
                }
            }
            foreach (SkinnedMeshRenderer skinned in city.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (AddCityStructure(skinned.transform, skinned.localBounds, padPart, up, siteCenter, points, weights))
                {
                    added++;
                }
            }
            return added;
        }


        /// <summary>
        /// One mesh of a KSP city as a structure, if it is one (high and big enough, near the site, not the pad's part)
        /// </summary>
        private static bool AddCityStructure(Transform part, Bounds local, Transform padPart, Vector3 up, Vector3 siteCenter,
            System.Collections.Generic.List<Vector3> points, System.Collections.Generic.List<float> weights)
        {
            if (padPart != null && part.IsChildOf(padPart))
            {
                return false;
            }
            // its world bounds: its middle, its height (along up) and its size
            Vector3 min = local.min, max = local.max;
            Vector3 sum = Vector3.zero;
            float low = float.MaxValue, high = float.MinValue;
            Vector3[] corners = new Vector3[8];
            for (int corner = 0; corner < 8; corner++)
            {
                corners[corner] = part.TransformPoint(new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z));
                sum += corners[corner];
                float height = Vector3.Dot(corners[corner], up);
                low = Mathf.Min(low, height);
                high = Mathf.Max(high, height);
            }
            Vector3 middle = sum / 8f;
            float size = 0f;
            foreach (Vector3 point in corners)
            {
                size = Mathf.Max(size, (point - middle).magnitude);
            }
            if (high - low < structureHeight || size < structureSize || Vector3.Distance(middle, siteCenter) > groupRange)
            {
                return false;
            }
            points.Add(middle);
            weights.Add(Mathf.Clamp(size, 2f, 80f));
            return true;
        }


        /// <summary>
        /// A static's model in its own space (its meshes' bounds): the middle (in world space, at the height of its
        /// origin) and the half size (unscaled, along its own axes)
        /// </summary>
        private static bool Measure(StaticInstance instance, out Vector3 center, out Vector3 extents)
        {
            center = Vector3.zero;
            extents = Vector3.zero;
            if (instance == null || instance.gameObject == null)
            {
                return false;
            }
            return Measure(instance.gameObject.transform, out center, out extents);
        }


        /// <summary>
        /// A transform's meshes (with its children's) in its own space: the middle (in world space, at the height of its
        /// origin) and the half size (unscaled, along its own axes)
        /// </summary>
        private static bool Measure(Transform root, out Vector3 center, out Vector3 extents)
        {
            center = Vector3.zero;
            extents = Vector3.zero;
            Bounds bounds = new Bounds();
            bool any = false;
            void Add(Transform part, Bounds local)
            {
                Vector3 min = local.min, max = local.max;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
                    Vector3 inRoot = root.InverseTransformPoint(part.TransformPoint(point));
                    if (!any)
                    {
                        bounds = new Bounds(inRoot, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(inRoot);
                    }
                }
            }
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null && filter.GetComponent<MeshRenderer>() != null)
                {
                    Add(filter.transform, filter.sharedMesh.bounds);
                }
            }
            foreach (SkinnedMeshRenderer skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Add(skinned.transform, skinned.localBounds);
            }
            if (!any)
            {
                return false;
            }
            center = root.TransformPoint(new Vector3(bounds.center.x, 0f, bounds.center.z));
            extents = bounds.extents;
            return true;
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
    }
}
