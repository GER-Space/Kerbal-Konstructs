using System;
using System.Collections.Generic;
using System.IO;
using KerbalKonstructs.Core;
using UnityEngine;

namespace KerbalKonstructs
{
    /// <summary>
    /// Normal maps for the ground textures of the grass shader (KK/Ground_Multi_NoUV) and the terrain shader's own
    /// texture. Their textures are KSP's built-in ones. A texture gets
    ///  - the normal map its texture preset names (KK_TexturePreset NormalMap: the one KSP's own materials use with it,
    ///    e.g. normal_002_grass for diffuse_003_grass), else
    ///  - its built-in companion, if KSP has one by an exact name (e.g. ksc_exterior_terrain_ground_normal), else
    ///  - a normal map baked from its brightness: a Sobel gradient at 1024x1024, wrapping around the edges (the
    ///    textures tile), kept in GameData/KerbalKonstructs/Cache/Normals (an own extension, so KSP's database doesn't
    ///    load them) and baked again only when the bake changes (bakeVersion).
    /// The maps are in the layout Unity's UnpackNormal reads (DXT5nm: x in alpha, y in green, red 1), with mip maps
    /// (no shimmer in the distance), compressed to DXT5. One per texture and game session.
    /// </summary>
    internal static class KKNormalMaps
    {
        // the bake: its size, the slope per brightness step and its version (part of the cache file names)
        private const int bakeSize = 1024;
        private const float bakeStrength = 4f;
        private const int bakeVersion = 1;
        private const string cacheExtension = ".kknormal";

        private static readonly string[] companionSuffixes = new string[] { "_normal", "_Normal", "_NRM", "_nrm", "_n" };

        private static readonly Dictionary<string, Texture2D> maps = new Dictionary<string, Texture2D>();

        private static string CacheFolder => Path.Combine(KSPUtil.ApplicationRootPath, "GameData/KerbalKonstructs/Cache/Normals");


        /// <summary>
        /// The normal map of a texture (its name as the grass module has it, e.g. BUILTIN:/terrain_grass00_new), or null
        /// for none (the shader then uses a flat one)
        /// </summary>
        internal static Texture2D Get(string textureName, Texture2D texture)
        {
            if (string.IsNullOrEmpty(textureName) || texture == null)
            {
                return null;
            }
            Texture2D map;
            if (maps.TryGetValue(textureName, out map))
            {
                return map;
            }
            try
            {
                map = PresetNormalMap(textureName);
                if (map == null)
                {
                    map = Companion(textureName);
                }
                if (map == null)
                {
                    map = LoadCached(textureName);
                }
                if (map == null)
                {
                    map = Bake(textureName, texture);
                }
            }
            catch (Exception e)
            {
                Log.UserWarning("No normal map for " + textureName + ": " + e.Message);
                map = null;
            }
            maps[textureName] = map;
            return map;
        }


        /// <summary>
        /// The normal map the texture's preset names (TexturePresets.NormalMapOf)
        /// </summary>
        private static Texture2D PresetNormalMap(string textureName)
        {
            string normalPath = TexturePresets.NormalMapOf(textureName);
            if (string.IsNullOrEmpty(normalPath))
            {
                return null;
            }
            Texture2D found = normalPath.StartsWith("BUILTIN:")
                ? KKGraphics.FindBuiltinTexture(normalPath.Replace("BUILTIN:/", "").Replace("BUILTIN:", ""))
                : KKGraphics.GetTexture(normalPath, true);
            if (found != null)
            {
                Log.Normal("Normal map of " + textureName + ": " + normalPath + " (texture preset)");
            }
            else
            {
                Log.UserWarning("Normal map " + normalPath + " of the texture preset " + textureName + " not found");
            }
            return found;
        }


        /// <summary>
        /// KSP's own normal map of a built-in texture: the same name with _normal, _NRM, ... (or _n for _d)
        /// </summary>
        private static Texture2D Companion(string textureName)
        {
            if (!textureName.StartsWith("BUILTIN:"))
            {
                return null;
            }
            string name = textureName.Replace("BUILTIN:/", "").Replace("BUILTIN:", "");
            foreach (string suffix in companionSuffixes)
            {
                Texture2D found = KKGraphics.FindBuiltinTexture(name + suffix);
                if (found != null)
                {
                    Log.Normal("Normal map of " + textureName + ": KSP's " + found.name);
                    return found;
                }
            }
            if (name.EndsWith("_d"))
            {
                Texture2D found = KKGraphics.FindBuiltinTexture(name.Substring(0, name.Length - 2) + "_n");
                if (found != null)
                {
                    Log.Normal("Normal map of " + textureName + ": KSP's " + found.name);
                    return found;
                }
            }
            return null;
        }


        private static string CacheFile(string textureName)
        {
            string name = textureName.Replace("BUILTIN:/", "").Replace("BUILTIN:", "");
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }
            name = name.Replace('/', '_').Replace('\\', '_').Replace(' ', '_');
            return Path.Combine(CacheFolder, name + "_v" + bakeVersion + cacheExtension);
        }


        private static Texture2D LoadCached(string textureName)
        {
            string file = CacheFile(textureName);
            if (!File.Exists(file))
            {
                return null;
            }
            Texture2D loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!loaded.LoadImage(File.ReadAllBytes(file)) || loaded.width != bakeSize || loaded.height != bakeSize)
                {
                    return null;
                }
                return Finish(textureName, loaded.GetPixels32());
            }
            finally
            {
                UnityEngine.Object.Destroy(loaded);
            }
        }


        /// <summary>
        /// Bakes a normal map from the texture's brightness and keeps it in the cache
        /// </summary>
        private static Texture2D Bake(string textureName, Texture2D texture)
        {
            DateTime start = DateTime.Now;
            Color32[] source = Readable(texture);
            int n = bakeSize;
            float[] height = new float[n * n];
            for (int i = 0; i < height.Length; i++)
            {
                Color32 c = source[i];
                height[i] = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f;
            }

            // Sobel gradient (rows go up: v), wrapping around the edges; normal = (-dh/du, -dh/dv, 1) * strength
            Color32[] pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                int down = ((y - 1 + n) % n) * n;
                int row = y * n;
                int up = ((y + 1) % n) * n;
                for (int x = 0; x < n; x++)
                {
                    int left = (x - 1 + n) % n;
                    int right = (x + 1) % n;
                    float gx = (height[down + right] + 2f * height[row + right] + height[up + right])
                        - (height[down + left] + 2f * height[row + left] + height[up + left]);
                    float gy = (height[up + left] + 2f * height[up + x] + height[up + right])
                        - (height[down + left] + 2f * height[down + x] + height[down + right]);
                    float nx = -gx / 8f * bakeStrength;
                    float ny = -gy / 8f * bakeStrength;
                    float length = Mathf.Sqrt(nx * nx + ny * ny + 1f);
                    nx /= length;
                    ny /= length;
                    // DXT5nm: x in alpha, y in green, red 1 (UnpackNormal: x = red * alpha)
                    byte bx = (byte)Mathf.Clamp(Mathf.RoundToInt((nx * 0.5f + 0.5f) * 255f), 0, 255);
                    byte by = (byte)Mathf.Clamp(Mathf.RoundToInt((ny * 0.5f + 0.5f) * 255f), 0, 255);
                    pixels[row + x] = new Color32(255, by, by, bx);
                }
            }

            try
            {
                Directory.CreateDirectory(CacheFolder);
                Texture2D png = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
                png.SetPixels32(pixels);
                png.Apply(false, false);
                File.WriteAllBytes(CacheFile(textureName), png.EncodeToPNG());
                UnityEngine.Object.Destroy(png);
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not cache the normal map of " + textureName + ": " + e.Message);
            }
            Log.Normal("Normal map of " + textureName + " baked in " + (DateTime.Now - start).TotalMilliseconds.ToString("F0") + " ms");
            return Finish(textureName, pixels);
        }


        /// <summary>
        /// The texture's pixels at the bake size (blitted, so compressed or unreadable textures work too)
        /// </summary>
        private static Color32[] Readable(Texture2D texture)
        {
            RenderTexture target = RenderTexture.GetTemporary(bakeSize, bakeSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = new Texture2D(bakeSize, bakeSize, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, bakeSize, bakeSize), 0, 0);
                copy.Apply(false, false);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(copy);
            }
        }


        /// <summary>
        /// The normal map from its pixels: with mip maps, compressed (DXT5), not readable
        /// </summary>
        private static Texture2D Finish(string textureName, Color32[] pixels)
        {
            Texture2D map = new Texture2D(bakeSize, bakeSize, TextureFormat.RGBA32, true, true);
            map.name = textureName.Replace("BUILTIN:/", "") + "_KKNormal";
            map.wrapMode = TextureWrapMode.Repeat;
            map.filterMode = FilterMode.Trilinear;
            map.anisoLevel = 4;
            map.SetPixels32(pixels);
            map.Apply(true, false);
            map.Compress(true);
            map.Apply(false, true);
            return map;
        }
    }
}
