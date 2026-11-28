using KerbalKonstructs.Core;
using KerbalKonstructs.Utilities;
using UnityEngine;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// The icons of launch sites, tracking stations and recovery bases on the map and in the launch site lists.
    /// All icons are white with a dark outline and get their color when drawn: amber for open, grey for closed sites.
    /// Rocket pads and runways use KSP's own map icons (OrbitIcons_LaunchSite, OrbitIcons_Runway). They are copied from
    /// the game when it has loaded them (they belong to the flight / tracking station UI), as Squad's art can't be shipped
    /// with the mod. Until then KK's own rocket pad and runway icons are used. The SVG sources are in Docs/Icons/MapIcons.
    /// </summary>
    internal static class MapIconTextures
    {
        internal static readonly Color openColor = new Color(1f, 0.722f, 0.188f, 1f);       // amber #FFB830
        internal static readonly Color closedColor = new Color(0.745f, 0.745f, 0.745f, 0.85f);
        internal const float iconSize = 24f;

        private const string assetPath = "KerbalKonstructs/Assets/";
        private const string stockRocketPadName = "OrbitIcons_LaunchSite";
        private const string stockRunwayName = "OrbitIcons_Runway";

        private static Texture2D rocketPad, runway, helipad, waterLaunch, other, trackingStation, recoveryBase;
        private static Texture2D stockRocketPad, stockRunway;
        private static bool searchedStock = false;
        private static GameScenes searchedScene;

        internal static Texture RocketPad
        {
            get
            {
                FindStockIcons();
                return stockRocketPad ?? Load(ref rocketPad, "mapIconRocketPad");
            }
        }

        internal static Texture Runway
        {
            get
            {
                FindStockIcons();
                return stockRunway ?? Load(ref runway, "mapIconRunway");
            }
        }

        internal static Texture Helipad => Load(ref helipad, "mapIconHelipad");
        internal static Texture WaterLaunch => Load(ref waterLaunch, "mapIconWaterLaunch");
        internal static Texture Other => Load(ref other, "mapIconOther");
        internal static Texture TrackingStation => Load(ref trackingStation, "mapIconTrackingStation");
        internal static Texture RecoveryBase => Load(ref recoveryBase, "mapIconRecoveryBase");

        internal static Texture ForCategory(LaunchSiteCategory category)
        {
            switch (category)
            {
                case LaunchSiteCategory.RocketPad:
                    return RocketPad;
                case LaunchSiteCategory.Runway:
                    return Runway;
                case LaunchSiteCategory.Helipad:
                    return Helipad;
                case LaunchSiteCategory.Waterlaunch:
                    return WaterLaunch;
                default:
                    return Other;
            }
        }

        /// <summary>
        /// The icon of a launch site: its own icon (LaunchSiteIcon) or the one of its category
        /// </summary>
        internal static Texture ForLaunchSite(KKLaunchSite site)
        {
            return (site.icon != null) ? site.icon : ForCategory(site.sitecategory);
        }

        /// <summary>
        /// Draws an icon centered on a screen position (GUI coordinates) in the open or closed color and returns its rect.
        /// Own launch site icons (which have their own colors) are drawn untinted when open.
        /// </summary>
        internal static Rect Draw(Vector2 center, Texture icon, bool open, bool tint = true)
        {
            Rect rect = new Rect(center.x - iconSize / 2f, center.y - iconSize / 2f, iconSize, iconSize);
            Color oldColor = GUI.color;
            GUI.color = open ? (tint ? openColor : Color.white) : closedColor;
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true);
            GUI.color = oldColor;
            return rect;
        }

        /// <summary>
        /// Whether a site counts as open on the map: in sandbox games all sites can be used
        /// </summary>
        internal static bool IsOpen(bool isOpen)
        {
            return isOpen || !MiscUtils.isCareerGame();
        }

        private static Texture2D Load(ref Texture2D texture, string name)
        {
            if (texture == null)
            {
                texture = GameDatabase.Instance.GetTexture(assetPath + name, false);
            }
            return texture;
        }

        /// <summary>
        /// Looks for the stock icons once per scene, until both are found
        /// </summary>
        private static void FindStockIcons()
        {
            if (stockRocketPad != null && stockRunway != null)
            {
                return;
            }
            if (searchedStock && searchedScene == HighLogic.LoadedScene)
            {
                return;
            }
            searchedStock = true;
            searchedScene = HighLogic.LoadedScene;

            foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (stockRocketPad == null && sprite.name == stockRocketPadName)
                {
                    stockRocketPad = ConvertStockIcon(sprite);
                }
                else if (stockRunway == null && sprite.name == stockRunwayName)
                {
                    stockRunway = ConvertStockIcon(sprite);
                }
            }
        }

        /// <summary>
        /// Copies a stock map icon (grey with darker grey lines) out of its atlas and turns it into the style of KK's icons:
        /// a white fill, darker lines and a dark outline, so it can be colored when drawn.
        /// </summary>
        private static Texture2D ConvertStockIcon(Sprite sprite)
        {
            try
            {
                Rect source = sprite.textureRect;
                int width = Mathf.RoundToInt(source.width);
                int height = Mathf.RoundToInt(source.height);
                Texture2D atlas = sprite.texture;
                if (atlas == null || width <= 0 || height <= 0)
                {
                    return null;
                }

                // the atlas isn't readable: copy it through a render texture
                RenderTexture renderTexture = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                RenderTexture previous = RenderTexture.active;
                Graphics.Blit(atlas, renderTexture);
                RenderTexture.active = renderTexture;
                Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(Mathf.Round(source.x), Mathf.Round(source.y), width, height), 0, 0);
                copy.Apply();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(renderTexture);

                Color32[] pixels = copy.GetPixels32();
                Object.Destroy(copy);

                // the brightness range of the fill (the lines are about 104)
                int fillMin = 255, fillMax = 0;
                foreach (Color32 pixel in pixels)
                {
                    if (pixel.a > 250 && pixel.r > 125)
                    {
                        fillMin = Mathf.Min(fillMin, pixel.r);
                        fillMax = Mathf.Max(fillMax, pixel.r);
                    }
                }
                if (fillMin > fillMax)
                {
                    return null;
                }

                // lines become dark grey (72), the fill white (205 to 255), centered on a square with room for the outline
                const int halo = 3;
                int size = Mathf.Max(width, height) + 2 * (halo + 1);
                int offsetX = (size - width) / 2;
                int offsetY = (size - height) / 2;
                Color32[] icon = new Color32[size * size];
                byte[] alpha = new byte[size * size];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        Color32 pixel = pixels[y * width + x];
                        float value;
                        if (pixel.r <= 104)
                        {
                            value = 72f;
                        }
                        else if (pixel.r < fillMin)
                        {
                            value = 72f + (pixel.r - 104) * (205f - 72f) / (fillMin - 104);
                        }
                        else
                        {
                            value = 205f + (pixel.r - fillMin) * 50f / Mathf.Max(1, fillMax - fillMin);
                        }
                        byte grey = (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
                        int index = (y + offsetY) * size + x + offsetX;
                        icon[index] = new Color32(grey, grey, grey, pixel.a);
                        alpha[index] = pixel.a;
                    }
                }

                // the dark outline: the alpha grown by the halo radius, under the icon
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int maxAlpha = 0;
                        for (int dy = -halo; dy <= halo; dy++)
                        {
                            int sy = y + dy;
                            if (sy < 0 || sy >= size)
                            {
                                continue;
                            }
                            for (int dx = -halo; dx <= halo; dx++)
                            {
                                int sx = x + dx;
                                if (sx >= 0 && sx < size && alpha[sy * size + sx] > maxAlpha)
                                {
                                    maxAlpha = alpha[sy * size + sx];
                                }
                            }
                        }
                        int index = y * size + x;
                        float outlineAlpha = maxAlpha * 0.9f / 255f;
                        Color32 top = icon[index];
                        float topAlpha = top.a / 255f;
                        float outAlpha = topAlpha + outlineAlpha * (1f - topAlpha);
                        if (outAlpha <= 0f)
                        {
                            icon[index] = new Color32(0, 0, 0, 0);
                            continue;
                        }
                        float grey = (top.r * topAlpha + 28f * outlineAlpha * (1f - topAlpha)) / outAlpha;
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(grey), 0, 255);
                        icon[index] = new Color32(g, g, g, (byte)Mathf.RoundToInt(outAlpha * 255f));
                    }
                }

                Texture2D result = new Texture2D(size, size, TextureFormat.RGBA32, true);
                result.name = "KK_" + sprite.name;
                result.wrapMode = TextureWrapMode.Clamp;
                result.filterMode = FilterMode.Trilinear;
                result.SetPixels32(icon);
                result.Apply(true, false);
                result.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return result;
            }
            catch (System.Exception e)
            {
                Log.UserWarning("Could not copy the stock map icon " + sprite.name + ": " + e.Message);
                return null;
            }
        }
    }
}
