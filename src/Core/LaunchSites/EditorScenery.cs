using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// The view out of the VAB's and SPH's doors at the launch site the vessel will launch from. KSP shows a fixed KSC
    /// there (the editor's scenery: the KSC's buildings, pads and runway under "SpaceCenter", a large grass terrain
    /// "ksc_terrain", a sky box with fog, drawn by the "sceneryCam"). For a launch site away from the KSC:
    /// - the KSC's buildings, pads and runway are hidden, and what stands outside the building's own doors (it has its
    ///   own ground with roads, tanks and vehicles: what lies outside its interior)
    /// - the terrain and the building's ground get the surface color at the site, read from the body's map (its scaled
    ///   space texture), on a grey version of the grass texture
    /// - airless bodies get no sky box and no fog (KSP's star field shows), other bodies with an atmosphere a sky and fog
    ///   tinted with the ground color; the home world keeps its sky
    /// It follows the launch site chosen in the editor; for the KSC's own sites the scenery stays as it is.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    internal class EditorScenery : MonoBehaviour
    {
        private static readonly FieldInfo sceneryRootField = typeof(EditorDriver).GetField("editorSceneryRoot", BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        // closer to the KSC than this a site shows the KSC
        private const double kscRange = 5000d;
        private const int sampleWidth = 1024;
        private static Texture2D greyTerrain;
        private static Texture greyTerrainSource;

        private string shownSite;
        private Transform root;
        private Camera sceneryCamera;

        // what was changed, to put it back
        private readonly List<GameObject> hidden = new List<GameObject>();
        private readonly List<Renderer> switchedOff = new List<Renderer>();
        private readonly Dictionary<Renderer, Material[]> grounds = new Dictionary<Renderer, Material[]>();
        private Renderer terrain;
        private Material terrainMaterial;
        private Material terrainCopy;
        private Material skybox;
        private Material skyboxCopy;
        private bool fog;
        private Color fogColor;
        private CameraClearFlags clearFlags;
        private bool changed;


        private void Start()
        {
            root = (sceneryRootField?.GetValue(EditorDriver.fetch) as Transform) ?? (sceneryRootField?.GetValue(EditorDriver.fetch) as GameObject)?.transform;
            foreach (Camera camera in Camera.allCameras)
            {
                if (camera.name == "sceneryCam")
                {
                    sceneryCamera = camera;
                }
            }
        }


        private void Update()
        {
            // after KSP set the editor up (it sets the building up after the scene loaded)
            if (EditorLogic.fetch == null || Time.timeSinceLevelLoad < 2f)
            {
                return;
            }
            string site = LaunchSiteManager.getCurrentLaunchSite();
            if (root == null || site == shownSite)
            {
                return;
            }
            shownSite = site;
            Restore();
            try
            {
                Show(LaunchSiteManager.GetLaunchSiteByName(site));
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not show the launch site outside the editor: " + e);
                Restore();
            }
        }


        private void Show(KKLaunchSite site)
        {
            if (site == null || site.body == null || AtKSC(site))
            {
                return;
            }
            changed = true;
            foreach (Transform child in root)
            {
                if (child.name == "SpaceCenter")
                {
                    foreach (Transform facility in child)
                    {
                        if (facility.gameObject.activeSelf)
                        {
                            facility.gameObject.SetActive(false);
                            hidden.Add(facility.gameObject);
                        }
                    }
                }
            }

            LaunchSiteTreePosition(site, out double latitude, out double longitude);
            Color ground = SurfaceColor(site.body, latitude, longitude);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.Equals("ksc_terrain", StringComparison.OrdinalIgnoreCase))
                {
                    terrain = renderer;
                    terrainMaterial = renderer.sharedMaterial;
                    terrainCopy = new Material(terrainMaterial);
                    Texture grey = GreyTerrain(terrainMaterial.mainTexture);
                    if (grey != null)
                    {
                        terrainCopy.mainTexture = grey;
                    }
                    // the grey texture averages 0.5
                    terrainCopy.color = new Color(Mathf.Clamp01(ground.r * 2f), Mathf.Clamp01(ground.g * 2f), Mathf.Clamp01(ground.b * 2f), 1f);
                    renderer.sharedMaterial = terrainCopy;
                    break;
                }
            }
            if (terrainCopy != null)
            {
                ShowBuildingOutside(terrainCopy);
            }

            fog = RenderSettings.fog;
            fogColor = RenderSettings.fogColor;
            skybox = RenderSettings.skybox;
            if (sceneryCamera != null)
            {
                clearFlags = sceneryCamera.clearFlags;
            }
            if (!site.body.atmosphere)
            {
                RenderSettings.fog = false;
                if (sceneryCamera != null)
                {
                    sceneryCamera.clearFlags = CameraClearFlags.Depth;
                }
            }
            else if (!site.body.isHomeWorld)
            {
                Color sky = Color.Lerp(Color.white, Brightest(ground), 0.6f);
                if (skybox != null && skybox.HasProperty("_Tint"))
                {
                    skyboxCopy = new Material(skybox);
                    skyboxCopy.SetColor("_Tint", sky * 0.5f);
                    RenderSettings.skybox = skyboxCopy;
                }
                RenderSettings.fogColor = Color.Lerp(fogColor, Brightest(ground), 0.6f);
            }
            Log.Normal("Outside the " + EditorDriver.editorFacility + ": " + site.LaunchSiteName + " on " + site.body.name + ", ground " + ground + ", " + hidden.Count + " KSC facilities hidden, " + switchedOff.Count + " objects outside the building switched off, " + grounds.Count + " grounds");
        }


        /// <summary>
        /// The editor building (VAB or SPH) has its own piece of the KSC outside its doors: its grounds (KSP's ground shader)
        /// get the site's ground, the rest outside its interior (the largest of its interior meshes) is switched off
        /// </summary>
        private void ShowBuildingOutside(Material ground)
        {
            Transform building = null;
            foreach (Renderer renderer in FindObjectsOfType<Renderer>())
            {
                if (!renderer.transform.IsChildOf(root) && renderer.name.Contains("exterior_ground"))
                {
                    building = renderer.transform.root;
                    break;
                }
            }
            if (building == null)
            {
                return;
            }
            Renderer[] renderers = building.GetComponentsInChildren<Renderer>(true);
            Bounds interior = new Bounds();
            float largest = 0f;
            foreach (Renderer renderer in renderers)
            {
                Vector3 size = renderer.bounds.size;
                float volume = size.x * size.y * size.z;
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.name.Contains("interior") && volume > largest)
                {
                    largest = volume;
                    interior = renderer.bounds;
                }
            }
            if (largest <= 0f)
            {
                return;
            }
            interior.Expand(10f);
            foreach (Renderer renderer in renderers)
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer)
                {
                    continue;
                }
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.shader.name.Contains("Diffuse Ground KSC"))
                {
                    // all its materials: grass, asphalt, markings and the crawlerway are parts of the same ground mesh
                    Material[] materials = renderer.sharedMaterials;
                    grounds[renderer] = materials;
                    Material[] site = new Material[materials.Length];
                    for (int i = 0; i < site.Length; i++)
                    {
                        site[i] = ground;
                    }
                    renderer.sharedMaterials = site;
                }
                else if (!interior.Contains(renderer.bounds.center))
                {
                    renderer.enabled = false;
                    switchedOff.Add(renderer);
                }
            }
        }


        private void Restore()
        {
            if (!changed)
            {
                return;
            }
            changed = false;
            foreach (Renderer renderer in switchedOff)
            {
                if (renderer != null)
                {
                    renderer.enabled = true;
                }
            }
            switchedOff.Clear();
            foreach (KeyValuePair<Renderer, Material[]> ground in grounds)
            {
                if (ground.Key != null)
                {
                    ground.Key.sharedMaterials = ground.Value;
                }
            }
            grounds.Clear();
            foreach (GameObject facility in hidden)
            {
                if (facility != null)
                {
                    facility.SetActive(true);
                }
            }
            hidden.Clear();
            if (terrain != null && terrainMaterial != null)
            {
                terrain.sharedMaterial = terrainMaterial;
            }
            if (terrainCopy != null)
            {
                Destroy(terrainCopy);
            }
            terrain = null;
            terrainMaterial = terrainCopy = null;
            RenderSettings.fog = fog;
            RenderSettings.fogColor = fogColor;
            RenderSettings.skybox = skybox;
            if (skyboxCopy != null)
            {
                Destroy(skyboxCopy);
                skyboxCopy = null;
            }
            if (sceneryCamera != null)
            {
                sceneryCamera.clearFlags = clearFlags;
            }
        }


        private void OnDestroy()
        {
            Restore();
        }


        #region helpers

        private static bool AtKSC(KKLaunchSite site)
        {
            if (!site.body.isHomeWorld)
            {
                return false;
            }
            if (site.LaunchSiteName == "LaunchPad" || site.LaunchSiteName == "Runway")
            {
                return true;
            }
            SpaceCenter ksc = SpaceCenterManager.KSC;
            if (ksc == null || ksc.cb == null)
            {
                return false;
            }
            LaunchSiteTreePosition(site, out double latitude, out double longitude);
            return ksc.GreatCircleDistance(ksc.cb.GetRelSurfaceNVector(latitude, longitude)) < kscRange;
        }


        private static void LaunchSiteTreePosition(KKLaunchSite site, out double latitude, out double longitude)
        {
            Modules.LaunchSiteTree.GetPosition(site, out latitude, out longitude);
        }


        /// <summary>
        /// The surface color at the position, from the body's scaled space texture: the scaled mesh's vertex closest to
        /// the position gives the texture coordinate (whatever mapping the body's texture uses)
        /// </summary>
        private static Color SurfaceColor(CelestialBody body, double latitude, double longitude)
        {
            Color fallback = new Color(0.45f, 0.45f, 0.45f, 1f);
            GameObject scaled = body.scaledBody;
            Mesh mesh = scaled?.GetComponent<MeshFilter>()?.sharedMesh;
            Texture texture = scaled?.GetComponent<Renderer>()?.sharedMaterial?.mainTexture;
            if (mesh == null || texture == null || !mesh.isReadable)
            {
                return fallback;
            }
            Vector3 direction = scaled.transform.InverseTransformDirection((Vector3)(body.GetWorldSurfacePosition(latitude, longitude, 0d) - body.position)).normalized;
            Vector3[] vertices = mesh.vertices;
            Vector2[] uvs = mesh.uv;
            if (uvs.Length != vertices.Length || vertices.Length == 0)
            {
                return fallback;
            }
            int closest = 0;
            float best = float.MinValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                float dot = Vector3.Dot(vertices[i].normalized, direction);
                if (dot > best)
                {
                    best = dot;
                    closest = i;
                }
            }
            Vector2 uv = uvs[closest];

            // the texture may not be readable: it is drawn into a render texture and read back around the point
            int width = sampleWidth;
            int height = sampleWidth / 2;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            RenderTexture active = RenderTexture.active;
            Texture2D read = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                read.Apply(false);
                int x = Mathf.Clamp(Mathf.RoundToInt(Mathf.Repeat(uv.x, 1f) * (width - 1)), 0, width - 1);
                int y = Mathf.Clamp(Mathf.RoundToInt(Mathf.Repeat(uv.y, 1f) * (height - 1)), 0, height - 1);
                Color sum = Color.clear;
                int count = 0;
                for (int dx = -3; dx <= 3; dx++)
                {
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        sum += read.GetPixel((x + dx + width) % width, Mathf.Clamp(y + dy, 0, height - 1));
                        count++;
                    }
                }
                Color color = sum / count;
                color.a = 1f;
                return color;
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Destroy(read);
            }
        }


        /// <summary>
        /// A grey version of the terrain's grass texture (averaging 0.5), to be tinted with the site's ground color
        /// </summary>
        private static Texture GreyTerrain(Texture source)
        {
            if (source == null)
            {
                return null;
            }
            if (greyTerrain != null && greyTerrainSource == source)
            {
                return greyTerrain;
            }
            int width = Mathf.Min(source.width, 1024);
            int height = Mathf.Min(source.height, 1024);
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            RenderTexture active = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                Texture2D grey = new Texture2D(width, height, TextureFormat.RGBA32, true);
                grey.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                Color[] pixels = grey.GetPixels();
                float total = 0f;
                for (int i = 0; i < pixels.Length; i++)
                {
                    total += pixels[i].grayscale;
                }
                float scale = 0.5f / Mathf.Max(total / pixels.Length, 0.01f);
                for (int i = 0; i < pixels.Length; i++)
                {
                    float value = Mathf.Clamp01(pixels[i].grayscale * scale);
                    pixels[i] = new Color(value, value, value, 1f);
                }
                grey.SetPixels(pixels);
                grey.wrapMode = TextureWrapMode.Repeat;
                grey.Apply(true);
                if (greyTerrain != null)
                {
                    Destroy(greyTerrain);
                }
                greyTerrain = grey;
                greyTerrainSource = source;
                return grey;
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
            }
        }


        /// <summary>
        /// The color at full brightness (its brightest channel at 1)
        /// </summary>
        private static Color Brightest(Color color)
        {
            float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b), 0.01f);
            return new Color(color.r / max, color.g / max, color.b / max, 1f);
        }

        #endregion
    }
}
