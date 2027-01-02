using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Where a runway begins and ends: a launch site's spawn point stands on the runway and looks along it, and the
    /// runway's model is measured from there in both directions. So a runway can be landed on from both ends without any
    /// extra settings or statics. Where this doesn't work, and for models with crossing runways, the ends are in a config
    /// (KK_RUNWAY, see ConfigPresets/Runways.cfg).
    /// </summary>
    internal class RunwayGeometry
    {
        // the touchdown point is this part of the runway behind its beginning, within these limits (m)
        private const float touchdownPart = 0.15f;
        private const float minTouchdown = 30f;
        private const float maxTouchdown = 300f;
        // the parts of the model that are the runway: on its center line, at least this wide, not far above or below the
        // spawn point (that one often floats some meters above the runway)
        private const float minPartWidth = 8f;
        private const float maxAboveSpawn = 3f;
        private const float maxBelowSpawn = 30f;
        private const float minUsableLength = 50f;

        private static readonly Dictionary<KKLaunchSite, List<RunwayGeometry>> cache = new Dictionary<KKLaunchSite, List<RunwayGeometry>>();
        private static readonly List<RunwayGeometry> none = new List<RunwayGeometry>();

        private const string configName = "KK_RUNWAY";

        // the spawn point (or the beginning from the config), in m from the site's object and along its axes: that one
        // moves with the planet
        private readonly Transform root;
        private readonly Vector3 localSpawn;
        private readonly Vector3 localForward;
        private readonly Vector3 localUp;
        // the ends along the spawn point's direction (m)
        private readonly float nearEnd;
        private readonly float farEnd;


        internal float Length => farEnd - nearEnd;

        /// <summary>The runway's length is known, and so its other end</summary>
        internal bool HasBothEnds { get; }


        /// <summary>
        /// The runways of a launch site (most have one, some models have crossing runways). Empty: it isn't a runway, or
        /// its model isn't there.
        /// </summary>
        internal static List<RunwayGeometry> GetAll(KKLaunchSite site)
        {
            if (site == null || site.sitecategory != LaunchSiteCategory.Runway || site.staticInstance == null || site.staticInstance.gameObject == null)
            {
                return none;
            }
            if (cache.TryGetValue(site, out List<RunwayGeometry> runways) && runways[0].root != null)
            {
                return runways;
            }
            runways = FromConfigs(site);
            if (runways.Count == 0)
            {
                if (!FindSpawnPoint(site, out Transform model, out Transform spawn))
                {
                    return none;
                }
                runways.Add(new RunwayGeometry(site, model, spawn));
            }
            cache[site] = runways;
            return runways;
        }


        /// <summary>
        /// Measures again when a runway is needed next (a new scene: the KSC's runway may have been upgraded, a static edited)
        /// </summary>
        internal static void Forget()
        {
            cache.Clear();
        }


        /// <summary>
        /// The runways that configs give for this launch site or for its model
        /// </summary>
        private static List<RunwayGeometry> FromConfigs(KKLaunchSite site)
        {
            List<RunwayGeometry> runways = new List<RunwayGeometry>();
            StaticModel model = site.staticInstance.model;
            foreach (UrlDir.UrlConfig config in GameDatabase.Instance.GetConfigs(configName))
            {
                ConfigNode node = config.config;
                bool isForSite = node.GetValue("LaunchSiteName") == site.LaunchSiteName;
                bool isForModel = model != null && node.HasValue("Model") && node.GetValue("Model") == model.name;
                if (!isForSite && !isForModel)
                {
                    continue;
                }
                Vector3 start = Vector3.zero;
                Vector3 finish = Vector3.zero;
                if (!node.TryGetValue("Start", ref start) || !node.TryGetValue("End", ref finish) || Vector3.Distance(start, finish) < minUsableLength)
                {
                    Log.UserWarning("The " + configName + " in " + config.url + " has no usable Start and End");
                    continue;
                }
                // the values are for the model in its own size
                float scale = isForModel ? site.staticInstance.ModelScale : 1f;
                runways.Add(new RunwayGeometry(site, start * scale, finish * scale));
            }
            return runways;
        }


        /// <summary>The ends from a config</summary>
        private RunwayGeometry(KKLaunchSite site, Vector3 start, Vector3 finish)
        {
            root = site.staticInstance.transform;
            localSpawn = start;
            localForward = (finish - start).normalized;
            localUp = Vector3.up;
            nearEnd = 0f;
            farEnd = Vector3.Distance(start, finish);
            HasBothEnds = true;
            Log.Normal("Runway " + site.LaunchSiteName + ": " + Length.ToString("F0") + " m long (from a " + configName + " config)");
        }


        private static bool FindSpawnPoint(KKLaunchSite site, out Transform model, out Transform spawn)
        {
            model = null;
            spawn = null;
            if (string.IsNullOrEmpty(site.LaunchPadTransform))
            {
                // the KSC's runway: KK's launch site for it has no model, KSP knows its spawn point
                PSystemSetup.SpaceCenterFacility facility = site.isStockSite ? PSystemSetup.Instance?.GetSpaceCenterFacility(site.LaunchSiteName) : null;
                if (facility == null || facility.facilityTransform == null || facility.spawnPoints == null || facility.spawnPoints.Length == 0)
                {
                    return false;
                }
                model = facility.facilityTransform;
                spawn = facility.spawnPoints[0].GetSpawnPointTransform();
            }
            else if (site.staticInstance.hasMesh)
            {
                model = site.staticInstance.mesh.transform;
                spawn = model.Find(site.LaunchPadTransform);
            }
            return model != null && spawn != null;
        }


        private RunwayGeometry(KKLaunchSite site, Transform model, Transform spawn)
        {
            // (the model itself can be replaced, the static's object stays)
            root = (site.staticInstance.gameObject != null && model.IsChildOf(site.staticInstance.transform)) ? site.staticInstance.transform : model;
            localSpawn = root.InverseTransformDirection(spawn.position - root.position);
            localForward = root.InverseTransformDirection(spawn.forward);
            localUp = root.InverseTransformDirection(spawn.up);

            HasBothEnds = Measure(model, spawn, Parts.Runway, out nearEnd, out farEnd, out float surface)
                || Measure(model, spawn, Parts.RunwayAndGrass, out nearEnd, out farEnd, out surface)
                || Measure(model, spawn, Parts.All, out nearEnd, out farEnd, out surface);
            if (HasBothEnds)
            {
                localSpawn += localUp * surface;
            }
            else
            {
                nearEnd = 0f;
                farEnd = 0f;
            }
            Log.Normal("Runway " + site.LaunchSiteName + ": " + (HasBothEnds
                ? Length.ToString("F0") + " m long, the spawn point is " + (-nearEnd).ToString("F0") + " m from its beginning and " + (-surface).ToString("F1") + " m above it"
                : "its length is unknown, it can only be landed on from its spawn point"));
            if (Log.LogDebugMessages)
            {
                LogParts(model, spawn);
            }
        }


        private enum Parts
        {
            /// <summary>What lies on the center line at about the spawn point's height, without grass (a static's grass is a part of its model too, often far larger than the runway)</summary>
            Runway,
            RunwayAndGrass,
            /// <summary>The whole model</summary>
            All
        }


        /// <summary>
        /// The distances from the spawn point to the model's ends, along the spawn point's direction, and the height of
        /// the runway's surface there (the spawn point can float above it)
        /// </summary>
        private static bool Measure(Transform model, Transform spawn, Parts parts, out float near, out float far, out float surface)
        {
            near = 0f;
            far = 0f;
            surface = 0f;
            float longest = 0f;
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                Mesh shape = ShapeOf(part);
                if (shape == null || !IsShown(part, model) || (parts == Parts.Runway && IsGrass(part)))
                {
                    continue;
                }
                Extent(part, shape.bounds, spawn, out Vector3 min, out Vector3 max);
                bool onCenterLine = min.x < 1f && max.x > -1f && max.x - min.x >= minPartWidth;
                bool atGround = min.y < maxAboveSpawn && max.y > -maxBelowSpawn;
                if (parts != Parts.All && !(onCenterLine && atGround))
                {
                    continue;
                }
                near = Mathf.Min(near, min.z);
                far = Mathf.Max(far, max.z);
                if (onCenterLine && max.z - min.z > longest)
                {
                    longest = max.z - min.z;
                    surface = Mathf.Clamp(max.y, -maxBelowSpawn, 0f);
                }
            }
            return far - near >= minUsableLength;
        }


        private static Mesh ShapeOf(Transform part)
        {
            MeshFilter filter = part.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                return filter.sharedMesh;
            }
            MeshCollider collider = part.GetComponent<MeshCollider>();
            return (collider != null && !collider.isTrigger) ? collider.sharedMesh : null;
        }


        /// <summary>
        /// The box around a part, seen from the spawn point: right of it, above it and in front of it (m)
        /// </summary>
        private static void Extent(Transform part, Bounds bounds, Transform spawn, out Vector3 min, out Vector3 max)
        {
            min = Vector3.one * float.MaxValue;
            max = Vector3.one * float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 offset = part.TransformPoint(corner) - spawn.position;
                Vector3 place = new Vector3(Vector3.Dot(offset, spawn.right), Vector3.Dot(offset, spawn.up), Vector3.Dot(offset, spawn.forward));
                min = Vector3.Min(min, place);
                max = Vector3.Max(max, place);
            }
        }


        /// <summary>
        /// The model's parts in the log, to see why a runway isn't measured right
        /// </summary>
        private static void LogParts(Transform model, Transform spawn)
        {
            int count = 0;
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                Mesh shape = ShapeOf(part);
                if (shape == null || ++count > 40)
                {
                    continue;
                }
                Extent(part, shape.bounds, spawn, out Vector3 min, out Vector3 max);
                Log.Normal("  " + part.name + (IsShown(part, model) ? "" : " (off)") + (IsGrass(part) ? " (grass)" : "") + ": from " + min.ToString("F1") + " to " + max.ToString("F1"));
            }
            Log.Normal("  (" + count + " parts; right of, above and in front of the spawn point, in m)");
        }


        /// <summary>Not a part that is switched off in the model (e.g. a wreck); the model itself can be: it's far away</summary>
        private static bool IsShown(Transform part, Transform model)
        {
            for (; part != null && part != model; part = part.parent)
            {
                if (!part.gameObject.activeSelf)
                {
                    return false;
                }
            }
            return true;
        }


        private static bool IsGrass(Transform part)
        {
            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            Material material = (renderer != null) ? renderer.sharedMaterial : null;
            string shader = (material != null && material.shader != null) ? material.shader.name : string.Empty;
            return shader == "KSP/Scenery/Diffuse Ground KSC" || shader == "KK/Ground_Multi_NoUV" || shader == "KK/Terrain";
        }


        private float TouchdownOffset => Mathf.Min(Mathf.Clamp(Length * touchdownPart, minTouchdown, maxTouchdown), Length / 2f);


        /// <summary>A point of the runway in world space: along the spawn point's direction, to the right of it and above it (m)</summary>
        private Vector3 Point(float along, float right, float above)
        {
            Vector3 forward = root.TransformDirection(localForward);
            Vector3 up = root.TransformDirection(localUp);
            return root.position + root.TransformDirection(localSpawn) + forward * along + Vector3.Cross(up, forward) * right + up * above;
        }


        internal Vector3 Center => Point((nearEnd + farEnd) / 2f, 0f, 0f);

        /// <summary>The spawn point's direction</summary>
        internal Vector3 Direction => root.TransformDirection(localForward);


        /// <param name="otherWay">landing against the spawn point's direction, from the far end</param>
        internal Vector3 LandingDirection(bool otherWay)
        {
            return otherWay ? -Direction : Direction;
        }


        internal Vector3 Touchdown(bool otherWay)
        {
            return Point(otherWay ? farEnd - TouchdownOffset : nearEnd + TouchdownOffset, 0f, 0f);
        }


        /// <summary>
        /// The corners of the touchdown zone, a little above the runway
        /// </summary>
        internal void TouchdownZone(bool otherWay, Vector3[] corners)
        {
            float middle = otherWay ? farEnd - TouchdownOffset : nearEnd + TouchdownOffset;
            float halfLength = Mathf.Clamp(TouchdownOffset * 0.4f, 12f, 60f);
            const float halfWidth = 12f;
            const float above = 0.6f;
            corners[0] = Point(middle - halfLength, -halfWidth, above);
            corners[1] = Point(middle - halfLength, halfWidth, above);
            corners[2] = Point(middle + halfLength, halfWidth, above);
            corners[3] = Point(middle + halfLength, -halfWidth, above);
        }
    }
}
