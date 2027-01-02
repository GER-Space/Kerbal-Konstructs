using KerbalKonstructs.Core;
using KSP.UI.Screens;
using KSP.UI.TooltipTypes;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// In the tracking station the map icon toolbar's buttons sit in KSP's own filter bar at the top instead of in their own
    /// window: while KK's "Launch Sites" tab is open (TrackingStationSiteList) they take the place of KSP's filter buttons,
    /// with the other tabs KSP's buttons are there. Each button is a copy of a KSP filter button (TrackingStationObjectButton)
    /// with its frame and a dark yellow inside, so it's clear the buttons belong to KK. The icon is white when the kind of
    /// site is shown and dark when hidden. The last button opens the slider for the opacity of icons behind a planet.
    /// </summary>
    internal class TrackingStationMapIconBar : MonoBehaviour
    {
        private static TrackingStationMapIconBar instance;

        private static readonly Color onColor = Color.white;
        private static readonly Color offColor = new Color(0.28f, 0.28f, 0.24f, 1f);
        // #9B9B4A, the same whether the button is on or off
        private static readonly Color backgroundColor = new Color32(0x9B, 0x9B, 0x4A, 0xFF);
        // part of the button's width and height taken by the icon, like KSP's own icons
        private const float iconScale = 0.52f;
        // the inside of the frame in KSP's button picture, as parts of the button's width and height
        private static readonly Vector2 insideMin = new Vector2(0.125f, 0.125f);
        private static readonly Vector2 insideMax = new Vector2(0.875f, 0.845f);

        private static Sprite backgroundSprite;

        private class BarButton
        {
            internal TrackingStationObjectButton button;
            internal Image icon;
            internal Func<bool> getValue;
            internal Action<bool> setValue;
            internal Func<bool> available;
        }

        private readonly List<BarButton> buttons = new List<BarButton>();
        private bool failed = false;
        private readonly List<GameObject> created = new List<GameObject>();
        // KSP's filter buttons. They are only made invisible, not switched off: KSP leaves the kinds of buttons that are
        // switched off out of its filter, so their vessels would disappear from the map.
        private readonly List<CanvasGroup> stockGroups = new List<CanvasGroup>();


        /// <summary>
        /// Tracking station entered (map view): add the buttons once the filter bar is set up
        /// </summary>
        internal static void Create()
        {
            if (HighLogic.LoadedScene != GameScenes.TRACKSTATION || instance != null)
            {
                return;
            }
            instance = new GameObject("KK_TrackingStationMapIconBar").AddComponent<TrackingStationMapIconBar>();
        }


        /// <summary>
        /// The bar is (being) set up: the toolbar window isn't needed
        /// </summary>
        internal static bool IsActive => instance != null && !instance.failed;


        /// <summary>
        /// Another tab of the side bar was opened: KK's buttons for the launch sites, KSP's for everything else
        /// </summary>
        internal static void OnTabChanged()
        {
            if (IsActive)
            {
                instance.ShowButtonsOfTab();
            }
        }


        /// <summary>
        /// The launch site tab could not be added, KK's buttons would never show: use the toolbar window as elsewhere
        /// </summary>
        internal static void OnNoTab()
        {
            if (!IsActive)
            {
                return;
            }
            instance.failed = true;
            instance.RemoveButtons();
            MapIconManager.OnMapEntered();
        }


        private void ShowButtonsOfTab()
        {
            bool showSites = TrackingStationSiteList.IsShown && buttons.Count > 0;
            foreach (BarButton barButton in buttons)
            {
                if (barButton.button != null)
                {
                    barButton.button.gameObject.SetActive(showSites);
                }
            }
            SetStockVisible(!showSites);
        }


        private void SetStockVisible(bool visible)
        {
            foreach (CanvasGroup group in stockGroups)
            {
                if (group != null)
                {
                    group.alpha = visible ? 1f : 0f;
                    group.blocksRaycasts = visible;
                }
            }
        }


        private void RemoveButtons()
        {
            SetStockVisible(true);
            foreach (GameObject item in created)
            {
                if (item != null)
                {
                    Destroy(item);
                }
            }
            created.Clear();
            buttons.Clear();
        }


        private IEnumerator Start()
        {
            // KSP sets up its filter buttons in its own Start
            for (int i = 0; i < 10 && (MapViewFiltering.Instance == null || MapViewFiltering.Instance.FilterButtons == null); i++)
            {
                yield return null;
            }
            yield return null;
            if (failed)
            {
                yield break;
            }
            try
            {
                AddButtons();
                Refresh();
                ShowButtonsOfTab();
                MapIconManager.OnFiltersChanged += Refresh;
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not add the map icon buttons to the tracking station: " + e.Message);
            }
            if (buttons.Count == 0)
            {
                // KSP's filter bar wasn't found: use the toolbar window as elsewhere
                failed = true;
                MapIconManager.OnMapEntered();
            }
        }


        private static Texture2D Icon(string name)
        {
            return GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/" + name, false);
        }


        private void AddButtons()
        {
            MapViewFiltering filtering = MapViewFiltering.Instance;
            if (filtering == null || filtering.FilterButtons == null)
            {
                return;
            }
            // the active stock buttons, left to right
            List<RectTransform> stock = new List<RectTransform>();
            foreach (MapViewFiltering.FilterButton filterButton in filtering.FilterButtons)
            {
                if (filterButton != null && filterButton.button != null && filterButton.button.gameObject.activeSelf)
                {
                    stock.Add((RectTransform)filterButton.button.transform);
                }
            }
            if (stock.Count < 2)
            {
                return;
            }
            stock.Sort((a, b) => a.position.x.CompareTo(b.position.x));
            RectTransform template = stock[stock.Count - 1];
            RectTransform container = template.parent as RectTransform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(container);

            // distance between stock buttons and the gap between KK's groups
            float pitch = Mathf.Abs(template.anchoredPosition.x - stock[stock.Count - 2].anchoredPosition.x);
            if (pitch < 1f)
            {
                pitch = template.rect.width + 4f;
            }
            float groupGap = pitch * 0.2f;
            // KK's buttons start where KSP's first one is
            float x = stock[0].anchoredPosition.x;

            KerbalKonstructs kk = KerbalKonstructs.instance;

            // open / closed only in career games
            Func<bool> career = () => CareerUtils.isCareerGame;
            AddButton(template, container, ref x, pitch, "mapIconOpenSites", "Open sites", () => kk.mapShowOpen, v => kk.mapShowOpen = v, career);
            AddButton(template, container, ref x, pitch, "mapIconClosedSites", "Closed sites", () => kk.mapShowClosed, v => kk.mapShowClosed = v, career);
            if (CareerUtils.isCareerGame)
            {
                x += groupGap;
            }
            AddButton(template, container, ref x, pitch, "mapIconTrackingStation", "Tracking stations", () => kk.mapShowGroundStation, v => kk.mapShowGroundStation = v, null);
            x += groupGap;
            AddButton(template, container, ref x, pitch, "mapIconRocketPad", "Rocket pads", () => kk.mapShowRocketbases, v => kk.mapShowRocketbases = v, null);
            AddButton(template, container, ref x, pitch, "mapIconRunway", "Runways", () => kk.mapShowRunways, v => kk.mapShowRunways = v, null);
            AddButton(template, container, ref x, pitch, "mapIconHelipad", "Helipads", () => kk.mapShowHelipads, v => kk.mapShowHelipads = v, null);
            AddButton(template, container, ref x, pitch, "mapIconWaterLaunch", "Water launch sites", () => kk.mapShowWaterLaunch, v => kk.mapShowWaterLaunch = v, null);
            AddButton(template, container, ref x, pitch, "mapIconOther", "Other launch sites", () => kk.mapShowOther, v => kk.mapShowOther = v, null);
            AddButton(template, container, ref x, pitch, "mapIconRecoveryBase", "Recovery bases", () => kk.mapShowRecovery, v => kk.mapShowRecovery = v, null);
            x += groupGap;
            AddButton(template, container, ref x, pitch, "mapIconOccludeFade", "Opacity of map icons behind a planet",
                () => MapIconManager.IsOpacitySliderOpen, v => MapIconManager.ToggleOpacitySlider(), null);

            // after the copies were made, so they don't have it
            foreach (RectTransform button in stock)
            {
                CanvasGroup group = button.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    group = button.gameObject.AddComponent<CanvasGroup>();
                }
                stockGroups.Add(group);
            }
        }


        private void AddButton(RectTransform template, RectTransform container, ref float x, float pitch, string iconName, string tooltip,
            Func<bool> getValue, Action<bool> setValue, Func<bool> available)
        {
            if (available != null && !available())
            {
                return;
            }
            Texture2D texture = Icon(iconName);
            if (texture == null)
            {
                return;
            }
            GameObject copy = Instantiate(template.gameObject, container, false);
            copy.name = "KK_" + iconName;
            created.Add(copy);
            // KSP's layout arranges only its own buttons, KK's lie over them
            LayoutElement layout = copy.GetComponent<LayoutElement>();
            if (layout == null)
            {
                layout = copy.AddComponent<LayoutElement>();
            }
            layout.ignoreLayout = true;
            RectTransform rect = (RectTransform)copy.transform;
            rect.anchoredPosition = new Vector2(x, template.anchoredPosition.y);
            x += pitch;

            TrackingStationObjectButton button = copy.GetComponent<TrackingStationObjectButton>();
            if (button.image == null)
            {
                Destroy(copy);
                return;
            }
            // KSP's button picture carries its frame and KSP's icon: the frame stays, the inside gets a dark yellow
            // background with KK's icon on top
            button.spriteTrue = button.spriteFalse;
            button.image.sprite = button.spriteFalse;

            GameObject insideObject = new GameObject("KK_Inside", typeof(RectTransform));
            RectTransform insideRect = (RectTransform)insideObject.transform;
            insideRect.SetParent(button.image.transform, false);
            insideRect.anchorMin = insideMin;
            insideRect.anchorMax = insideMax;
            insideRect.offsetMin = Vector2.zero;
            insideRect.offsetMax = Vector2.zero;
            Image inside = insideObject.AddComponent<Image>();
            inside.sprite = BackgroundSprite();
            inside.type = Image.Type.Sliced;
            inside.color = backgroundColor;
            inside.raycastTarget = false;

            GameObject iconObject = new GameObject("KK_Icon", typeof(RectTransform));
            RectTransform iconRect = (RectTransform)iconObject.transform;
            iconRect.SetParent(button.image.transform, false);
            float inset = (1f - iconScale) / 2f;
            iconRect.anchorMin = new Vector2(inset, inset);
            iconRect.anchorMax = new Vector2(1f - inset, 1f - inset);
            iconRect.offsetMin = Vector2.zero;
            iconRect.offsetMax = Vector2.zero;
            Image icon = iconObject.AddComponent<Image>();
            icon.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            // the copy doesn't keep KSP's filter listeners (added at runtime); right click (solo) does nothing here
            button.OnClickLeft.RemoveAllListeners();
            button.OnClickRight.RemoveAllListeners();
            button.ShowCount(false);
            button.SetState(getValue());

            TooltipController_Text tooltipController = copy.GetComponent<TooltipController_Text>();
            if (tooltipController != null)
            {
                tooltipController.SetText(tooltip);
            }

            BarButton barButton = new BarButton { button = button, icon = icon, getValue = getValue, setValue = setValue, available = available };
            button.OnClickLeft.AddListener(delegate { barButton.setValue(barButton.button.state); MapIconManager.FiltersChanged(); });
            buttons.Add(barButton);
        }


        /// <summary>
        /// Follows the settings (also when changed elsewhere: MapIconManager.OnFiltersChanged) and shows on / off like
        /// KSP: white or dark
        /// </summary>
        private void Refresh()
        {
            foreach (BarButton barButton in buttons)
            {
                if (barButton.button == null)
                {
                    continue;
                }
                bool value = barButton.getValue();
                if (barButton.button.state != value)
                {
                    barButton.button.SetState(value);
                }
                SetColor(barButton.icon, value ? onColor : offColor);
            }
        }


        private static void SetColor(Image image, Color color)
        {
            if (image != null && image.color != color)
            {
                image.color = color;
            }
        }


        /// <summary>
        /// White rounded square with a slightly darker rim, tinted yellow by the image color; 9-sliced so it fits any button size
        /// </summary>
        private static Sprite BackgroundSprite()
        {
            if (backgroundSprite != null)
            {
                return backgroundSprite;
            }
            const int size = 32;
            const float radius = 3f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // signed distance to the rounded square's edge (negative inside)
                    float qx = Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius);
                    float qy = Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius);
                    float distance = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                        + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float alpha = Mathf.Clamp01(0.5f - distance);
                    // a slightly darker rim; the inside shows the image color as it is
                    float edge = -distance;
                    float shade = edge < 1.5f ? 0.8f : 1f;
                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            Vector4 border = new Vector4(radius + 2f, radius + 2f, radius + 2f, radius + 2f);
            backgroundSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            return backgroundSprite;
        }


        private void OnDestroy()
        {
            MapIconManager.OnFiltersChanged -= Refresh;
            RemoveButtons();
            if (instance == this)
            {
                instance = null;
            }
        }
    }
}
