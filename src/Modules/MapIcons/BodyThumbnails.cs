using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// Small pictures of planets for lists: the planet's scaled space mesh and material, rendered once with a camera of
    /// its own (lit from the upper left) into a texture that is kept for the game session.
    /// The pictures are also saved in GameData/KerbalKonstructs/Cache/BodyThumbnails (PNG data, named .thumb so KSP
    /// doesn't load them as textures). A file's name holds a
    /// fingerprint of the planet (radius, mesh, shader and textures), so a planet changed by a mod is rendered again and
    /// its old picture removed. Pictures of planets whose texture isn't loaded (e.g. by Kopernicus' on-demand loading)
    /// are not saved.
    /// Gas giants (KSP's "Terrain/Gas Giant" shader, Jool) are drawn from their cloud pattern and color ramp instead: the
    /// shader rendered with a camera of its own came out a flat disc, depending on when it was rendered even pink.
    /// </summary>
    internal static class BodyThumbnails
    {
        private const int size = 64;
        // a layer no KSP camera or light uses: only the thumbnail camera and light see the planet copy
        private const int layer = 31;

        private static readonly Dictionary<string, Texture2D> thumbnails = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();


        internal static Sprite Get(CelestialBody body)
        {
            if (body == null)
            {
                return null;
            }
            if (sprites.TryGetValue(body.name, out Sprite sprite) && sprite != null)
            {
                return sprite;
            }
            string fingerprint = Fingerprint(body, out bool complete);
            Texture2D texture = (fingerprint != null) ? Load(body, fingerprint) : null;
            if (texture == null)
            {
                texture = Render(body);
                if (texture != null && fingerprint != null && complete)
                {
                    Save(body, fingerprint, texture);
                }
            }
            if (texture == null)
            {
                return null;
            }
            thumbnails[body.name] = texture;
            sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            sprites[body.name] = sprite;
            return sprite;
        }


        private static Texture2D Render(CelestialBody body)
        {
            if (body.scaledBody == null)
            {
                return null;
            }
            MeshFilter meshFilter = body.scaledBody.GetComponent<MeshFilter>();
            MeshRenderer meshRenderer = body.scaledBody.GetComponent<MeshRenderer>();
            if (meshFilter == null || meshFilter.sharedMesh == null || meshRenderer == null || meshRenderer.sharedMaterial == null)
            {
                return null;
            }
            if (Core.EditorScenery.IsGasGiant(meshRenderer.sharedMaterial))
            {
                return DrawGasGiant(meshRenderer.sharedMaterial);
            }

            GameObject planet = null;
            GameObject cameraObject = null;
            GameObject lightObject = null;
            RenderTexture renderTexture = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                // a copy of only the planet's mesh (no atmosphere, clouds or rings)
                planet = new GameObject("KK_BodyThumbnail");
                planet.layer = layer;
                planet.transform.position = Vector3.zero;
                planet.transform.localScale = body.scaledBody.transform.lossyScale;
                planet.AddComponent<MeshFilter>().sharedMesh = meshFilter.sharedMesh;
                MeshRenderer renderer = planet.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = meshRenderer.sharedMaterials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                // light from the upper left, a little from the front
                Vector3 lightDirection = new Vector3(0.6f, -0.45f, 0.65f).normalized;
                lightObject = new GameObject("KK_BodyThumbnailLight");
                Light light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                light.cullingMask = 1 << layer;
                lightObject.transform.rotation = Quaternion.LookRotation(lightDirection);
                // KSP's planet shaders read the direction to the sun from the material (set by MaterialSetDirection)
                MaterialPropertyBlock properties = new MaterialPropertyBlock();
                properties.SetVector("_localLightDirection", -lightDirection);
                renderer.SetPropertyBlock(properties);

                Bounds bounds = renderer.bounds;
                float radius = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
                if (radius <= 0f)
                {
                    return null;
                }
                cameraObject = new GameObject("KK_BodyThumbnailCamera");
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = radius * 1.02f;
                camera.nearClipPlane = radius * 0.5f;
                camera.farClipPlane = radius * 4f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << layer;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                cameraObject.transform.position = bounds.center - Vector3.forward * radius * 2f;
                cameraObject.transform.rotation = Quaternion.LookRotation(Vector3.forward);

                renderTexture = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = renderTexture;
                camera.Render();
                camera.targetTexture = null;

                RenderTexture.active = renderTexture;
                Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
                texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                // the planet's shader may write any alpha: cut out the planet's disc
                Color[] pixels = texture.GetPixels();
                float center = size / 2f;
                float discRadius = center / 1.02f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x + 0.5f - center;
                        float dy = y + 0.5f - center;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        Color color = pixels[y * size + x];
                        color.a = Mathf.Clamp01(discRadius - distance + 0.5f);
                        pixels[y * size + x] = color;
                    }
                }
                texture.SetPixels(pixels);
                // kept readable: it is saved as PNG
                texture.Apply(false, false);
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
                if (renderTexture != null)
                {
                    RenderTexture.ReleaseTemporary(renderTexture);
                }
                if (planet != null)
                {
                    Object.DestroyImmediate(planet);
                }
                if (lightObject != null)
                {
                    Object.DestroyImmediate(lightObject);
                }
                if (cameraObject != null)
                {
                    Object.DestroyImmediate(cameraObject);
                }
            }
        }


        /// <summary>
        /// A gas giant's picture: its cloud pattern (a map of the planet, red channel) looked up in its color ramp, lit from
        /// the upper left like the rendered pictures, with the glow of its atmosphere (rim color ramp) at the edge
        /// </summary>
        private static Texture2D DrawGasGiant(Material material)
        {
            const int patternWidth = 256;
            const int patternHeight = 128;
            Color[] pattern = ReadTexture(material.GetTexture("_CloudPatternTexture"), patternWidth, patternHeight);
            Color[] ramp = ReadTexture(material.GetTexture("_CloudColorMap"), 4, 256);

            Color rimColor = Color.black;
            float rimPower = 2.5f;
            float rimBlend = 0f;
            Texture rimRamp = material.HasProperty("_rimColorRamp") ? material.GetTexture("_rimColorRamp") : null;
            if (rimRamp != null)
            {
                rimColor = ReadTexture(rimRamp, 64, 4)[64];
                rimPower = material.HasProperty("_rimPower") ? material.GetFloat("_rimPower") : rimPower;
                rimBlend = material.HasProperty("_rimBlend") ? Mathf.Clamp01(material.GetFloat("_rimBlend")) : 0.8f;
            }

            // the light of the rendered pictures: from the upper left, a little from the front (the camera looks along +z)
            Vector3 toLight = -new Vector3(0.6f, -0.45f, 0.65f).normalized;
            Color[] pixels = new Color[size * size];
            float center = size / 2f;
            float discRadius = center / 1.02f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - center) / discRadius;
                    float dy = (y + 0.5f - center) / discRadius;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((1f - distance) * discRadius + 0.5f);
                    if (alpha <= 0f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }
                    // the point of the sphere seen there (facing the camera: -z), its latitude and longitude
                    float scale = (distance > 1f) ? 1f / distance : 1f;
                    Vector3 normal = new Vector3(dx * scale, dy * scale, -Mathf.Sqrt(Mathf.Max(0f, 1f - distance * distance * scale * scale)));
                    float u = Mathf.Atan2(normal.z, normal.x) / (2f * Mathf.PI) + 0.5f;
                    float v = Mathf.Asin(Mathf.Clamp(normal.y, -1f, 1f)) / Mathf.PI + 0.5f;
                    int px = Mathf.Clamp((int)(u * patternWidth), 0, patternWidth - 1);
                    int py = Mathf.Clamp((int)(v * patternHeight), 0, patternHeight - 1);
                    float value = pattern[py * patternWidth + px].r;
                    Color color = ramp[Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255) * 4 + 1];

                    color *= 0.25f + 0.85f * Mathf.Max(0f, Vector3.Dot(normal, toLight));
                    float rim = Mathf.Pow(Mathf.Clamp01(1f + normal.z), rimPower) * rimBlend;
                    color = Color.Lerp(color, rimColor, rim);
                    color.a = alpha;
                    pixels[y * size + x] = color;
                }
            }
            Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.SetPixels(pixels);
            // kept readable: it is saved as PNG
            texture.Apply(false, false);
            return texture;
        }


        /// <summary>
        /// A texture's pixels at the given size (drawn into a render texture and read back: the texture may not be
        /// readable)
        /// </summary>
        private static Color[] ReadTexture(Texture texture, int width, int height)
        {
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            Texture2D read = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                read.Apply(false);
                return read.GetPixels();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(read);
            }
        }


        #region cache

        // PNG data, but not named .png: KSP would load every .png in GameData as a texture at startup
        private const string fileExtension = ".thumb";

        private static string CacheFolder => Path.Combine(KSPUtil.ApplicationRootPath, "GameData/KerbalKonstructs/Cache/BodyThumbnails");


        private static string FileName(CelestialBody body, string fingerprint)
        {
            return Path.Combine(CacheFolder, body.name + "_" + fingerprint + fileExtension);
        }


        /// <summary>
        /// What the picture depends on; complete is false when the planet's textures aren't loaded
        /// </summary>
        private static string Fingerprint(CelestialBody body, out bool complete)
        {
            complete = false;
            if (body.scaledBody == null)
            {
                return null;
            }
            MeshFilter meshFilter = body.scaledBody.GetComponent<MeshFilter>();
            MeshRenderer meshRenderer = body.scaledBody.GetComponent<MeshRenderer>();
            if (meshFilter == null || meshFilter.sharedMesh == null || meshRenderer == null || meshRenderer.sharedMaterial == null)
            {
                return null;
            }
            Material material = meshRenderer.sharedMaterial;
            StringBuilder key = new StringBuilder();
            key.Append(size).Append('|').Append(body.Radius.ToString("R")).Append('|');
            key.Append(meshFilter.sharedMesh.name).Append('|').Append(meshFilter.sharedMesh.vertexCount).Append('|');
            key.Append(material.shader.name);
            bool hasMainTexture = false;
            // a gas giant: its pattern and color ramp (only then in the key: the other planets keep their cached pictures)
            bool gasGiant = Core.EditorScenery.IsGasGiant(material);
            string[] properties = gasGiant ? new[] { "_CloudPatternTexture", "_CloudColorMap", "_rimColorRamp" } : new[] { "_MainTex", "_BumpMap", "_rimColorRamp" };
            foreach (string property in properties)
            {
                Texture texture = material.HasProperty(property) ? material.GetTexture(property) : null;
                key.Append('|').Append(property).Append('=');
                if (texture != null)
                {
                    key.Append(texture.name).Append(':').Append(texture.width).Append('x').Append(texture.height);
                    hasMainTexture |= property == "_MainTex" || property == "_CloudPatternTexture";
                }
            }
            complete = hasMainTexture;
            return Hash(key.ToString());
        }


        /// <summary>
        /// FNV-1a, 64 bit, as hex: short and stable between game starts (unlike string.GetHashCode)
        /// </summary>
        private static string Hash(string text)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in text)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            return hash.ToString("x16");
        }


        private static Texture2D Load(CelestialBody body, string fingerprint)
        {
            string file = FileName(body, fingerprint);
            if (!File.Exists(file))
            {
                return null;
            }
            try
            {
                Texture2D texture = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                if (texture.LoadImage(File.ReadAllBytes(file)) && texture.width == size && texture.height == size)
                {
                    return texture;
                }
                Object.Destroy(texture);
            }
            catch (Exception e)
            {
                Log.Normal("Could not read the cached picture of " + body.name + ": " + e.Message);
            }
            return null;
        }


        /// <summary>
        /// Saves the picture and removes older pictures of the same planet
        /// </summary>
        private static void Save(CelestialBody body, string fingerprint, Texture2D texture)
        {
            try
            {
                Directory.CreateDirectory(CacheFolder);
                string file = FileName(body, fingerprint);
                foreach (string old in Directory.GetFiles(CacheFolder, body.name + "_*" + fileExtension))
                {
                    // only this planet's files: the rest of the name is the fingerprint
                    string rest = Path.GetFileNameWithoutExtension(old).Substring(body.name.Length + 1);
                    if (rest.Length == 16 && Path.GetFullPath(old) != Path.GetFullPath(file))
                    {
                        File.Delete(old);
                    }
                }
                File.WriteAllBytes(file, texture.EncodeToPNG());
            }
            catch (Exception e)
            {
                Log.Normal("Could not save the picture of " + body.name + ": " + e.Message);
            }
        }

        #endregion
    }
}
