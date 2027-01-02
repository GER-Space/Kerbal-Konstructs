using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using KSP.Localization;
using KSP.UI.Screens;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// Tracking station: a "Launch Sites" tab next to KSP's "Tracked Objects" tab. It lists the launch sites the map
    /// filters let through, in a tree like Better Tracking's: planets, their moons below them and the sites below their
    /// planet or moon, joined by green lines. The rows are made from KSP's own tracked object rows (TrackingStationWidget):
    /// planets with a picture of the planet, sites with their map icon, name, kind (in career games also open or closed)
    /// and position. A click on a planet's row hides or shows what is below it; a click on a site focuses the camera on
    /// the planet, turns it so the camera is above the site and opens the site window. Works with KSP's list and with mods that replace it (e.g. Better Tracking): whatever list the
    /// side bar shows is hidden while the tab is selected and shown again when "Tracked Objects" is selected.
    /// </summary>
    internal class TrackingStationSiteList : MonoBehaviour
    {
        private static TrackingStationSiteList instance;

        // KSP's side bar scroll view (SpaceTracking.sideBarScrollRect is private)
        private static readonly FieldInfo scrollField = typeof(SpaceTracking).GetField("sideBarScrollRect", BindingFlags.Instance | BindingFlags.NonPublic);

        private SpaceTracking tracking;
        private ScrollRect scroll;
        private Toggle tab;
        private RectTransform list;
        // in the list: the search field, the tree (built again when what it shows changes) and the text when nothing matches
        private RectTransform treeRoot;
        private TextMeshProUGUI noMatchText;
        private const float searchHeight = 24f;
        private const string searchLockName = "KK_TrackingSiteSearch";
        private ToggleGroup rowGroup;
        // the list the side bar showed before the tab was selected
        private RectTransform previousContent;

        private Toggle selectOnLateUpdate;
        private Toggle releaseOnLateUpdate;
        private float rowHeight = 50f;
        private float spacing = 2f;
        private LaunchSiteTree tree;
        // what the list shows changed (LaunchSiteTree.Subscribe): built again once, at the end of the frame, if shown
        private bool rebuildPending;
        // a temporary inactive parent while rows are made: the rows' KSP component is removed before it wakes up
        private Transform holder;

        private readonly List<GameObject> created = new List<GameObject>();


        /// <summary>
        /// Tracking station entered: add the tab once KSP's side bar is set up
        /// </summary>
        internal static void Create()
        {
            if (HighLogic.LoadedScene != GameScenes.TRACKSTATION || instance != null)
            {
                return;
            }
            instance = new GameObject("KK_TrackingStationSiteList").AddComponent<TrackingStationSiteList>();
        }


        /// <summary>
        /// The launch site tab is open
        /// </summary>
        internal static bool IsShown => instance != null && instance.tree != null && instance.tab != null && instance.tab.isOn;


        private IEnumerator Start()
        {
            for (int i = 0; i < 30 && (SpaceTracking.Instance == null || SpaceTracking.Instance.tglTrackedObjects == null); i++)
            {
                yield return null;
            }
            // KSP (and mods that change the side bar) finish their setup in coroutines of their own
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }
            try
            {
                Setup();
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not add the launch site tab to the tracking station: " + e);
            }
            if (tree == null)
            {
                TrackingStationMapIconBar.OnNoTab();
            }
        }


        #region setup

        private void Setup()
        {
            tracking = SpaceTracking.Instance;
            scroll = (tracking != null) ? scrollField?.GetValue(tracking) as ScrollRect : null;
            if (tracking == null || tracking.tglTrackedObjects == null || scroll == null || tracking.listItemPrefab == null)
            {
                return;
            }
            Toggle trackedTab = tracking.tglTrackedObjects;
            Toggle template = (tracking.tglMissionObjectives != null) ? tracking.tglMissionObjectives : trackedTab;

            // the tab: a copy of KSP's tab, after the last tab shown
            GameObject tabObject = Instantiate(template.gameObject, trackedTab.transform.parent, false);
            tabObject.name = "KK_LaunchSitesTab";
            created.Add(tabObject);
            tabObject.SetActive(true);
            tab = tabObject.GetComponent<Toggle>();
            tab.onValueChanged.RemoveAllListeners();
            tab.group = null;
            tab.isOn = false;
            tab.group = tracking.tabsToggleGroup;
            TMP_Text label = tabObject.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "Launch Sites:";
            }
            PlaceTab((RectTransform)tabObject.transform, (RectTransform)trackedTab.transform);
            tab.onValueChanged.AddListener(OnTab);

            // the list: a copy of KSP's (empty) mission objectives list, which has the layout of the tracked objects list
            Transform listTemplate = tracking.missionsListContainer;
            if (listTemplate != null)
            {
                GameObject listObject = Instantiate(listTemplate.gameObject, listTemplate.parent, false);
                listObject.name = "KK_LaunchSiteList";
                for (int i = listObject.transform.childCount - 1; i >= 0; i--)
                {
                    DestroyImmediate(listObject.transform.GetChild(i).gameObject);
                }
                list = (RectTransform)listObject.transform;
            }
            else
            {
                list = NewList();
            }
            created.Add(list.gameObject);
            // the scroll view's content: in its viewport, at the top, as tall as its rows (KSP's mission list it is
            // copied from has the height of the view, so the scroll view had nothing to scroll)
            if (scroll.viewport != null && list.parent != scroll.viewport)
            {
                list.SetParent(scroll.viewport, false);
            }
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = new Vector2(1f, 1f);
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;
            list.sizeDelta = new Vector2(0f, list.sizeDelta.y);
            LayoutElement listElement = list.GetComponent<LayoutElement>();
            if (listElement != null)
            {
                listElement.ignoreLayout = true;
            }
            VerticalLayoutGroup listLayout = list.GetComponent<VerticalLayoutGroup>();
            if (listLayout == null && list.GetComponent<LayoutGroup>() == null)
            {
                listLayout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            }
            if (listLayout != null)
            {
                spacing = listLayout.spacing;
                LaunchSiteTree.ConfigureLayout(listLayout);
            }
            ContentSizeFitter fitter = list.GetComponent<ContentSizeFitter>() ?? list.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform rowRect = (RectTransform)tracking.listItemPrefab.transform;
            float prefabHeight = (rowRect.sizeDelta.y > 1f) ? rowRect.sizeDelta.y : rowRect.rect.height;
            if (prefabHeight > 1f)
            {
                rowHeight = prefabHeight;
            }

            rowGroup = list.GetComponent<ToggleGroup>();
            if (rowGroup == null)
            {
                rowGroup = list.gameObject.AddComponent<ToggleGroup>();
            }
            rowGroup.allowSwitchOff = true;
            // the search field at the top of the list, the tree below it (LaunchSiteTree.Build empties what it builds in)
            SiteSearchField.Create(list, searchHeight, ControlTypes.KEYBOARDINPUT, searchLockName, OnSearchChanged);
            GameObject treeObject = new GameObject("KK_SiteTree", typeof(RectTransform));
            treeObject.transform.SetParent(list, false);
            VerticalLayoutGroup treeLayout = treeObject.AddComponent<VerticalLayoutGroup>();
            LaunchSiteTree.ConfigureLayout(treeLayout);
            treeLayout.spacing = spacing;
            treeRoot = (RectTransform)treeObject.transform;
            noMatchText = SiteSearchField.NoMatchLabel(list, searchHeight);

            list.gameObject.SetActive(false);

            tree = new LaunchSiteTree(rowHeight, spacing, AddBodyRow, AddSiteRow);
            tree.search = SiteSearchField.searchText;
            LaunchSiteTree.Subscribe(OnListChanged);
        }


        /// <summary>
        /// The new tab goes right of the right-most tab that is shown
        /// </summary>
        private static void PlaceTab(RectTransform rect, RectTransform trackedTab)
        {
            Transform parent = trackedTab.parent;
            if (parent.GetComponent<HorizontalLayoutGroup>() != null)
            {
                return;
            }
            RectTransform last = trackedTab;
            for (int i = 0; i < parent.childCount; i++)
            {
                RectTransform child = parent.GetChild(i) as RectTransform;
                if (child == null || child == rect || !child.gameObject.activeSelf || child.GetComponent<Toggle>() == null)
                {
                    continue;
                }
                if (child.anchoredPosition.x > last.anchoredPosition.x)
                {
                    last = child;
                }
            }
            rect.anchorMin = last.anchorMin;
            rect.anchorMax = last.anchorMax;
            rect.pivot = last.pivot;
            rect.sizeDelta = last.sizeDelta;
            rect.anchoredPosition = last.anchoredPosition + new Vector2(last.rect.width + 2f, 0f);
        }


        private RectTransform NewList()
        {
            Transform parent = (scroll.content != null) ? scroll.content.parent : scroll.viewport;
            GameObject listObject = new GameObject("KK_LaunchSiteList", typeof(RectTransform));
            RectTransform rect = (RectTransform)listObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = Vector2.zero;
            return rect;
        }



        #endregion


        #region tab

        private void OnTab(bool isOn)
        {
            if (isOn)
            {
                if (scroll.content != null && scroll.content != list)
                {
                    previousContent = scroll.content;
                    previousContent.gameObject.SetActive(false);
                }
                if (tracking.listContainer != null)
                {
                    tracking.listContainer.gameObject.SetActive(false);
                }
                if (tracking.missionsListContainer != null)
                {
                    tracking.missionsListContainer.gameObject.SetActive(false);
                }
                list.gameObject.SetActive(true);
                Rebuild();
                scroll.content = list;
                RefreshScroll();
                TrackingStationMapIconBar.OnTabChanged();
            }
            else
            {
                // a click on the open tab (no other tab took its place): it stays open, with all bodies collapsed to
                // their rows
                if (!tracking.tglTrackedObjects.isOn && (tracking.tglMissionObjectives == null || !tracking.tglMissionObjectives.isOn))
                {
                    tab.SetIsOnWithoutNotify(true);
                    LaunchSiteTree.CollapseAll();
                    Rebuild();
                    RefreshScroll();
                    return;
                }
                list.gameObject.SetActive(false);
                TrackingStationMapIconBar.OnTabChanged();
                // back to the tracked objects: show the list that was shown before (KSP's or a mod's)
                if (tracking.tglTrackedObjects.isOn && previousContent != null && previousContent != tracking.missionsListContainer)
                {
                    previousContent.gameObject.SetActive(true);
                    scroll.content = previousContent;
                }
            }
        }

        #endregion


        /// <summary>
        /// The scroll view measures its content again (its scrollbar shows only after its own layout is rebuilt)
        /// </summary>
        private void RefreshScroll()
        {
            if (list == null || !list.gameObject.activeInHierarchy || scroll == null)
            {
                return;
            }
            if (scroll.content != list)
            {
                scroll.content = list;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)scroll.transform);
            scroll.verticalNormalizedPosition = 1f;
        }


        /// <summary>
        /// Another list was put into the scroll view (Tracking Station Evolved does so two frames after the tracked
        /// objects tab changed, whichever tab is open): while the launch sites are shown, the scroll view gets them back
        /// </summary>
        internal static void OnScrollContentSet()
        {
            if (instance != null && instance.tab != null && instance.tab.isOn)
            {
                instance.RefreshScroll();
            }
        }


        #region rows

        private void OnListChanged()
        {
            rebuildPending = true;
        }


        private void OnSearchChanged(string value)
        {
            if (tree != null)
            {
                tree.search = value;
                rebuildPending = true;
            }
        }


        private void Rebuild()
        {
            rebuildPending = false;
            GameObject holderObject = new GameObject("KK_RowHolder");
            holderObject.SetActive(false);
            holder = holderObject.transform;
            try
            {
                tree.Build(treeRoot);
                noMatchText.gameObject.SetActive(tree.Searching && tree.shownCount == 0);
            }
            finally
            {
                holder = null;
                Destroy(holderObject);
            }
            // the content's height now, so the scroll view knows how far it can scroll
            if (list.gameObject.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(list);
            }
        }


        private class Row
        {
            internal GameObject gameObject;
            internal TextMeshProUGUI name;
            internal TextMeshProUGUI status;
            internal TextMeshProUGUI info;
            internal Toggle toggle;
            internal Image icon;
        }


        /// <summary>
        /// A row made from KSP's tracked object row, without its KSP component (which needs a vessel)
        /// </summary>
        private Row NewRow(Transform parent, string objectName)
        {
            TrackingStationWidget widget = Instantiate(tracking.listItemPrefab, holder, false);
            Row row = new Row
            {
                gameObject = widget.gameObject,
                name = widget.textName,
                status = widget.textStatus,
                info = widget.textInfo,
                toggle = widget.toggle
            };
            if (widget.iconSprite != null)
            {
                row.icon = widget.iconSprite.GetComponent<Image>() ?? widget.iconSprite.GetComponentInChildren<Image>(true);
                DestroyImmediate(widget.iconSprite);
            }
            DestroyImmediate(widget);
            row.gameObject.name = objectName;
            row.gameObject.transform.SetParent(parent, false);
            if (row.toggle != null)
            {
                row.toggle.onValueChanged.RemoveAllListeners();
                row.toggle.group = null;
                row.toggle.isOn = false;
            }
            return row;
        }


        private GameObject AddBodyRow(Transform parent, CelestialBody body, int count, int moonCount, bool collapsed, GameObject children)
        {
            Row row = NewRow(parent, "KK_Body_" + body.name);
            SetText(row.name, body.bodyDisplayName.LocalizeRemoveGender());
            if (row.name != null)
            {
                row.name.fontStyle |= FontStyles.Bold;
            }
            SetText(row.status, LaunchSiteTree.CountText(count, moonCount));
            SetText(row.info, collapsed ? LaunchSiteTree.hiddenText : string.Empty);
            if (row.icon != null)
            {
                Sprite picture = BodyThumbnails.Get(body);
                row.icon.sprite = picture;
                row.icon.enabled = picture != null;
                row.icon.color = Color.white;
                row.icon.preserveAspect = true;
            }
            TextMeshProUGUI info = row.info;
            Toggle toggle = row.toggle;
            AddClick(row, () =>
            {
                // a planet row isn't selected: its toggle goes off again after KSP's toggle handled the click
                releaseOnLateUpdate = toggle;
                bool hidden = LaunchSiteTree.ToggleCollapsed(body, children);
                SetText(info, hidden ? LaunchSiteTree.hiddenText : string.Empty);
            });
            return row.gameObject;
        }


        private GameObject AddSiteRow(Transform parent, KKLaunchSite site)
        {
            Row row = NewRow(parent, "KK_Site_" + site.LaunchSiteName);
            if (row.toggle != null)
            {
                row.toggle.group = rowGroup;
            }
            SetText(row.name, site.LaunchSiteName);
            SetText(row.status, LaunchSiteTree.KindText(site));
            SetText(row.info, LaunchSiteTree.PositionText(site));
            if (row.icon != null)
            {
                Sprite icon = LaunchSiteTree.SiteIcon(site, out Color color);
                if (icon != null)
                {
                    row.icon.sprite = icon;
                    row.icon.preserveAspect = true;
                    row.icon.color = color;
                }
            }
            Toggle toggle = row.toggle;
            AddClick(row, () =>
            {
                selectOnLateUpdate = toggle;
                LaunchSiteTree.SelectSite(site);
            });
            return row.gameObject;
        }


        private static void SetText(TextMeshProUGUI text, string value)
        {
            if (text != null)
            {
                text.text = value;
            }
        }


        /// <summary>
        /// The click handler goes next to the row's toggle, which receives the row's clicks
        /// </summary>
        private static void AddClick(Row row, Action action)
        {
            GameObject target = (row.toggle != null) ? row.toggle.gameObject : row.gameObject;
            target.AddComponent<KKRowClick>().action = action;
        }


        /// <summary>
        /// The rows' toggles show the selected site; KSP's toggle handles its own click (and would switch a selected row
        /// off), so the selection is set afterwards. The list follows the map filters while it is shown.
        /// </summary>
        private void LateUpdate()
        {
            if (selectOnLateUpdate != null)
            {
                selectOnLateUpdate.isOn = true;
                selectOnLateUpdate = null;
            }
            if (releaseOnLateUpdate != null)
            {
                releaseOnLateUpdate.isOn = false;
                releaseOnLateUpdate = null;
            }
            if (rebuildPending && list != null && tree != null && list.gameObject.activeSelf)
            {
                Rebuild();
            }
        }

        #endregion


        private void OnDestroy()
        {
            LaunchSiteTree.Unsubscribe(OnListChanged);
            foreach (GameObject item in created)
            {
                if (item != null)
                {
                    Destroy(item);
                }
            }
            created.Clear();
            if (instance == this)
            {
                instance = null;
            }
        }
    }


    /// <summary>
    /// Tracking Station Evolved (Better Tracking) puts its vessel list into the side bar's scroll view two frames after
    /// the tracked objects tab changed, also when KK's launch site tab is open: the launch site list then could not be
    /// scrolled. Only patched when that mod is installed.
    /// </summary>
    [HarmonyLib.HarmonyPatch]
    internal static class TrackingStationEvolvedScrollPatch
    {
        private static MethodBase TargetMethod()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type controller = assembly.GetType("BetterTracking.Tracking_Controller", false);
                if (controller != null)
                {
                    return controller.GetMethod("UpdateScrollRect", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                }
            }
            return null;
        }

        private static bool Prepare() => TargetMethod() != null;

        private static void Postfix()
        {
            TrackingStationSiteList.OnScrollContentSet();
        }
    }
}
