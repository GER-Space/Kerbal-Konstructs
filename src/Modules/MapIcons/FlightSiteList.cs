using KerbalKonstructs.Core;
using KSP.Localization;
using KSP.UI;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// Flight map view: a panel on the left with the launch site list of the tracking station's "Launch Sites" tab
    /// (LaunchSiteTree: the sites the map filters let through, planets, moons and sites joined by green lines). KSP's
    /// tracked object rows only exist in the tracking station, so the rows here are made in code with KSP's UI skin and
    /// font, in the look of KSP's rows. A click on a planet's row hides or shows what is below it; a click on a site
    /// focuses the camera on the planet, turns it so the camera is above the site and opens the site window.
    /// It opens and closes with the map icon toolbar, and a button of the toolbar closes or opens it on its own; whether
    /// it is open is saved (KerbalKonstructs.mapShowSiteList, open by default), so the toolbar opens it again next time.
    /// </summary>
    internal class FlightSiteList : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private static FlightSiteList instance;

        private const float panelWidth = 290f;
        private const float rowHeight = 46f;
        private const float rowSpacing = 2f;
        private const float titleHeight = 28f;
        private const float scrollbarWidth = 10f;
        private const string inputLockName = "KK_FlightSiteList";

        // colors of KSP's tracked object rows and texts
        private static readonly Color titleColor = new Color(0.99f, 0.85f, 0f, 1f);
        private static readonly Color nameColor = new Color(0.99f, 0.85f, 0f, 1f);
        private static readonly Color statusColor = new Color(0.88f, 0.89f, 0.91f, 1f);
        private static readonly Color infoColor = new Color(0.70f, 0.72f, 0.75f, 1f);
        internal static readonly Color rowColor = new Color(0.40f, 0.42f, 0.46f, 1f);
        internal static readonly Color rowHoverColor = new Color(0.48f, 0.50f, 0.55f, 1f);
        internal static readonly Color rowSelectedColor = new Color(0.58f, 0.54f, 0.30f, 1f);

        private RectTransform content;
        private LaunchSiteTree tree;
        private bool inputLocked;


        #region open / close

        internal static bool IsOpen => instance != null;


        /// <summary>
        /// Opened or closed by the user (the toolbar button or the X)
        /// </summary>
        internal static void SetOpen(bool open)
        {
            if (KerbalKonstructs.instance != null)
            {
                KerbalKonstructs.instance.mapShowSiteList = open;
            }
            if (open)
            {
                Spawn();
            }
            else
            {
                Hide();
            }
        }


        /// <summary>
        /// The map icon toolbar opened (flight): open the panel too, unless it was closed
        /// </summary>
        internal static void OnToolbarOpened()
        {
            if (KerbalKonstructs.instance != null && KerbalKonstructs.instance.mapShowSiteList)
            {
                Spawn();
            }
        }


        /// <summary>
        /// Removes the panel from the screen without changing the saved open state
        /// </summary>
        internal static void Hide()
        {
            if (instance != null)
            {
                Destroy(instance.gameObject);
                instance = null;
            }
        }


        private static void Spawn()
        {
            if (instance != null || HighLogic.LoadedScene != GameScenes.FLIGHT || UIMasterController.Instance == null)
            {
                return;
            }
            GameObject panel = new GameObject("KK_FlightSiteList", typeof(RectTransform));
            panel.transform.SetParent(UIMasterController.Instance.dialogCanvas.transform, false);
            instance = panel.AddComponent<FlightSiteList>();
            try
            {
                instance.Build();
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not open the launch site list: " + e);
                Hide();
            }
        }

        #endregion


        #region panel

        private void Build()
        {
            UISkinDef skin = UISkinManager.defaultSkin;

            // left side of the screen, between the time warp widget at the top and the staging and control widgets at
            // the bottom
            RectTransform panel = (RectTransform)transform;
            panel.anchorMin = new Vector2(0f, 0.13f);
            panel.anchorMax = new Vector2(0f, 0.905f);
            panel.pivot = new Vector2(0f, 0.5f);
            panel.anchoredPosition = new Vector2(8f, 0f);
            panel.sizeDelta = new Vector2(panelWidth, 0f);
            Image background = gameObject.AddComponent<Image>();
            SetSprite(background, skin.window.normal.background, Color.white);

            TextMeshProUGUI title = NewText(panel, "Title", "Launch Sites", 15, titleColor, FontStyles.Bold);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -titleHeight), new Vector2(-30f, -4f));

            // close button
            GameObject close = new GameObject("Close", typeof(RectTransform));
            close.transform.SetParent(panel, false);
            Image closeImage = close.AddComponent<Image>();
            SetSprite(closeImage, skin.button.normal.background, Color.white);
            Button closeButton = close.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.onClick.AddListener(() => SetOpen(false));
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -24f), new Vector2(-6f, -4f));
            TextMeshProUGUI closeText = NewText(close.transform, "X", "X", 12, Color.white, FontStyles.Bold);
            closeText.alignment = TextAlignmentOptions.Center;
            Stretch(closeText.rectTransform);

            // scroll view
            GameObject scrollObject = new GameObject("Scroll", typeof(RectTransform));
            scrollObject.transform.SetParent(panel, false);
            Place((RectTransform)scrollObject.transform, Vector2.zero, Vector2.one, new Vector2(6f, 8f), new Vector2(-6f, -titleHeight - 2f));
            ScrollRect scroll = scrollObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(scrollObject.transform, false);
            Place((RectTransform)viewport.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-scrollbarWidth - 2f, 0f));
            viewport.AddComponent<RectMask2D>();
            // something to hit for dragging and the scroll wheel
            Image viewportImage = viewport.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f);
            scroll.viewport = (RectTransform)viewport.transform;

            GameObject contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.transform.SetParent(viewport.transform, false);
            content = (RectTransform)contentObject.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup layout = contentObject.AddComponent<VerticalLayoutGroup>();
            LaunchSiteTree.ConfigureLayout(layout);
            layout.spacing = rowSpacing;
            contentObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            scroll.verticalScrollbar = NewScrollbar(scrollObject.transform, skin);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            tree = new LaunchSiteTree(rowHeight, rowSpacing, AddBodyRow, AddSiteRow);
            tree.Build(content);
        }


        private static Scrollbar NewScrollbar(Transform parent, UISkinDef skin)
        {
            GameObject bar = new GameObject("Scrollbar", typeof(RectTransform));
            bar.transform.SetParent(parent, false);
            Place((RectTransform)bar.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-scrollbarWidth, 0f), Vector2.zero);
            SetSprite(bar.AddComponent<Image>(), skin.verticalScrollbar.normal.background, Color.white);

            GameObject area = new GameObject("Sliding Area", typeof(RectTransform));
            area.transform.SetParent(bar.transform, false);
            Stretch((RectTransform)area.transform);
            GameObject handle = new GameObject("Handle", typeof(RectTransform));
            handle.transform.SetParent(area.transform, false);
            Stretch((RectTransform)handle.transform);
            Image handleImage = handle.AddComponent<Image>();
            SetSprite(handleImage, skin.verticalScrollbarThumb.normal.background, Color.white);

            Scrollbar scrollbar = bar.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = (RectTransform)handle.transform;
            scrollbar.targetGraphic = handleImage;
            return scrollbar;
        }

        #endregion


        #region rows

        private GameObject NewRow(Transform parent, string objectName, Sprite iconSprite, Color iconColor, float iconSize, out TextMeshProUGUI name, out TextMeshProUGUI status, out TextMeshProUGUI info, out KKFlightRow rowComponent)
        {
            GameObject row = new GameObject(objectName, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            Image background = row.AddComponent<Image>();
            SetSprite(background, UISkinManager.defaultSkin.box.normal.background, rowColor);
            rowComponent = row.AddComponent<KKFlightRow>();
            rowComponent.background = background;

            GameObject iconObject = new GameObject("Icon", typeof(RectTransform));
            iconObject.transform.SetParent(row.transform, false);
            Image icon = iconObject.AddComponent<Image>();
            icon.sprite = iconSprite;
            icon.color = iconColor;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = iconSprite != null;
            RectTransform iconRect = (RectTransform)iconObject.transform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(24f, 0f);
            iconRect.sizeDelta = new Vector2(iconSize, iconSize);

            const float textLeft = 48f;
            name = NewText(row.transform, "Name", string.Empty, 14, nameColor, FontStyles.Bold);
            Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -21f), new Vector2(-6f, -3f));
            status = NewText(row.transform, "Status", string.Empty, 11, statusColor, FontStyles.Normal);
            Place(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -33f), new Vector2(-6f, -20f));
            info = NewText(row.transform, "Info", string.Empty, 11, infoColor, FontStyles.Normal);
            Place(info.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -45f), new Vector2(-6f, -32f));
            return row;
        }


        private GameObject AddBodyRow(Transform parent, CelestialBody body, int count, int moonCount, bool collapsed, GameObject children)
        {
            GameObject row = NewRow(parent, "KK_Body_" + body.name, BodyThumbnails.Get(body), Color.white, 40f, out TextMeshProUGUI name, out TextMeshProUGUI status, out TextMeshProUGUI info, out KKFlightRow rowComponent);
            name.text = body.bodyDisplayName.LocalizeRemoveGender();
            name.fontSize = 15;
            status.text = LaunchSiteTree.CountText(count, moonCount) + ((count + moonCount == 1) ? " launch site" : " launch sites");
            info.text = collapsed ? LaunchSiteTree.hiddenText : string.Empty;
            rowComponent.action = () =>
            {
                bool hidden = LaunchSiteTree.ToggleCollapsed(body, children);
                info.text = hidden ? LaunchSiteTree.hiddenText : string.Empty;
            };
            return row;
        }


        private GameObject AddSiteRow(Transform parent, KKLaunchSite site)
        {
            Sprite icon = LaunchSiteTree.SiteIcon(site, out Color iconColor);
            GameObject row = NewRow(parent, "KK_Site_" + site.LaunchSiteName, icon, iconColor, 32f, out TextMeshProUGUI name, out TextMeshProUGUI status, out TextMeshProUGUI info, out KKFlightRow rowComponent);
            name.text = site.LaunchSiteName;
            status.text = LaunchSiteTree.KindText(site);
            info.text = LaunchSiteTree.PositionText(site);
            rowComponent.selectable = true;
            rowComponent.action = () => LaunchSiteTree.SelectSite(site);
            return row;
        }

        #endregion


        #region helpers

        private static TextMeshProUGUI NewText(Transform parent, string objectName, string text, float size, Color color, FontStyles style)
        {
            GameObject textObject = new GameObject(objectName, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = textObject.AddComponent<TextMeshProUGUI>();
            tmp.font = UISkinManager.TMPFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.raycastTarget = false;
            return tmp;
        }


        private static void SetSprite(Image image, Sprite sprite, Color color)
        {
            image.sprite = sprite;
            image.type = (sprite != null && sprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
        }


        /// <summary>
        /// Anchors and the offsets of the lower left and upper right corners
        /// </summary>
        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }


        private static void Stretch(RectTransform rect)
        {
            Place(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        #endregion


        #region update

        /// <summary>
        /// The list follows the map filters; the panel goes with the rest of the UI when it is hidden (F2)
        /// </summary>
        private void LateUpdate()
        {
            if (tree != null && content != null && tree.FiltersChanged)
            {
                tree.Build(content);
            }
        }


        /// <summary>
        /// While the mouse is over the panel the scroll wheel scrolls the list instead of zooming the map
        /// </summary>
        public void OnPointerEnter(PointerEventData eventData)
        {
            InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS, inputLockName);
            inputLocked = true;
        }


        public void OnPointerExit(PointerEventData eventData)
        {
            ReleaseInputLock();
        }


        private void ReleaseInputLock()
        {
            if (inputLocked)
            {
                InputLockManager.RemoveControlLock(inputLockName);
                inputLocked = false;
            }
        }


        private void OnDestroy()
        {
            ReleaseInputLock();
            KKFlightRow.selected = null;
            if (instance == this)
            {
                instance = null;
            }
        }

        #endregion
    }


    /// <summary>
    /// A row of the flight map's launch site list: hover and selected colors, left clicks
    /// </summary>
    internal class KKFlightRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        internal static KKFlightRow selected;

        internal Image background;
        internal Action action;
        internal bool selectable;
        private bool hover;


        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            UpdateColor();
        }


        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            UpdateColor();
        }


        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            if (selectable)
            {
                KKFlightRow previous = selected;
                selected = this;
                if (previous != null)
                {
                    previous.UpdateColor();
                }
                UpdateColor();
            }
            action?.Invoke();
        }


        private void UpdateColor()
        {
            if (background == null)
            {
                return;
            }
            background.color = (selected == this) ? FlightSiteList.rowSelectedColor : hover ? FlightSiteList.rowHoverColor : FlightSiteList.rowColor;
        }
    }
}
