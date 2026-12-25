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
    /// - the KSC's buildings are hidden except the launch pad (VAB) or the runway (SPH), and so are the tanks and vehicles
    ///   outside the building's own doors (what lies outside its interior); its roads stay
    /// - the terrain and the grass of the building's ground and of the pad or runway get the surface color at the site,
    ///   read from the body's map (its scaled space texture), on grey versions of the grass textures
    /// - airless bodies get no sky box and no fog (KSP's star field shows), other bodies with an atmosphere a sky and fog
    ///   tinted with the ground color; the home world keeps its sky
    /// - gas giants (KSP's "Terrain/Gas Giant" shader: no main texture, the color comes from a cloud pattern looked up in a
    ///   color ramp) get the ramp's color at the site's pattern and a dark sky tinted with the color of their atmosphere
    ///   (the rim color ramp of their map). The terrain becomes clouds (the planet's pattern in its ramp's colors),
    ///   see-through where they are thin, fading into the sky at the horizon (fog in the sky's color). Everything of
    ///   the pad, the crawlerway and the building's grounds becomes metal plates (their grass too: nobody likes to stand
    ///   next to a hole in the clouds), the road lines' decal grey
    /// It follows the launch site chosen in the editor; for the KSC's own sites the scenery stays as it is.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    internal class EditorScenery : MonoBehaviour
    {
        private static readonly FieldInfo sceneryRootField = typeof(EditorDriver).GetField("editorSceneryRoot", BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        // closer to the KSC than this a site shows the KSC
        private const double kscRange = 5000d;
        private const int sampleWidth = 1024;
        private static readonly string[] grassTextures = { "_NearGrassTexture", "_MidGrassTexture", "_FarGrassTexture" };
        private static readonly Dictionary<Texture, Texture2D> greyTextures = new Dictionary<Texture, Texture2D>();
        private static readonly Dictionary<Texture, Color> textureMeans = new Dictionary<Texture, Color>();

        private string shownSite;
        private Transform root;
        private Camera sceneryCamera;

        // what was changed, to put it back
        private readonly List<GameObject> hidden = new List<GameObject>();
        private readonly List<Renderer> switchedOff = new List<Renderer>();
        private readonly List<Behaviour> lightsOff = new List<Behaviour>();
        private readonly Dictionary<Renderer, Material[]> grounds = new Dictionary<Renderer, Material[]>();
        private readonly Dictionary<Material, Material> groundCopies = new Dictionary<Material, Material>();
        private Color groundColor;
        private Renderer terrain;
        private Material terrainMaterial;
        private Material terrainCopy;
        private Material skybox;
        private Material skyboxCopy;
        // a gas giant: clouds and metal (see Show)
        private Material cloudMap;
        private readonly Dictionary<Material, Material> metalCopies = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Texture2D> cloudTextures = new Dictionary<Material, Texture2D>();
        private static readonly Dictionary<Texture, Texture2D> greyscaleTextures = new Dictionary<Texture, Texture2D>();
        // the editor building whose grounds are shown outside its doors
        private Transform building;
        private static Texture2D metalTexture;
        private static readonly Color metalTint = new Color(0.42f, 0.44f, 0.47f, 1f);
        private bool fog;
        private Color fogColor;
        private CameraClearFlags clearFlags;
        private bool changed;


        /// <summary>
        /// Shows the site when KSP has set the editor up (onEditorStarted: also after a restart of the editor) and when
        /// KK's launch site changes (LaunchSiteManager.OnLaunchSiteChanged)
        /// </summary>
        private void Start()
        {
            foreach (Camera camera in Camera.allCameras)
            {
                if (camera.name == "sceneryCam")
                {
                    sceneryCamera = camera;
                }
            }
            GameEvents.onEditorStarted.Add(OnEditorStarted);
            LaunchSiteManager.OnLaunchSiteChanged += OnLaunchSiteChanged;
        }


        private void OnEditorStarted()
        {
            Refresh();
        }


        private void OnLaunchSiteChanged(string site)
        {
            Refresh();
        }


        /// <summary>
        /// Shows KK's current launch site outside the doors, once the editor is set up
        /// </summary>
        private void Refresh()
        {
            if (EditorLogic.fetch == null || EditorDriver.fetch == null)
            {
                return;
            }
            if (root == null)
            {
                root = (sceneryRootField?.GetValue(EditorDriver.fetch) as Transform) ?? (sceneryRootField?.GetValue(EditorDriver.fetch) as GameObject)?.transform;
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
                        if (facility.gameObject.activeSelf && !Kept(facility.name))
                        {
                            HideExceptRoads(facility);
                        }
                        Log.Normal("KSC facility " + facility.name + (Kept(facility.name) ? " kept" : " hidden"));
                    }
                }
            }

            LaunchSiteTreePosition(site, out double latitude, out double longitude);
            Material map = site.body.scaledBody?.GetComponent<Renderer>()?.sharedMaterial;
            bool gasGiant = IsGasGiant(map);
            Color ground = SurfaceColor(site.body, latitude, longitude);
            // the grey texture averages 0.5: the color doubled; a gas giant's cloud color as it is (its cloud tops are
            // darker than the editor's light makes them, tried in the game against Jool from a site on it)
            float groundScale = gasGiant ? 1f : 2f;
            groundColor = new Color(Mathf.Clamp01(ground.r * groundScale), Mathf.Clamp01(ground.g * groundScale), Mathf.Clamp01(ground.b * groundScale), 1f);
            cloudMap = gasGiant ? map : null;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.Equals("ksc_terrain", StringComparison.OrdinalIgnoreCase))
                {
                    terrain = renderer;
                    terrainMaterial = renderer.sharedMaterial;
                    terrainCopy = new Material(terrainMaterial);
                    Texture grey = (cloudMap != null) ? CloudTexture(cloudMap) : GreyTexture(terrainMaterial.mainTexture);
                    if (grey != null)
                    {
                        terrainCopy.mainTexture = grey;
                    }
                    if (cloudMap != null)
                    {
                        // clouds: see-through where they are thin (the sky box shows below them), drawn after the
                        // opaque scenery
                        Shader transparent = Shader.Find("Legacy Shaders/Transparent/Diffuse");
                        if (transparent != null)
                        {
                            terrainCopy.shader = transparent;
                            terrainCopy.renderQueue = 3000;
                        }
                    }
                    // the grey texture averages 0.5
                    terrainCopy.color = groundColor;
                    renderer.sharedMaterial = terrainCopy;
                    break;
                }
            }
            if (terrainCopy == null)
            {
                Log.Normal("No ksc_terrain outside the " + EditorDriver.editorFacility);
            }
            {
                ShowBuildingOutside(terrainCopy);
                // the kept pad or runway: its grass gets the site's ground
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (renderer != terrain && renderer.enabled)
                    {
                        ReplaceGround(renderer, terrainCopy);
                    }
                }
                if (cloudMap != null)
                {
                    // the asphalt of the pad's ramps and shoulders: metal like the grounds; the road lines' decal grey
                    // (its brown strips beside the crawler tracks)
                    List<Renderer> renderers = new List<Renderer>(root.GetComponentsInChildren<Renderer>(false));
                    if (building != null)
                    {
                        renderers.AddRange(building.GetComponentsInChildren<Renderer>(false));
                    }
                    foreach (Renderer renderer in renderers)
                    {
                        if (renderer != terrain && renderer.enabled && !(renderer is ParticleSystemRenderer))
                        {
                            ReplaceMetal(renderer);
                        }
                    }
                }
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
            else if (gasGiant && TryHorizonColor(map, out Color horizon))
            {
                // a dark sky tinted with the atmosphere's color; the fog in the sky's color at the horizon, so the clouds
                // fade into the sky (tried in the game)
                if (skybox != null && skybox.HasProperty("_Tint"))
                {
                    skyboxCopy = new Material(skybox);
                    skyboxCopy.SetColor("_Tint", horizon * 0.12f);
                    RenderSettings.skybox = skyboxCopy;
                }
                RenderSettings.fogColor = horizon * 0.28f;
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
            if (switchedOff.Count > 0)
            {
                Log.Normal("Switched off outside the " + EditorDriver.editorFacility + ": " + string.Join(", ", switchedOff.ConvertAll(r => r.name + " (" + r.sharedMaterial?.name + ")").ToArray()));
            }
        }


        /// <summary>
        /// The editor building (VAB or SPH) has its own piece of the KSC outside its doors: its grounds (KSP's ground shader)
        /// get the site's ground, the rest outside its interior (the largest of its interior meshes) is switched off
        /// </summary>
        private void ShowBuildingOutside(Material ground)
        {
            // the building: the model with KSP's ground shader that is not the scenery (the VAB's ground is named
            // "exterior_ground", the SPH's not)
            building = null;
            foreach (Renderer renderer in FindObjectsOfType<Renderer>())
            {
                if (renderer.transform.IsChildOf(root))
                {
                    continue;
                }
                if (renderer.name.Contains("exterior_ground"))
                {
                    building = renderer.transform.root;
                    break;
                }
                if (building == null && IsGround(renderer))
                {
                    building = renderer.transform.root;
                }
            }
            if (building == null)
            {
                Log.Normal("No building with a ground outside the " + EditorDriver.editorFacility);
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
            Log.Normal("Building " + building.name + ", interior " + interior);
            if (largest <= 0f)
            {
                // without the interior nothing is switched off, the grounds still get the site's ground
                foreach (Renderer renderer in renderers)
                {
                    ReplaceGround(renderer, ground);
                }
                return;
            }
            interior.Expand(10f);
            foreach (Renderer renderer in renderers)
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer)
                {
                    continue;
                }
                if (ReplaceGround(renderer, ground) || IsRoad(renderer))
                {
                    continue;
                }
                if (!interior.Contains(renderer.bounds.center))
                {
                    renderer.enabled = false;
                    switchedOff.Add(renderer);
                }
            }
        }


        /// <summary>
        /// A renderer with KSP's ground shader (grass blended with tarmac): its grass gets the site's ground, its tarmac
        /// (roads, the pad's concrete) stays. Materials without the grass textures get the terrain's material
        /// </summary>
        private bool ReplaceGround(Renderer renderer, Material fallback)
        {
            if (grounds.ContainsKey(renderer) || renderer is ParticleSystemRenderer)
            {
                return false;
            }
            if (!IsGround(renderer))
            {
                return false;
            }
            Material[] materials = renderer.sharedMaterials;
            Material[] site = new Material[materials.Length];
            for (int i = 0; i < site.Length; i++)
            {
                site[i] = GroundCopy(materials[i], fallback);
            }
            grounds[renderer] = materials;
            renderer.sharedMaterials = site;
            return true;
        }


        /// <summary>
        /// A gas giant: the asphalt materials of a renderer (the pad's ramps and shoulders, KSP's diffuse scenery shader)
        /// become metal plates with a little shine, the road lines' decal grey (its brown strips beside the crawler tracks;
        /// the white markings stay)
        /// </summary>
        private void ReplaceMetal(Renderer renderer)
        {
            Material[] current = renderer.sharedMaterials;
            Material[] site = null;
            for (int i = 0; i < current.Length; i++)
            {
                Material material = current[i];
                if (material == null || !material.HasProperty("_MainTex") || material.HasProperty("_TarmacTexture"))
                {
                    continue;
                }
                bool decal = material.name.Contains("lines_01_decal") && material.mainTexture != null;
                if (!decal && !material.name.Contains("asphalt"))
                {
                    continue;
                }
                if (!metalCopies.TryGetValue(material, out Material copy) && decal)
                {
                    copy = new Material(material);
                    copy.mainTexture = GreyscaleTexture(material.mainTexture);
                    metalCopies[material] = copy;
                }
                else if (copy == null)
                {
                    copy = new Material(material);
                    Shader specular = Shader.Find("KSP/Scenery/Specular");
                    if (specular != null)
                    {
                        copy.shader = specular;
                    }
                    copy.mainTexture = MetalTexture();
                    copy.color = metalTint;
                    if (copy.HasProperty("_SpecColor"))
                    {
                        copy.SetColor("_SpecColor", new Color(0.12f, 0.12f, 0.12f, 1f));
                    }
                    if (copy.HasProperty("_Shininess"))
                    {
                        copy.SetFloat("_Shininess", 0.35f);
                    }
                    metalCopies[material] = copy;
                }
                site = site ?? (Material[])current.Clone();
                site[i] = copy;
            }
            if (site == null)
            {
                return;
            }
            // put back with the grounds (a ground renderer is there already, with its own materials)
            if (!grounds.ContainsKey(renderer))
            {
                grounds[renderer] = current;
            }
            renderer.sharedMaterials = site;
        }


        private static bool IsGround(Renderer renderer)
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material != null && material.shader != null && material.shader.name.Contains("Diffuse Ground KSC"))
                {
                    return true;
                }
            }
            return false;
        }


        private Material GroundCopy(Material material, Material fallback)
        {
            if (material == null || material.shader == null || !material.shader.name.Contains("Diffuse Ground KSC") || !material.HasProperty("_GrassColor"))
            {
                return material != null && material.shader != null && material.shader.name.Contains("Diffuse Ground KSC") ? (fallback ?? material) : material;
            }
            if (groundCopies.TryGetValue(material, out Material copy))
            {
                return copy;
            }
            copy = new Material(material);
            // KSP's ground shader does not draw its grass color like the terrain's diffuse shader: at the KSC the grass
            // of the grounds looks like the terrain, which gives the scale between the two
            Color original = material.GetColor("_GrassColor");
            Color grass = Mean(material.HasProperty("_NearGrassTexture") ? material.GetTexture("_NearGrassTexture") : null) * original;
            Color terrainColor = Mean(terrainMaterial?.mainTexture) * (terrainMaterial != null && terrainMaterial.HasProperty("_Color") ? terrainMaterial.color : Color.white);
            float scale = terrainColor.grayscale / Mathf.Max(grass.grayscale, 0.01f);
            Color color = groundColor * scale;
            color.a = original.a;
            Log.Normal("Ground " + material.name + ": grass color " + original + " -> " + color + " (scale " + scale + ")");
            if (cloudMap != null)
            {
                // a gas giant: the grass is metal like the tarmac, at the brightness of the tarmac next to it (tried in
                // the game), in plates of one size near and far (KSP's grass grows larger with the distance)
                color = metalTint * scale * 1.8f;
                color.a = original.a;
                if (copy.HasProperty("_NearGrassTiling"))
                {
                    float tiling = copy.GetFloat("_NearGrassTiling");
                    foreach (string property in new[] { "_MidGrassTiling", "_FarGrassTiling" })
                    {
                        if (copy.HasProperty(property))
                        {
                            copy.SetFloat(property, tiling);
                        }
                    }
                }
            }
            foreach (string property in grassTextures)
            {
                if (copy.HasProperty(property))
                {
                    Texture grey = (cloudMap != null && copy.GetTexture(property) != null) ? MetalTexture() : GreyTexture(copy.GetTexture(property));
                    if (grey != null)
                    {
                        copy.SetTexture(property, grey);
                    }
                }
            }
            copy.SetColor("_GrassColor", color);
            if (cloudMap != null && copy.HasProperty("_TarmacTexture") && copy.GetTexture("_TarmacTexture") != null)
            {
                // the tarmac (crawlerway, roads, the pad's concrete): metal plates; textures with markings keep them, tinted
                if (copy.GetTexture("_TarmacTexture").name == "ksc_exterior_terrain_asphalt")
                {
                    copy.SetTexture("_TarmacTexture", MetalTexture());
                }
                if (copy.HasProperty("_TarmacColor"))
                {
                    copy.SetColor("_TarmacColor", metalTint);
                }
                if (copy.HasProperty("_SpecularColor"))
                {
                    copy.SetColor("_SpecularColor", new Color(0.08f, 0.08f, 0.08f, 1f));
                }
            }
            groundCopies[material] = copy;
            return copy;
        }


        private static bool IsRoad(Renderer renderer)
        {
            return IsRoad(renderer.name + " " + renderer.sharedMaterial?.name);
        }


        private static bool IsRoad(string name)
        {
            name = name.ToLowerInvariant();
            return name.Contains("crawler") || name.Contains("road");
        }


        /// <summary>
        /// Hides a KSC facility but its roads (the crawlerway to the pad is part of the VAB's)
        /// </summary>
        private void HideExceptRoads(Transform part)
        {
            if (IsRoad(part.name))
            {
                return;
            }
            bool hasRoad = false;
            foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(false))
            {
                hasRoad |= IsRoad(renderer) || IsRoad(renderer.transform.name);
            }
            if (!hasRoad)
            {
                part.gameObject.SetActive(false);
                hidden.Add(part.gameObject);
                return;
            }
            // its lights and flares: everything but the roads is hidden
            foreach (Behaviour light in part.GetComponents<Behaviour>())
            {
                if ((light is Light || light is LensFlare) && light.enabled)
                {
                    light.enabled = false;
                    lightsOff.Add(light);
                }
            }
            Renderer own = part.GetComponent<Renderer>();
            if (own != null && own.enabled && !IsRoad(own))
            {
                own.enabled = false;
                switchedOff.Add(own);
            }
            foreach (Transform child in part)
            {
                if (child.gameObject.activeSelf)
                {
                    HideExceptRoads(child);
                }
            }
        }


        /// <summary>
        /// The KSC facility kept outside the building: the VAB's launch pad, the SPH's runway
        /// </summary>
        private static bool Kept(string facility)
        {
            return EditorDriver.editorFacility == EditorFacility.SPH ? facility.Contains("Runway") : facility.Contains("LaunchPad");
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
            foreach (Behaviour light in lightsOff)
            {
                if (light != null)
                {
                    light.enabled = true;
                }
            }
            lightsOff.Clear();
            foreach (KeyValuePair<Renderer, Material[]> ground in grounds)
            {
                if (ground.Key != null)
                {
                    ground.Key.sharedMaterials = ground.Value;
                }
            }
            grounds.Clear();
            foreach (Material copy in groundCopies.Values)
            {
                Destroy(copy);
            }
            groundCopies.Clear();
            foreach (Material copy in metalCopies.Values)
            {
                Destroy(copy);
            }
            metalCopies.Clear();
            cloudMap = null;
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
            building = null;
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
            GameEvents.onEditorStarted.Remove(OnEditorStarted);
            LaunchSiteManager.OnLaunchSiteChanged -= OnLaunchSiteChanged;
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
        /// KSP's gas giant shader (Jool): the color comes from a cloud pattern (a map of the planet, its red channel)
        /// looked up in a color ramp, there is no main texture
        /// </summary>
        internal static bool IsGasGiant(Material material)
        {
            return material != null && material.HasProperty("_CloudPatternTexture") && material.HasProperty("_CloudColorMap")
                && material.GetTexture("_CloudPatternTexture") != null && material.GetTexture("_CloudColorMap") != null;
        }


        /// <summary>
        /// The color of the atmosphere at the horizon: the brightest end of the map's rim color ramp (Jool green, Kerbin's
        /// and Laythe's blue)
        /// </summary>
        private static bool TryHorizonColor(Material material, out Color color)
        {
            color = Color.clear;
            Texture ramp = (material != null && material.HasProperty("_rimColorRamp")) ? material.GetTexture("_rimColorRamp") : null;
            if (ramp == null)
            {
                return false;
            }
            Color[] pixels = ReadTexture(ramp, 64, 4);
            color = (pixels[0] + pixels[64] + pixels[128] + pixels[192]) / 4f;
            color.a = 1f;
            return true;
        }


        /// <summary>
        /// The color of a gas giant's color ramp for a value of its cloud pattern (0..1, the ramp runs bottom to top)
        /// </summary>
        private static Color RampColor(Texture ramp, float value)
        {
            Color[] pixels = ReadTexture(ramp, 4, 256);
            Color color = pixels[Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255) * 4 + 1];
            color.a = 1f;
            return color;
        }


        /// <summary>
        /// A texture's pixels at the given size (drawn into a render texture and read back: the texture may not be
        /// readable)
        /// </summary>
        private static Color[] ReadTexture(Texture texture, int width, int height)
        {
            return ReadTexture(texture, width, height, Vector2.one, Vector2.zero);
        }


        /// <summary>
        /// A part of a texture (scale and offset in texture coordinates) at the given size
        /// </summary>
        private static Color[] ReadTexture(Texture texture, int width, int height, Vector2 scale, Vector2 offset)
        {
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            RenderTexture active = RenderTexture.active;
            Texture2D read = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, target, scale, offset);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                read.Apply(false);
                return read.GetPixels();
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Destroy(read);
            }
        }


        /// <summary>
        /// The surface color at the position, from the body's scaled space texture: the scaled mesh's vertex closest to
        /// the position gives the texture coordinate (whatever mapping the body's texture uses). A gas giant: its cloud
        /// pattern there, looked up in its color ramp.
        /// </summary>
        private static Color SurfaceColor(CelestialBody body, double latitude, double longitude)
        {
            Color fallback = new Color(0.45f, 0.45f, 0.45f, 1f);
            GameObject scaled = body.scaledBody;
            Mesh mesh = scaled?.GetComponent<MeshFilter>()?.sharedMesh;
            Material material = scaled?.GetComponent<Renderer>()?.sharedMaterial;
            bool gasGiant = IsGasGiant(material);
            // a gas giant: its cloud pattern at the site, looked up in its color ramp below
            Texture texture = gasGiant ? material.GetTexture("_CloudPatternTexture") : material?.mainTexture;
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
                if (gasGiant)
                {
                    return RampColor(material.GetTexture("_CloudColorMap"), color.r);
                }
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
        /// The average color of a texture (white if it has none)
        /// </summary>
        private static Color Mean(Texture texture)
        {
            if (texture == null)
            {
                return Color.white;
            }
            if (!textureMeans.ContainsKey(texture))
            {
                GreyTexture(texture);
            }
            return textureMeans.TryGetValue(texture, out Color mean) ? mean : Color.white;
        }


        /// <summary>
        /// A grey version of a grass texture (averaging 0.5), to be tinted with the site's ground color
        /// </summary>
        private static Texture GreyTexture(Texture source)
        {
            if (source == null)
            {
                return null;
            }
            if (greyTextures.TryGetValue(source, out Texture2D cached) && cached != null)
            {
                return cached;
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
                Color sum = Color.clear;
                for (int i = 0; i < pixels.Length; i++)
                {
                    total += pixels[i].grayscale;
                    sum += pixels[i];
                }
                Color mean = sum / Mathf.Max(pixels.Length, 1);
                mean.a = 1f;
                textureMeans[source] = mean;
                float scale = 0.5f / Mathf.Max(total / pixels.Length, 0.01f);
                for (int i = 0; i < pixels.Length; i++)
                {
                    float value = Mathf.Clamp01(pixels[i].grayscale * scale);
                    pixels[i] = new Color(value, value, value, pixels[i].a);
                }
                grey.SetPixels(pixels);
                grey.wrapMode = TextureWrapMode.Repeat;
                grey.Apply(true);
                greyTextures[source] = grey;
                return grey;
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
            }
        }


        /// <summary>
        /// Seamless clouds from a gas giant's map, kept for the game session: a piece of its cloud pattern at the equator
        /// (mirrored, so it tiles without seams) in the colors of its color ramp, around a mean of 0.5 like the grey
        /// textures (the material's color gives the ground color), with half the contrast of the planet's; thin clouds
        /// see-through (alpha 0.25 to 0.9)
        /// </summary>
        private static Texture2D CloudTexture(Material map)
        {
            if (cloudTextures.TryGetValue(map, out Texture2D cached) && cached != null)
            {
                return cached;
            }
            const int half = 256;
            const int size = half * 2;
            // 512 x 512 texels of the 8192 x 4096 pattern, at the equator
            Color[] pattern = ReadTexture(map.GetTexture("_CloudPatternTexture"), half, half, new Vector2(0.0625f, 0.125f), new Vector2(0.3f, 0.4375f));
            Color[] ramp = ReadTexture(map.GetTexture("_CloudColorMap"), 4, 256);
            Color mean = Color.clear;
            foreach (Color texel in pattern)
            {
                mean += ramp[Mathf.Clamp(Mathf.RoundToInt(texel.r * 255f), 0, 255) * 4 + 1];
            }
            mean /= pattern.Length;
            Color[] seeThrough = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int sx = (x < half) ? x : size - 1 - x;
                    int sy = (y < half) ? y : size - 1 - y;
                    float value = pattern[sy * half + sx].r;
                    Color color = ramp[Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255) * 4 + 1];
                    Color relative = new Color(
                        Mathf.Clamp01(Mathf.Lerp(0.5f, 0.5f * color.r / Mathf.Max(mean.r, 0.01f), 0.5f)),
                        Mathf.Clamp01(Mathf.Lerp(0.5f, 0.5f * color.g / Mathf.Max(mean.g, 0.01f), 0.5f)),
                        Mathf.Clamp01(Mathf.Lerp(0.5f, 0.5f * color.b / Mathf.Max(mean.b, 0.01f), 0.5f)),
                        Mathf.Lerp(0.25f, 0.9f, Mathf.InverseLerp(0.3f, 0.7f, value)));
                    seeThrough[y * size + x] = relative;
                }
            }
            Texture2D texture = NewTexture(size, seeThrough);
            cloudTextures[map] = texture;
            return texture;
        }


        /// <summary>
        /// Grey metal plates (around 0.5, tinted by the material): brushed, with seams and rivets every 64 texels; a low
        /// alpha, as KSP's ground shader reads it as its shine
        /// </summary>
        private static Texture2D MetalTexture()
        {
            if (metalTexture != null)
            {
                return metalTexture;
            }
            const int size = 256;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float value = 0.5f + 0.08f * (Mathf.PerlinNoise(x * 0.015f, y * 0.9f) - 0.5f) + 0.04f * (Mathf.PerlinNoise(x * 0.11f + 7f, y * 0.11f + 3f) - 0.5f);
                    int px = x % 64;
                    int py = y % 64;
                    if (px < 2 || py < 2)
                    {
                        value *= 0.55f;
                    }
                    else if (px < 3 || py < 3)
                    {
                        value *= 1.15f;
                    }
                    if ((px == 6 || px == 58) && (py == 6 || py == 58))
                    {
                        value *= 0.6f;
                    }
                    pixels[y * size + x] = new Color(value, value, value, 0.1f);
                }
            }
            metalTexture = NewTexture(size, pixels);
            return metalTexture;
        }


        /// <summary>
        /// A texture in shades of grey (its brightness and alpha kept), kept for the game session
        /// </summary>
        private static Texture2D GreyscaleTexture(Texture source)
        {
            if (greyscaleTextures.TryGetValue(source, out Texture2D cached) && cached != null)
            {
                return cached;
            }
            int width = Mathf.Min(source.width, 1024);
            int height = Mathf.Min(source.height, 1024);
            Color[] pixels = ReadTexture(source, width, height);
            for (int i = 0; i < pixels.Length; i++)
            {
                float value = pixels[i].grayscale;
                pixels[i] = new Color(value, value, value, pixels[i].a);
            }
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
            texture.SetPixels(pixels);
            texture.wrapMode = source.wrapMode;
            texture.Apply(true);
            greyscaleTextures[source] = texture;
            return texture;
        }


        private static Texture2D NewTexture(int size, Color[] pixels)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.SetPixels(pixels);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.Apply(true);
            return texture;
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
