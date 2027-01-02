using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// The pictures of KK's buttons in KSP's filter bar, made from KSP's own. KSP has two pictures per button (on and off),
    /// and the frame, the background, the icon and its glow are all in them. So the icon is taken out of one of them and
    /// KK's is put in: the design is KSP's, also when a mod changes the pictures, and KSP's button switches between them.
    /// </summary>
    internal static class FilterButtonPictures
    {
        internal class Pair
        {
            internal Sprite on;
            internal Sprite off;
        }

        // the inside of the frame, as parts of the picture's width and height (from the bottom left)
        private static readonly Vector2 insideMin = new Vector2(0.125f, 0.125f);
        private static readonly Vector2 insideMax = new Vector2(0.875f, 0.845f);
        // part of the picture taken by the icon, like KSP's own icons
        private const float iconScale = 0.54f;
        // KSP's colors of an icon that is off, and of the glow around one that is on
        private static readonly Color32 offColor = new Color32(38, 41, 49, 255);
        private static readonly Color32 glowColor = new Color32(190, 230, 245, 255);
        private const float glowStrength = 0.75f;
        // the new pictures are at least this wide, so KK's icons are sharp with a large UI scale too
        private const int minWidth = 96;

        private static readonly Dictionary<string, Pair> pairs = new Dictionary<string, Pair>();
        private static Sprite source;
        private static Color32[] empty;
        private static int width;
        private static int height;


        /// <summary>
        /// The pictures for a button with this icon
        /// </summary>
        /// <param name="stockPicture">KSP's picture of a button that is off</param>
        internal static Pair Get(Sprite stockPicture, string iconName, Texture2D icon)
        {
            if (source != stockPicture || empty == null)
            {
                pairs.Clear();
                int scale = Mathf.Max(1, Mathf.CeilToInt(minWidth / stockPicture.rect.width));
                Color32[] picture = Read(stockPicture, scale, out width, out height);
                empty = WithoutIcon(picture, width, height);
                source = stockPicture;
            }
            if (!pairs.TryGetValue(iconName, out Pair pair) || pair.on == null || pair.off == null)
            {
                int size = Mathf.RoundToInt(Mathf.Min(width, height) * iconScale);
                Color32[] iconPixels = ReadScaled(icon, new Rect(0f, 0f, 1f, 1f), size, size);
                pair = new Pair
                {
                    on = ToSprite(WithIcon(empty, width, height, iconPixels, size, true), stockPicture),
                    off = ToSprite(WithIcon(empty, width, height, iconPixels, size, false), stockPicture)
                };
                pairs[iconName] = pair;
            }
            return pair;
        }


        /// <summary>
        /// The pixels of a sprite, enlarged by a whole number. It can be a part of a larger texture, without its empty rim.
        /// </summary>
        private static Color32[] Read(Sprite sprite, int scale, out int width, out int height)
        {
            width = Mathf.RoundToInt(sprite.rect.width) * scale;
            height = Mathf.RoundToInt(sprite.rect.height) * scale;
            Color32[] pixels = new Color32[width * height];

            Rect part = sprite.textureRect;
            Texture2D texture = sprite.texture;
            int partWidth = Mathf.RoundToInt(part.width) * scale;
            int partHeight = Mathf.RoundToInt(part.height) * scale;
            int left = Mathf.RoundToInt(sprite.textureRectOffset.x) * scale;
            int bottom = Mathf.RoundToInt(sprite.textureRectOffset.y) * scale;
            Rect uv = new Rect(part.x / texture.width, part.y / texture.height, part.width / texture.width, part.height / texture.height);
            Color32[] partPixels = ReadScaled(texture, uv, partWidth, partHeight);
            for (int y = Mathf.Max(0, -bottom); y < partHeight && y + bottom < height; y++)
            {
                for (int x = Mathf.Max(0, -left); x < partWidth && x + left < width; x++)
                {
                    pixels[(y + bottom) * width + x + left] = partPixels[y * partWidth + x];
                }
            }
            return pixels;
        }


        /// <summary>
        /// A part of a texture in the wanted size, also when KSP doesn't keep its pixels in memory
        /// </summary>
        private static Color32[] ReadScaled(Texture texture, Rect uv, int width, int height)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, target, uv.size, uv.position);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(copy);
            }
        }


        /// <summary>
        /// KSP's background is the same from left to right: each row inside the frame gets the color next to the frame
        /// </summary>
        internal static Color32[] WithoutIcon(Color32[] picture, int width, int height)
        {
            Color32[] result = (Color32[])picture.Clone();
            int left = Mathf.CeilToInt(insideMin.x * width);
            int right = Mathf.FloorToInt(insideMax.x * width);
            int clean = left + Mathf.RoundToInt(0.05f * width);
            for (int y = Mathf.CeilToInt(insideMin.y * height); y < Mathf.FloorToInt(insideMax.y * height); y++)
            {
                for (int x = clean; x < right; x++)
                {
                    result[y * width + x] = picture[y * width + clean];
                }
            }
            return result;
        }


        /// <summary>
        /// The empty button with an icon in its middle: white with a glow, or dark
        /// </summary>
        internal static Color32[] WithIcon(Color32[] button, int width, int height, Color32[] icon, int size, bool on)
        {
            Color32[] result = (Color32[])button.Clone();
            int left = Mathf.RoundToInt((insideMin.x + insideMax.x) / 2f * width - size / 2f);
            int bottom = Mathf.RoundToInt((insideMin.y + insideMax.y) / 2f * height - size / 2f);
            if (on)
            {
                float[] glow = new float[width * height];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        glow[(y + bottom) * width + x + left] = icon[y * size + x].a / 255f;
                    }
                }
                int radius = Mathf.Max(1, Mathf.RoundToInt(0.03f * width));
                for (int i = 0; i < 3; i++)
                {
                    glow = Blur(Blur(glow, width, height, radius, 1, width), width, height, radius, width, 1);
                }
                for (int y = Mathf.CeilToInt(insideMin.y * height); y < Mathf.FloorToInt(insideMax.y * height); y++)
                {
                    for (int x = Mathf.CeilToInt(insideMin.x * width); x < Mathf.FloorToInt(insideMax.x * width); x++)
                    {
                        int i = y * width + x;
                        result[i] = Mix(result[i], glowColor, glow[i] * glowStrength);
                    }
                }
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color32 color = icon[y * size + x];
                    float alpha = color.a / 255f;
                    if (!on)
                    {
                        color = new Color32((byte)(color.r * offColor.r / 255), (byte)(color.g * offColor.g / 255), (byte)(color.b * offColor.b / 255), 255);
                    }
                    int i = (y + bottom) * width + x + left;
                    result[i] = Mix(result[i], color, alpha);
                }
            }
            return result;
        }


        private static Color32 Mix(Color32 below, Color32 above, float amount)
        {
            Color32 mixed = Color32.Lerp(below, above, amount);
            mixed.a = below.a;
            return mixed;
        }


        /// <summary>
        /// The average of the neighbours in one direction (step: 1 in a row, width in a column; lineStep: to the next line)
        /// </summary>
        private static float[] Blur(float[] values, int width, int height, int radius, int step, int lineStep)
        {
            float[] result = new float[values.Length];
            int length = (step == 1) ? width : height;
            int lines = (step == 1) ? height : width;
            for (int line = 0; line < lines; line++)
            {
                for (int i = 0; i < length; i++)
                {
                    float sum = 0f;
                    for (int j = Mathf.Max(0, i - radius); j <= Mathf.Min(length - 1, i + radius); j++)
                    {
                        sum += values[line * lineStep + j * step];
                    }
                    result[line * lineStep + i * step] = sum / (2 * radius + 1);
                }
            }
            return result;
        }


        private static Sprite ToSprite(Color32[] pixels, Sprite stockPicture)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            float pixelsPerUnit = stockPicture.pixelsPerUnit * width / stockPicture.rect.width;
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
    }
}
