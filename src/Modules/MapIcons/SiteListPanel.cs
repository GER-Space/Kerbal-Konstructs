using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using KSP.Localization;
using KSP.UI;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// A panel with the launch site list of the tracking station's "Launch Sites" tab (LaunchSiteTree: planets, moons and
    /// sites joined by green lines). KSP's tracked object rows only exist in the tracking station, so the rows here are
    /// made in code with KSP's UI skin and font, in the look of KSP's rows. A click on a planet's row hides or shows what
    /// is below it.
    /// - Flight map view: on the left, the sites the map filters let through. A click on a site focuses the camera on the
    ///   planet, turns it so the camera is above the site and opens the site window. It opens whenever the map icon
    ///   toolbar opens and closes with it; a button of the toolbar (and its X) closes or opens it on its own until the
    ///   toolbar opens again.
    /// - Editors (the launch site selector): left of the screen's center, the sites this editor can launch from, with the
    ///   active and the default launch site marked. A click on a site opens the site window right of the center (set as
    ///   launch site, set as default). Opened and closed with KK's toolbar button.
    /// - Flight (the navigation window): next to that window, the sites it offers, whatever the map filters are, the
    ///   nearest first. A click on a site chooses it and closes the list.
    /// It is moved with the mouse, by its title or border, and opens where it was left (for the game session, each of the
    /// three has its own place).
    /// </summary>
    internal class SiteListPanel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private static SiteListPanel instance;

        // what a site is chosen for (OpenForChoice); null: the list of the map or the editors
        private class Choice
        {
            internal string title;
            internal Func<KKLaunchSite, bool> shows;
            internal Action<KKLaunchSite> chosen;
            internal Rect window;
        }
        private static Choice choice;

        // where the user has put the panel: on the map, in the editors, for a choice
        private static readonly Dictionary<string, Vector2> places = new Dictionary<string, Vector2>();
        private static string PlaceName => InEditor ? "Editor" : (choice != null) ? "Choice" : "Map";

        private const float panelWidth = 290f;
        private const float rowHeight = 50f;
        private const float rowSpacing = 2f;
        private const float titleHeight = 28f;
        private const float searchHeight = 24f;
        private const string searchLockName = "KK_SiteListSearch";
        private const float scrollbarWidth = 10f;
        private const string inputLockName = "KK_SiteListPanel";
        // editors: between the panel's right edge and the screen's center, where the site window opens
        private const float editorCenterGap = 10f;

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
        private TextMeshProUGUI noMatchText;
        // what the list shows changed (LaunchSiteTree.Subscribe): built again once, at the end of the frame
        private bool rebuildPending;
        private bool inputLocked;


        #region open / close

        internal static bool IsOpen => instance != null;


        /// <summary>
        /// Opened or closed by the user (the toolbar button or the X)
        /// </summary>
        internal static void SetOpen(bool open)
        {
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
        /// Flight: lets the user choose one of the sites that shows lets through. The list opens next to window (in
        /// OnGUI's coordinates), instead of the one that may be open.
        /// </summary>
        internal static void OpenForChoice(string title, Func<KKLaunchSite, bool> shows, Action<KKLaunchSite> chosen, Rect window)
        {
            if (!HighLogic.LoadedSceneIsFlight)
            {
                return;
            }
            Hide();
            choice = new Choice { title = title, shows = shows, chosen = chosen, window = window };
            // not what was searched for on the map
            SiteSearchField.searchText = string.Empty;
            LaunchSiteTree.Expand(FlightGlobals.currentMainBody);
            Spawn();
        }


        internal static bool IsChoosing => instance != null && choice != null;


        internal static void CloseChoice()
        {
            if (IsChoosing)
            {
                Hide();
            }
        }


        /// <summary>
        /// The map icon toolbar opened (flight): the panel opens with it
        /// </summary>
        internal static void OnToolbarOpened()
        {
            CloseChoice();
            Spawn();
        }


        /// <summary>
        /// Removes the panel from the screen (in the editors with its site window)
        /// </summary>
        internal static void Hide()
        {
            if (InEditor)
            {
                MapIconSelector.Close();
            }
            if (instance != null)
            {
                Destroy(instance.gameObject);
                instance = null;
            }
            choice = null;
        }


        private static bool InEditor => HighLogic.LoadedScene == GameScenes.EDITOR;


        private static void Spawn()
        {
            if (instance != null || (HighLogic.LoadedScene != GameScenes.FLIGHT && !InEditor) || UIMasterController.Instance == null)
            {
                return;
            }
            GameObject panel = new GameObject("KK_SiteListPanel", typeof(RectTransform));
            panel.transform.SetParent(UIMasterController.Instance.dialogCanvas.transform, false);
            instance = panel.AddComponent<SiteListPanel>();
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

            RectTransform panel = (RectTransform)transform;
            if (InEditor)
            {
                // left of the screen's center, right of the parts list; the site window opens right of the center
                panel.anchorMin = new Vector2(0.5f, 0.18f);
                panel.anchorMax = new Vector2(0.5f, 0.88f);
                panel.pivot = new Vector2(1f, 0.5f);
                panel.anchoredPosition = new Vector2(-editorCenterGap, 0f);
            }
            else if (choice != null)
            {
                // next to the window that asks, on its right if there is room
                float scale = Mathf.Max(0.1f, UIMasterController.Instance.dialogCanvas.scaleFactor);
                const float gap = 8f;
                float left = choice.window.xMax + gap;
                if (left + panelWidth * scale > Screen.width)
                {
                    left = Mathf.Max(0f, choice.window.xMin - gap - panelWidth * scale);
                }
                panel.anchorMin = new Vector2(0f, 0.4f);
                panel.anchorMax = new Vector2(0f, 0.95f);
                panel.pivot = new Vector2(0f, 0.5f);
                panel.anchoredPosition = new Vector2(left / scale, 0f);
            }
            else
            {
                // at the left edge of the screen (like KSP's widgets there), between the time warp widget at the top and
                // the delta-v and staging widgets at the bottom
                panel.anchorMin = new Vector2(0f, 0.16f);
                panel.anchorMax = new Vector2(0f, 0.905f);
                panel.pivot = new Vector2(0f, 0.5f);
                panel.anchoredPosition = Vector2.zero;
            }
            panel.sizeDelta = new Vector2(panelWidth, 0f);
            Image background = gameObject.AddComponent<Image>();
            SetSprite(background, skin.window.normal.background, Color.white);

            string placeName = PlaceName;
            if (places.TryGetValue(placeName, out Vector2 place))
            {
                panel.anchoredPosition = place;
            }
            KKPanelDrag drag = gameObject.AddComponent<KKPanelDrag>();
            drag.moved = position => places[placeName] = position;
            drag.KeepOnScreen();

            TextMeshProUGUI title = NewText(panel, "Title", (choice != null) ? choice.title : "Launch Sites", 15, titleColor, FontStyles.Bold);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -titleHeight), new Vector2(-30f, -4f));

            // close button
            GameObject close = new GameObject("Close", typeof(RectTransform));
            close.transform.SetParent(panel, false);
            Image closeImage = close.AddComponent<Image>();
            SetSprite(closeImage, skin.button.normal.background, Color.white);
            Button closeButton = close.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.onClick.AddListener(OnCloseClicked);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -24f), new Vector2(-6f, -4f));
            TextMeshProUGUI closeText = NewText(close.transform, "X", "X", 12, Color.white, FontStyles.Bold);
            closeText.alignment = TextAlignmentOptions.Center;
            Stretch(closeText.rectTransform);

            // the search field below the title (SiteSearchField); while it has the focus KSP's keys are locked, in the
            // editors the editor's too
            float searchTop = -titleHeight - 2f;
            SiteSearchField search = SiteSearchField.Create(panel, searchHeight,
                InEditor ? (ControlTypes.KEYBOARDINPUT | ControlTypes.EDITOR_LOCK) : ControlTypes.KEYBOARDINPUT, searchLockName, OnSearchChanged);
            Place((RectTransform)search.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(8f, searchTop - searchHeight), new Vector2(-8f, searchTop));

            // scroll view
            GameObject scrollObject = new GameObject("Scroll", typeof(RectTransform));
            scrollObject.transform.SetParent(panel, false);
            Place((RectTransform)scrollObject.transform, Vector2.zero, Vector2.one, new Vector2(6f, 8f), new Vector2(-6f, -titleHeight - searchHeight - 6f));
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

            noMatchText = NewText(scrollObject.transform, "NoMatch", SiteSearchField.noMatchText, 12, infoColor, FontStyles.Italic);
            Place(noMatchText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -24f), new Vector2(-6f, -4f));

            tree = new LaunchSiteTree(rowHeight, rowSpacing, AddBodyRow, AddSiteRow, InEditor ? ShowsInEditor : choice?.shows);
            if (choice != null)
            {
                tree.order = NearestFirst;
            }
            tree.search = SiteSearchField.searchText;
            BuildTree();
            LaunchSiteTree.Subscribe(OnListChanged);
        }


        private void BuildTree()
        {
            tree.Build(content);
            noMatchText.gameObject.SetActive(tree.Searching && tree.shownCount == 0);
        }


        private void OnSearchChanged(string value)
        {
            if (tree != null)
            {
                tree.search = value;
                rebuildPending = true;
            }
        }


        /// <summary>
        /// The X: in the editors KK's toolbar button opens the panel, so it is shown as off again (else the next click on it
        /// only turned it off), and the base manager closes with it as with the button
        /// </summary>
        private static void OnCloseClicked()
        {
            SetOpen(false);
            if (InEditor)
            {
                ToolbarController.SetButtonState(false);
                UI2.BaseManager.Close();
            }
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
            // the text boxes are taller than their lines (they overlap): TextMesh Pro shows nothing of a line that doesn't
            // fit its box's height
            name = NewText(row.transform, "Name", string.Empty, 14, nameColor, FontStyles.Bold);
            Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -24f), new Vector2(-6f, 0f));
            status = NewText(row.transform, "Status", string.Empty, 11, statusColor, FontStyles.Normal);
            Place(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -38f), new Vector2(-6f, -18f));
            info = NewText(row.transform, "Info", string.Empty, 11, infoColor, FontStyles.Normal);
            Place(info.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -51f), new Vector2(-6f, -31f));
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
            status.text = InEditor ? EditorStatusText(site) : LaunchSiteTree.KindText(site);
            info.text = LaunchSiteTree.PositionText(site);
            rowComponent.selectable = true;
            if (choice != null)
            {
                info.text = DistanceText(site);
                Action<KKLaunchSite> chosen = choice.chosen;
                rowComponent.action = () =>
                {
                    Hide();
                    chosen(site);
                };
            }
            else if (InEditor)
            {
                rowComponent.action = () => MapIconSelector.OpenLaunchSiteAt(site, Screen.width / 2f + editorCenterGap);
                // the site shown in the site window stays marked when the list is built again
                if (MapIconSelector.selectedSite == site)
                {
                    KKFlightRow.selected = rowComponent;
                    rowComponent.UpdateColor();
                }
            }
            else
            {
                rowComponent.action = () => LaunchSiteTree.SelectSite(site);
            }
            return row;
        }

        #endregion


        #region choice

        private static float Distance(KKLaunchSite site)
        {
            return LaunchSiteManager.getDistanceToBase(FlightGlobals.ActiveVessel.transform.position, site);
        }


        private static int NearestFirst(KKLaunchSite a, KKLaunchSite b)
        {
            return Distance(a).CompareTo(Distance(b));
        }


        private static string DistanceText(KKLaunchSite site)
        {
            if (FlightGlobals.ActiveVessel == null || site.body != FlightGlobals.ActiveVessel.mainBody)
            {
                return LaunchSiteTree.PositionText(site);
            }
            float distance = Distance(site);
            return (distance < 10000f) ? distance.ToString("#0") + " m away" : (distance / 1000f).ToString("#0") + " km away";
        }

        #endregion


        #region editors

        /// <summary>
        /// The sites this editor can launch from (a closed hidden site only once it is open)
        /// </summary>
        private static bool ShowsInEditor(KKLaunchSite site)
        {
            // KSP's own sites (KSC, Making History): the ones KSP lets this editor launch from (e.g. Making History's
            // sites once visited in a career)
            if (site.isStockSite)
            {
                return EditorDriver.ValidLaunchSite(site.LaunchSiteName);
            }
            return LaunchSiteManager.CheckLaunchSiteIsValid(site) && !(CareerUtils.isCareerGame && site.LaunchSiteIsHidden && !site.isOpen);
        }


        internal static string EditorDefaultSite()
        {
            return (EditorDriver.editorFacility == EditorFacility.SPH) ? KerbalKonstructs.instance.defaultSPHlaunchsite : KerbalKonstructs.instance.defaultVABlaunchsite;
        }


        private static string EditorStatusText(KKLaunchSite site)
        {
            string text = LaunchSiteTree.KindText(site);
            if (LaunchSiteManager.getCurrentLaunchSite() == site.LaunchSiteName)
            {
                text += ", active";
            }
            if (EditorDefaultSite() == site.LaunchSiteName)
            {
                text += ", default";
            }
            return text;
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

        private void OnListChanged()
        {
            rebuildPending = true;
        }


        /// <summary>
        /// The list follows the map filters (in the editors: open sites, the active and the default site)
        /// </summary>
        private void LateUpdate()
        {
            if (rebuildPending && tree != null && content != null)
            {
                rebuildPending = false;
                BuildTree();
            }
        }


        /// <summary>
        /// While the mouse is over the panel the scroll wheel scrolls the list instead of zooming the camera
        /// </summary>
        public void OnPointerEnter(PointerEventData eventData)
        {
            // the scroll wheel scrolls the list instead of zooming the camera; in the editors no part is picked through it
            InputLockManager.SetControlLock(InEditor ? (ControlTypes.CAMERACONTROLS | ControlTypes.EDITOR_LOCK) : ControlTypes.CAMERACONTROLS, inputLockName);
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
            LaunchSiteTree.Unsubscribe(OnListChanged);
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
    /// Moves a panel of KSP's canvas with the mouse, always completely on the screen. (KKWindowDrag does this for
    /// PopupDialog windows.) Lists and input fields in the panel keep their own dragging.
    /// </summary>
    internal class KKPanelDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        /// <summary>Called with the panel's new anchoredPosition</summary>
        internal Action<Vector2> moved;

        private Vector2 pointerStart;
        private Vector2 panelStart;
        private bool isDragging;


        public void OnBeginDrag(PointerEventData eventData)
        {
            isDragging = eventData.button == PointerEventData.InputButton.Left && Parent != null
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(Parent, eventData.position, eventData.pressEventCamera, out pointerStart);
            panelStart = Panel.anchoredPosition;
        }


        public void OnDrag(PointerEventData eventData)
        {
            if (!isDragging || !RectTransformUtility.ScreenPointToLocalPointInRectangle(Parent, eventData.position, eventData.pressEventCamera, out Vector2 pointer))
            {
                return;
            }
            Panel.anchoredPosition = panelStart + pointer - pointerStart;
            KeepOnScreen();
            moved?.Invoke(Panel.anchoredPosition);
        }


        private RectTransform Panel => (RectTransform)transform;

        private RectTransform Parent => transform.parent as RectTransform;


        internal void KeepOnScreen()
        {
            if (Parent == null)
            {
                return;
            }
            // the panel's rectangle in the canvas (neither is turned or scaled)
            Rect screen = Parent.rect;
            Vector2 min = (Vector2)Panel.localPosition + Panel.rect.min;
            Vector2 max = (Vector2)Panel.localPosition + Panel.rect.max;
            Vector2 shift = new Vector2(
                (min.x < screen.xMin) ? screen.xMin - min.x : (max.x > screen.xMax) ? screen.xMax - max.x : 0f,
                (min.y < screen.yMin) ? screen.yMin - min.y : (max.y > screen.yMax) ? screen.yMax - max.y : 0f);
            Panel.anchoredPosition += shift;
        }
    }


    /// <summary>
    /// A row of SiteListPanel's launch site list: hover and selected colors, left clicks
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


        internal void UpdateColor()
        {
            if (background == null)
            {
                return;
            }
            background.color = (selected == this) ? SiteListPanel.rowSelectedColor : hover ? SiteListPanel.rowHoverColor : SiteListPanel.rowColor;
        }
    }
}
