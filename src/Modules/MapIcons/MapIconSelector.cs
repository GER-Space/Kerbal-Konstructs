using KerbalKonstructs.Core;
using KerbalKonstructs.Modules;
using KerbalKonstructs.UI;
using KerbalKonstructs.UI2;
using KerbalKonstructs.Utilities;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.UI
{
    /// <summary>
    /// The window that opens when a site icon on the map is clicked, styled like KSP's part action window: an orange title
    /// bar with the site's name and a close button, a light body with the site's description and action rows (a small cyan
    /// button with its label).
    /// - Status (open / closed) and "Open base manager" only in career games
    /// - "Set as launch site" for launch sites that are open, or in games that aren't career games
    /// - "Create waypoint" on the map
    /// - in the editors (opened from the launch site selector, SiteListPanel) "Set as default" for this editor
    /// KSP's own site icons open it too: those that belong to a KK launch site like KK's icons, the others (e.g. the KSC)
    /// with their name and "Create waypoint".
    /// Like the part action window, a grey line runs from the window to the site's icon on the map (KKSiteLine).
    /// </summary>
    internal static class MapIconSelector
    {
        internal static KKLaunchSite selectedSite;
        internal static StaticInstance staticInstance;
        internal static bool useLaunchSite;
        // a stock site icon that doesn't belong to a KK launch site
        private static FinePrint.Waypoint stockSite;

        private static PopupDialog dialog;
        private const string windowName = "KKSiteWindow";
        private const float windowWidth = 250f;
        private const float previewSize = 200f;
        private const float buttonWidth = 34f;
        private const float buttonHeight = 13f;
        // longer descriptions scroll
        private const int maxPlainDescription = 280;

        // the colors of KSP's part action window
        private static readonly Color headerColor = new Color(0.86f, 0.53f, 0.11f, 1f);
        private static readonly Color bodyColor = new Color(0.80f, 0.82f, 0.85f, 0.97f);
        private static readonly Color textColor = new Color(0.07f, 0.07f, 0.07f, 1f);
        private static readonly Color buttonColor = new Color(0.22f, 0.74f, 0.86f, 1f);

        private static UIStyle titleStyle, textStyle, boldTextStyle, closeStyle;
        private static Sprite buttonSprite;

        // created items that get their look after the window is spawned
        private static DialogGUIBase header;
        private static DialogGUIBase bodyLayout;
        private static DialogGUIButton closeButton;
        private const float closeButtonSize = 18f;
        private static readonly List<DialogGUIButton> actionButtons = new List<DialogGUIButton>();


        #region open / close

        internal static void Open()
        {
            stockSite = null;
            Spawn(PositionNextToMouse());
        }


        /// <summary>
        /// Opens the window right of the screen's center, where the map camera shows the site after it was focused on it
        /// (from the tracking station's launch site list): the window's left edge 7.5% of the screen width right of the
        /// center
        /// </summary>
        internal static void OpenRightOfCenter()
        {
            stockSite = null;
            Spawn(PositionRightOfCenter());
        }


        /// <summary>
        /// Opens the window for a launch site with its left edge at leftX (pixels from the screen's left edge), at the
        /// screen's middle height (the editors' launch site selector)
        /// </summary>
        internal static void OpenLaunchSiteAt(KKLaunchSite site, float leftX)
        {
            Close();
            selectedSite = site;
            useLaunchSite = true;
            float x = (leftX + windowWidth / 2f) / Screen.width;
            Spawn(new Vector2(Mathf.Clamp(x, 0.1f, 0.9f), 0.5f));
        }


        /// <summary>
        /// A stock site icon without a KK launch site (e.g. the KSC)
        /// </summary>
        internal static void OpenStockSite(FinePrint.Waypoint wayPoint)
        {
            if (wayPoint == null)
            {
                return;
            }
            Close();
            stockSite = wayPoint;
            Spawn(PositionNextToMouse());
        }


        internal static void Close()
        {
            if (dialog != null)
            {
                WindowManager2.SavePosition(dialog);
                dialog.Dismiss();
            }
            dialog = null;
            selectedSite = null;
            staticInstance = null;
            stockSite = null;
        }

        #endregion


        #region content

        private static bool Career => CareerUtils.isCareerGame;

        private static bool InEditor => HighLogic.LoadedScene == GameScenes.EDITOR;


        private static string Title()
        {
            if (stockSite != null)
            {
                return stockSite.name;
            }
            if (useLaunchSite)
            {
                switch (selectedSite.LaunchSiteName)
                {
                    case "LaunchPad":
                        return "KSC LaunchPad";
                    case "Runway":
                        return "KSC Runway";
                    default:
                        return selectedSite.LaunchSiteName;
                }
            }
            KKFacility facility = staticInstance.GetFacility(KKFacilityType.RecoveryBase);
            return (facility != null) ? facility.FacilityName : staticInstance.model.title;
        }


        private static string Description()
        {
            if (stockSite != null)
            {
                return "";
            }
            if (useLaunchSite)
            {
                return selectedSite.LaunchSiteDescription ?? "";
            }
            return staticInstance.model.description ?? "";
        }


        private static string OpenCloseState()
        {
            if (useLaunchSite)
            {
                return selectedSite.OpenCloseState;
            }
            KKFacility facility = staticInstance.GetFacility(KKFacilityType.RecoveryBase);
            return (facility != null) ? facility.OpenCloseState : "";
        }


        private static List<DialogGUIBase> CreateContent()
        {
            CreateStyles();
            actionButtons.Clear();
            List<DialogGUIBase> content = new List<DialogGUIBase>();

            // title bar: the name, then the close button at the right (fixed size, the space between takes the rest)
            closeButton = new DialogGUIButton("X", Close, closeButtonSize, closeButtonSize, false, closeStyle);
            header = new DialogGUIHorizontalLayout(true, false, 4f, new RectOffset(6, 4, 3, 3), TextAnchor.MiddleLeft,
                new DialogGUILabel(Title(), titleStyle, false, false),
                new DialogGUIFlexibleSpace(),
                closeButton);
            content.Add(header);

            List<DialogGUIBase> body = new List<DialogGUIBase>();
            if (stockSite == null)
            {
                // the site's logo or preview (not the "no preview" image)
                if (useLaunchSite && selectedSite.hasDefaultLogo && !selectedSite.hasCachedPreview)
                {
                    SitePreview.LoadCached(selectedSite);
                }
                if (useLaunchSite && selectedSite.logo != null && (!selectedSite.hasDefaultLogo || selectedSite.hasCachedPreview))
                {
                    body.Add(new DialogGUIHorizontalLayout(true, false, 0f, new RectOffset(), TextAnchor.MiddleCenter,
                        new DialogGUIFlexibleSpace(),
                        new DialogGUIImage(new Vector2(previewSize, previewSize), Vector2.zero, Color.white, selectedSite.logo),
                        new DialogGUIFlexibleSpace()));
                }
                if (Career)
                {
                    body.Add(new DialogGUILabel(delegate { return "Status: " + OpenCloseState(); }, boldTextStyle, true, false));
                }
                string description = Description();
                if (description.Length > 0)
                {
                    body.Add(DescriptionBlock(description));
                }

                // launch sites can be used when open, or always outside career games
                // inactive while the site already is the active launch site
                if (useLaunchSite && (!Career || selectedSite.isOpen))
                {
                    KKLaunchSite site = selectedSite;
                    body.Add(ActionRow(delegate { return IsActiveLaunchSite(site) ? "Active launch site" : "Set as launch site"; },
                        SetAsLaunchSite, delegate { return !IsActiveLaunchSite(site); }));
                    if (InEditor)
                    {
                        body.Add(ActionRow(delegate { return IsDefaultLaunchSite(site) ? "Default launch site of the " + EditorName() : "Set as default of the " + EditorName(); },
                            SetAsDefaultLaunchSite, delegate { return !IsDefaultLaunchSite(site); }));
                    }
                }
            }
            if (useLaunchSite && stockSite == null && HighLogic.LoadedScene == GameScenes.FLIGHT)
            {
                KKLaunchSite site = selectedSite;
                body.Add(ActionRow(delegate { return NavGuidanceSystem.Target == site ? "Navigation target" : "Navigate here"; },
                    delegate { NavGuidanceSystem.NavigateTo(site); }, delegate { return NavGuidanceSystem.Target != site; }));
            }
            if (!InEditor)
            {
                body.Add(ActionRow("Create waypoint", CreateWayPoint));
            }
            if (stockSite == null && Career)
            {
                body.Add(ActionRow("Open base manager", OpenBaseManager));
            }

            bodyLayout = new DialogGUIVerticalLayout(true, false, 4f, new RectOffset(8, 8, 4, 6), TextAnchor.UpperLeft, body.ToArray());
            content.Add(bodyLayout);
            return content;
        }


        private static DialogGUIBase DescriptionBlock(string description)
        {
            List<DialogGUIBase> list = new List<DialogGUIBase>
            {
                new DialogGUIContentSizer(ContentSizeFitter.FitMode.Unconstrained, ContentSizeFitter.FitMode.PreferredSize, true),
                new DialogGUILabel(description, textStyle, true, false)
            };
            if (description.Length <= maxPlainDescription)
            {
                return new DialogGUIVerticalLayout(true, false, 0f, new RectOffset(), TextAnchor.UpperLeft, list.ToArray());
            }
            DialogGUIVerticalLayout layout = new DialogGUIVerticalLayout(10, 100, 0f, new RectOffset(0, 16, 0, 0), TextAnchor.UpperLeft, list.ToArray());
            return new DialogGUIScrollList(new Vector2(windowWidth - 20f, 110f), false, true, layout);
        }


        /// <summary>
        /// A part action window row: a small cyan button and its label
        /// </summary>
        private static DialogGUIBase ActionRow(string text, Callback action)
        {
            return ActionRow(delegate { return text; }, action, null);
        }


        /// <summary>
        /// A row whose label can change and whose button is only active while interactable() is true
        /// </summary>
        private static DialogGUIBase ActionRow(Func<string> text, Callback action, Func<bool> interactable)
        {
            DialogGUIButton button = new DialogGUIButton("", action, buttonWidth, buttonHeight, false);
            if (interactable != null)
            {
                button.OptionInteractableCondition = interactable;
            }
            actionButtons.Add(button);
            return new DialogGUIHorizontalLayout(false, false, 6f, new RectOffset(), TextAnchor.MiddleLeft,
                button, new DialogGUILabel(text, textStyle, true, false));
        }


        private static bool IsActiveLaunchSite(KKLaunchSite site)
        {
            return site != null && LaunchSiteManager.getCurrentLaunchSite() == site.LaunchSiteName;
        }


        private static bool IsDefaultLaunchSite(KKLaunchSite site)
        {
            return site != null && SiteListPanel.EditorDefaultSite() == site.LaunchSiteName;
        }


        private static string EditorName()
        {
            return (EditorDriver.editorFacility == EditorFacility.SPH) ? "SPH" : "VAB";
        }


        /// <param name="position">the window's center, as a part of the screen size</param>
        private static void Spawn(Vector2 position)
        {
            if (dialog != null)
            {
                dialog.Dismiss();
                dialog = null;
            }
            if (stockSite == null && ((useLaunchSite && selectedSite == null) || (!useLaunchSite && staticInstance == null)))
            {
                return;
            }

            List<DialogGUIBase> content = CreateContent();
            Rect windowRect = new Rect(position, new Vector2(windowWidth, 60f));
            MultiOptionDialog options = new MultiOptionDialog(windowName, null, Title(), null, windowRect, content.ToArray());
            dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), options, false, null, false);
            KKWindowDrag.Attach(dialog);
            ApplyLook();

            // the line to the site's icon on the map (the editors have no map)
            if (!InEditor)
            {
                KKSiteLine line = dialog.gameObject.AddComponent<KKSiteLine>();
                line.worldPosition = SiteWorldPosition();
            }
        }


        /// <summary>
        /// Where the site is, for the line to its icon
        /// </summary>
        private static Func<Vector3d> SiteWorldPosition()
        {
            if (stockSite != null)
            {
                FinePrint.Waypoint wayPoint = stockSite;
                CelestialBody body = FlightGlobals.GetBodyByName(wayPoint.celestialName);
                if (body == null)
                {
                    return null;
                }
                return delegate { return body.GetWorldSurfacePosition(wayPoint.latitude, wayPoint.longitude, wayPoint.altitude); };
            }
            StaticInstance instance = useLaunchSite ? selectedSite.staticInstance : staticInstance;
            if (instance == null || instance.CelestialBody == null)
            {
                return null;
            }
            return delegate { return instance.CelestialBody.GetWorldSurfacePosition(instance.RefLatitude, instance.RefLongitude, instance.RadiusOffset); };
        }


        /// <summary>
        /// Right of the mouse (the window opens on a click on a map icon, outside OnGUI)
        /// </summary>
        private static Vector2 PositionNextToMouse()
        {
            Vector3 mouse = Input.mousePosition;
            float x = (mouse.x + windowWidth / 2f + 30f) / Screen.width;
            float y = mouse.y / Screen.height;
            return new Vector2(Mathf.Clamp(x, 0.1f, 0.9f), Mathf.Clamp(y, 0.15f, 0.85f));
        }


        private static Vector2 PositionRightOfCenter()
        {
            float x = 0.5f + 0.075f + (windowWidth / 2f) / Screen.width;
            return new Vector2(Mathf.Clamp(x, 0.1f, 0.9f), 0.5f);
        }

        #endregion


        #region look

        private static UIStyle LabelStyle(Color color, int fontSize, FontStyle fontStyle)
        {
            UIStyle style = new UIStyle
            {
                normal = new UIStyleState { textColor = color },
                active = new UIStyleState { textColor = color },
                highlight = new UIStyleState { textColor = color },
                disabled = new UIStyleState { textColor = color },
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true,
                richText = true
            };
            return style;
        }


        private static void CreateStyles()
        {
            if (titleStyle != null)
            {
                return;
            }
            titleStyle = LabelStyle(Color.white, 13, FontStyle.Bold);
            textStyle = LabelStyle(textColor, 12, FontStyle.Normal);
            boldTextStyle = LabelStyle(textColor, 12, FontStyle.Bold);
            closeStyle = LabelStyle(Color.white, 13, FontStyle.Bold);
            closeStyle.alignment = TextAnchor.MiddleCenter;
            closeStyle.wordWrap = false;
            buttonSprite = CreatePillSprite();
        }


        /// <summary>
        /// A white rounded bar (sliced), tinted cyan by the buttons
        /// </summary>
        private static Sprite CreatePillSprite()
        {
            const int width = 32, height = 16, radius = 7;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // distance outside the rounded rectangle, anti-aliased over one pixel
                    float cx = Mathf.Clamp(x + 0.5f, radius, width - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, height - radius);
                    float distance = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy)) - radius;
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - distance) * 255f);
                    // a little lighter at the top, like KSP's buttons
                    byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(215f, 255f, (float)y / (height - 1)));
                    pixels[y * width + x] = new Color32(shade, shade, shade, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        }


        /// <summary>
        /// After the window is spawned: light body, no stock title, orange title bar, cyan buttons
        /// </summary>
        private static void ApplyLook()
        {
            if (dialog == null)
            {
                return;
            }
            GameObject title = dialog.gameObject.GetChild("Title");
            if (title != null)
            {
                title.SetActive(false);
            }
            Image window = dialog.gameObject.GetComponent<Image>();
            if (window != null)
            {
                window.sprite = null;
                window.color = bodyColor;
            }

            // the title bar and the body get their own backgrounds, so they look right whatever the window frame does
            SetBackground(header, headerColor);
            SetBackground(bodyLayout, bodyColor);
            if (header != null && header.uiItem != null)
            {
                // only the space between the name and the close button grows, not the button
                HorizontalLayoutGroup headerGroup = header.uiItem.GetComponent<HorizontalLayoutGroup>();
                if (headerGroup != null)
                {
                    headerGroup.childForceExpandWidth = false;
                    headerGroup.childControlWidth = true;
                }
            }
            FixCloseButton();

            foreach (DialogGUIButton actionButton in actionButtons)
            {
                if (actionButton.uiItem == null)
                {
                    continue;
                }
                Button button = actionButton.uiItem.GetComponent<Button>();
                Image image = (button != null && button.image != null) ? button.image : actionButton.uiItem.GetComponent<Image>();
                if (image != null)
                {
                    image.sprite = buttonSprite;
                    image.type = Image.Type.Sliced;
                    image.color = Color.white;
                }
                if (button != null)
                {
                    button.transition = Selectable.Transition.ColorTint;
                    ColorBlock colors = button.colors;
                    colors.normalColor = buttonColor;
                    colors.highlightedColor = Color.Lerp(buttonColor, Color.white, 0.35f);
                    colors.pressedColor = Color.Lerp(buttonColor, Color.black, 0.3f);
                    colors.selectedColor = buttonColor;
                    colors.disabledColor = new Color(0.55f, 0.6f, 0.62f, 1f);
                    colors.colorMultiplier = 1f;
                    button.colors = colors;
                }
                TMPro.TextMeshProUGUI text = actionButton.uiItem.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                if (text != null)
                {
                    text.text = "";
                }
            }
        }


        /// <summary>
        /// The close button keeps its size and shows only a white X on the orange title bar (lighter while hovered)
        /// </summary>
        private static void FixCloseButton()
        {
            if (closeButton == null || closeButton.uiItem == null)
            {
                return;
            }
            LayoutElement layout = closeButton.uiItem.GetComponent<LayoutElement>() ?? closeButton.uiItem.AddComponent<LayoutElement>();
            layout.minWidth = layout.preferredWidth = closeButtonSize;
            layout.minHeight = layout.preferredHeight = closeButtonSize;
            layout.flexibleWidth = 0f;
            layout.flexibleHeight = 0f;

            Button button = closeButton.uiItem.GetComponent<Button>();
            Image image = (button != null && button.image != null) ? button.image : closeButton.uiItem.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = buttonSprite;
                image.type = Image.Type.Sliced;
                image.color = Color.white;
            }
            if (button != null)
            {
                button.transition = Selectable.Transition.ColorTint;
                ColorBlock colors = button.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0f);
                colors.highlightedColor = new Color(1f, 1f, 1f, 0.3f);
                colors.pressedColor = new Color(0f, 0f, 0f, 0.25f);
                colors.selectedColor = new Color(1f, 1f, 1f, 0f);
                colors.colorMultiplier = 1f;
                button.colors = colors;
            }
        }


        private static void SetBackground(DialogGUIBase item, Color color)
        {
            if (item == null || item.uiItem == null)
            {
                return;
            }
            Image image = item.uiItem.GetComponent<Image>() ?? item.uiItem.AddComponent<Image>();
            image.sprite = null;
            image.color = color;
            image.raycastTarget = false;
        }

        #endregion


        #region actions

        private static void SetAsLaunchSite()
        {
            if (selectedSite == null)
            {
                return;
            }
            LaunchSiteManager.setLaunchSite(selectedSite);
            MiscUtils.HUDMessage(Title() + " has been set as the launch site", 10, 0);
        }


        /// <summary>
        /// The editor's default launch site (KK uses it when the active one isn't valid in this editor)
        /// </summary>
        private static void SetAsDefaultLaunchSite()
        {
            if (selectedSite == null)
            {
                return;
            }
            if (EditorDriver.editorFacility == EditorFacility.SPH)
            {
                KerbalKonstructs.instance.defaultSPHlaunchsite = selectedSite.LaunchSiteName;
            }
            else
            {
                KerbalKonstructs.instance.defaultVABlaunchsite = selectedSite.LaunchSiteName;
            }
            LaunchSiteManager.LaunchSitesChanged();
            MiscUtils.HUDMessage(Title() + " has been set as the default launch site of the " + EditorName(), 10, 0);
        }


        internal static void CreateWayPoint()
        {
            if (stockSite != null)
            {
                CreateWPForStockSite(stockSite);
                return;
            }
            if (useLaunchSite && selectedSite != null)
            {
                CreateWPForLaunchSite(selectedSite);
            }
            if (!useLaunchSite && staticInstance != null)
            {
                CreateWPForBase(staticInstance);
            }
        }


        internal static void CreateWPForLaunchSite(KKLaunchSite site)
        {
            FinePrint.Waypoint lsWP = new FinePrint.Waypoint();

            lsWP.altitude = 0;
            lsWP.height = 20f;
            lsWP.isOnSurface = true;
            lsWP.latitude = site.staticInstance.RefLatitude;
            lsWP.longitude = site.staticInstance.RefLongitude;
            lsWP.name = site.LaunchSiteName;
            lsWP.celestialName = site.body.name;
            lsWP.isNavigatable = true;

            lsWP.navigationId = Guid.NewGuid();
            lsWP.enableMarker = true;
            lsWP.fadeRange = site.body.Radius;
            lsWP.seed = site.LaunchSiteName.GetHashCode();
            lsWP.isCustom = true;

            switch (site.sitecategory)
            {
                case LaunchSiteCategory.RocketPad:
                    lsWP.id = "Squad/PartList/SimpleIcons/R&D_node_icon_heavierrocketry";
                    break;
                case LaunchSiteCategory.Runway:
                    lsWP.id = "Squad/PartList/SimpleIcons/RDicon_aerospaceTech2";
                    break;
                case LaunchSiteCategory.Helipad:
                    lsWP.id = "Squad/PartList/SimpleIcons/R&D_node_icon_landing";
                    break;
                default:
                    lsWP.id = "custom";
                    break;
            }

            FinePrint.WaypointManager.AddWaypoint(lsWP);
            site.wayPoint = lsWP;
        }


        internal static void CreateWPForBase(StaticInstance instance)
        {
            FinePrint.Waypoint lsWP = new FinePrint.Waypoint();
            lsWP.altitude = 0;
            lsWP.height = 20f;
            lsWP.isOnSurface = true;
            lsWP.latitude = instance.RefLatitude;
            lsWP.longitude = instance.RefLongitude;
            lsWP.name = instance.GetFacility(KKFacilityType.RecoveryBase).FacilityName;
            lsWP.celestialName = instance.CelestialBody.name;
            lsWP.isNavigatable = true;

            lsWP.navigationId = Guid.NewGuid();
            lsWP.enableMarker = true;
            lsWP.fadeRange = instance.CelestialBody.Radius;
            lsWP.seed = lsWP.name.GetHashCode();
            lsWP.isCustom = true;

            lsWP.id = "Squad/PartList/SimpleIcons/R&D_node_icon_heavierrocketry";

            FinePrint.WaypointManager.AddWaypoint(lsWP);
        }


        /// <summary>
        /// A custom (navigable) waypoint at a stock site, from the site's own waypoint
        /// </summary>
        private static void CreateWPForStockSite(FinePrint.Waypoint site)
        {
            CelestialBody body = FlightGlobals.GetBodyByName(site.celestialName);
            FinePrint.Waypoint wayPoint = new FinePrint.Waypoint
            {
                altitude = 0,
                height = 20f,
                isOnSurface = true,
                latitude = site.latitude,
                longitude = site.longitude,
                name = site.name,
                celestialName = site.celestialName,
                isNavigatable = true,
                navigationId = Guid.NewGuid(),
                enableMarker = true,
                fadeRange = (body != null) ? body.Radius : 600000,
                seed = site.name.GetHashCode(),
                isCustom = true,
                id = "custom"
            };
            FinePrint.WaypointManager.AddWaypoint(wayPoint);
        }


        internal static void OpenBaseManager()
        {
            if (useLaunchSite)
            {
                UI2.BaseManager.selectedSite = selectedSite;
                UI2.BaseManager.Open();
            }
            else
            {
                FacilityManager.selectedInstance = staticInstance;
                FacilityManager.instance.Open();
            }
        }

        #endregion
    }


    /// <summary>
    /// The grey line from the site window to the site's map icon, like the line of KSP's part action window. It lies
    /// behind the window, so it starts at the window's edge, and follows the window and the map camera every frame.
    /// </summary>
    internal class KKSiteLine : MonoBehaviour
    {
        private static readonly Color lineColor = new Color(0.72f, 0.72f, 0.72f, 0.85f);
        private const float lineWidth = 2f;

        internal Func<Vector3d> worldPosition;

        private RectTransform window;
        private RectTransform parent;
        private Canvas canvas;
        private RectTransform line;
        private Image lineImage;

        private void Start()
        {
            window = transform as RectTransform;
            parent = (window != null) ? window.parent as RectTransform : null;
            canvas = GetComponentInParent<Canvas>();
            if (window == null || parent == null || canvas == null)
            {
                enabled = false;
                return;
            }
            GameObject lineObject = new GameObject("KKSiteLine", typeof(RectTransform));
            line = (RectTransform)lineObject.transform;
            line.SetParent(parent, false);
            // behind the window
            line.SetSiblingIndex(window.GetSiblingIndex());
            line.pivot = new Vector2(0.5f, 0.5f);
            line.anchorMin = line.anchorMax = new Vector2(0.5f, 0.5f);
            lineImage = lineObject.AddComponent<Image>();
            lineImage.color = lineColor;
            lineImage.raycastTarget = false;
        }

        private void LateUpdate()
        {
            if (line == null)
            {
                return;
            }
            bool show = false;
            if (worldPosition != null && MapView.MapIsEnabled && PlanetariumCamera.Camera != null)
            {
                Vector3 iconScreen = PlanetariumCamera.Camera.WorldToScreenPoint(ScaledSpace.LocalToScaledSpace(worldPosition()));
                Camera uiCamera = (canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : canvas.worldCamera;
                Vector2 windowScreen = RectTransformUtility.WorldToScreenPoint(uiCamera, window.TransformPoint(window.rect.center));
                Vector2 from, to;
                if (iconScreen.z > 0f &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, windowScreen, uiCamera, out from) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, iconScreen, uiCamera, out to))
                {
                    // the line's anchor is the parent's center: positions relative to it
                    Vector2 center = parent.rect.center;
                    Vector2 delta = to - from;
                    line.anchoredPosition = (from + to) / 2f - center;
                    line.sizeDelta = new Vector2(delta.magnitude, lineWidth);
                    line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                    show = true;
                }
            }
            if (lineImage.enabled != show)
            {
                lineImage.enabled = show;
            }
        }

        private void OnDestroy()
        {
            if (line != null)
            {
                Destroy(line.gameObject);
            }
        }
    }
}
