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

        // planets whose sites are hidden in the list (for the rest of the game session)
        private static readonly HashSet<string> collapsedBodies = new HashSet<string>();

        // KSP's side bar scroll view (SpaceTracking.sideBarScrollRect is private)
        private static readonly FieldInfo scrollField = typeof(SpaceTracking).GetField("sideBarScrollRect", BindingFlags.Instance | BindingFlags.NonPublic);

        private SpaceTracking tracking;
        private ScrollRect scroll;
        private Toggle tab;
        private RectTransform list;
        private ToggleGroup rowGroup;
        // the list the side bar showed before the tab was selected
        private RectTransform previousContent;

        private Toggle selectOnLateUpdate;
        private Toggle releaseOnLateUpdate;
        // the map filters the list was built with
        private int builtFilters = -1;
        private float rowHeight = 50f;
        private float spacing = 2f;

        // tree layout (like Better Tracking): indent of each level, the line's position and width, its color
        private const float indent = 12f;
        private const float lineX = 4f;
        private const float lineWidth = 2f;
        private static readonly Color lineColor = new Color(0.8f, 1f, 0f, 1f);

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
            VerticalLayoutGroup listLayout = list.GetComponent<VerticalLayoutGroup>();
            if (listLayout == null && list.GetComponent<LayoutGroup>() == null)
            {
                listLayout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            }
            if (listLayout != null)
            {
                spacing = listLayout.spacing;
                ConfigureLayout(listLayout);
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
            list.gameObject.SetActive(false);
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


        /// <summary>
        /// Rows and groups get their height from their content (rows from a LayoutElement), the full width
        /// </summary>
        private static void ConfigureLayout(VerticalLayoutGroup layout)
        {
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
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
                Rebuild();
                list.gameObject.SetActive(true);
                scroll.content = list;
                scroll.verticalNormalizedPosition = 1f;
            }
            else
            {
                list.gameObject.SetActive(false);
                // back to the tracked objects: show the list that was shown before (KSP's or a mod's)
                if (tracking.tglTrackedObjects.isOn && previousContent != null && previousContent != tracking.missionsListContainer)
                {
                    previousContent.gameObject.SetActive(true);
                    scroll.content = previousContent;
                }
            }
        }

        #endregion


        #region rows

        /// <summary>
        /// The map filters as bits, to notice changes
        /// </summary>
        private static int FilterState()
        {
            KerbalKonstructs kk = KerbalKonstructs.instance;
            bool[] filters = { kk.mapShowOpen, kk.mapShowClosed, kk.mapShowRocketbases, kk.mapShowRunways, kk.mapShowHelipads, kk.mapShowWaterLaunch, kk.mapShowOther };
            int state = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i])
                {
                    state |= 1 << i;
                }
            }
            return state;
        }


        private Dictionary<CelestialBody, List<KKLaunchSite>> sitesByBody = new Dictionary<CelestialBody, List<KKLaunchSite>>();

        private void Rebuild()
        {
            builtFilters = FilterState();
            for (int i = list.childCount - 1; i >= 0; i--)
            {
                GameObject old = list.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }

            // the sites the map filters let through, by planet, sorted by name
            sitesByBody = new Dictionary<CelestialBody, List<KKLaunchSite>>();
            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                if (site == null || site.body == null || !MapIconDraw.ShowsLaunchSite(site))
                {
                    continue;
                }
                if (!sitesByBody.TryGetValue(site.body, out List<KKLaunchSite> sites))
                {
                    sites = new List<KKLaunchSite>();
                    sitesByBody.Add(site.body, sites);
                }
                sites.Add(site);
            }
            foreach (List<KKLaunchSite> sites in sitesByBody.Values)
            {
                sites.Sort((a, b) => string.Compare(a.LaunchSiteName, b.LaunchSiteName, StringComparison.OrdinalIgnoreCase));
            }

            // a temporary inactive parent: the rows' KSP component is removed before it wakes up
            GameObject holder = new GameObject("KK_RowHolder");
            holder.SetActive(false);
            try
            {
                // the planets at the top (the sun's own sites first), their moons below them
                CelestialBody sun = (FlightGlobals.Bodies.Count > 0) ? FlightGlobals.Bodies[0] : null;
                if (sun == null)
                {
                    return;
                }
                if (OwnSites(sun).Count > 0)
                {
                    AddBodyGroup(list, holder.transform, sun, false);
                }
                foreach (CelestialBody planet in Ordered(sun.orbitingBodies))
                {
                    if (CountSites(planet) > 0)
                    {
                        AddBodyGroup(list, holder.transform, planet, true);
                    }
                }
            }
            finally
            {
                Destroy(holder);
            }
        }


        private List<KKLaunchSite> OwnSites(CelestialBody body)
        {
            return sitesByBody.TryGetValue(body, out List<KKLaunchSite> sites) ? sites : new List<KKLaunchSite>();
        }


        /// <summary>
        /// Sites of the planet and its moons
        /// </summary>
        private int CountSites(CelestialBody body)
        {
            int count = OwnSites(body).Count;
            foreach (CelestialBody moon in body.orbitingBodies)
            {
                if (moon != body)
                {
                    count += CountSites(moon);
                }
            }
            return count;
        }


        private static List<CelestialBody> Ordered(List<CelestialBody> bodies)
        {
            List<CelestialBody> ordered = new List<CelestialBody>(bodies);
            ordered.Sort((a, b) => ((a.orbit != null) ? a.orbit.semiMajorAxis : 0).CompareTo((b.orbit != null) ? b.orbit.semiMajorAxis : 0));
            return ordered;
        }


        /// <summary>
        /// A planet's row and, below it and indented, its sites and its moons (each with what is below them)
        /// </summary>
        private void AddBodyGroup(Transform parent, Transform holder, CelestialBody body, bool withMoons)
        {
            GameObject group = NewGroup(parent, "KK_Group_" + body.name, 0f);

            List<KKLaunchSite> sites = OwnSites(body);
            List<CelestialBody> moons = new List<CelestialBody>();
            if (withMoons)
            {
                foreach (CelestialBody moon in Ordered(body.orbitingBodies))
                {
                    if (moon != body && CountSites(moon) > 0)
                    {
                        moons.Add(moon);
                    }
                }
            }

            GameObject children = NewGroup(group.transform, "KK_Children", 0f);
            bool collapsed = collapsedBodies.Contains(body.name);
            children.SetActive(!collapsed);
            Row header = AddBodyRow(group.transform, holder, body, sites.Count, CountSites(body) - sites.Count, collapsed, children);
            header.gameObject.transform.SetAsFirstSibling();

            int total = sites.Count + moons.Count;
            int index = 0;
            foreach (KKLaunchSite site in sites)
            {
                GameObject slot = NewSlot(children.transform, ++index == total);
                AddSiteRow(slot.transform, holder, site);
            }
            foreach (CelestialBody moon in moons)
            {
                GameObject slot = NewSlot(children.transform, ++index == total);
                AddBodyGroup(slot.transform, holder, moon, true);
            }
        }


        private GameObject NewGroup(Transform parent, string objectName, float left)
        {
            GameObject group = new GameObject(objectName, typeof(RectTransform));
            group.transform.SetParent(parent, false);
            VerticalLayoutGroup layout = group.AddComponent<VerticalLayoutGroup>();
            ConfigureLayout(layout);
            layout.spacing = 0f;
            layout.padding = new RectOffset((int)left, 0, 0, 0);
            return group;
        }


        /// <summary>
        /// A place for one entry below a planet: indented, with the tree line on its left and a short line to the
        /// entry's (first) row. The line runs down the whole slot, in the last slot only to its row.
        /// </summary>
        private GameObject NewSlot(Transform parent, bool last)
        {
            GameObject slot = NewGroup(parent, "KK_Slot", indent);
            ((VerticalLayoutGroup)slot.GetComponent<LayoutGroup>()).padding.top = Mathf.RoundToInt(spacing);

            float rowMiddle = Mathf.Round(spacing) + rowHeight / 2f;
            RectTransform line = NewLine(slot.transform, "KK_Line");
            if (last)
            {
                line.anchorMin = new Vector2(0f, 1f);
                line.anchorMax = new Vector2(0f, 1f);
                line.pivot = new Vector2(0f, 1f);
                line.anchoredPosition = new Vector2(lineX, 0f);
                line.sizeDelta = new Vector2(lineWidth, rowMiddle + lineWidth / 2f);
            }
            else
            {
                line.anchorMin = new Vector2(0f, 0f);
                line.anchorMax = new Vector2(0f, 1f);
                line.pivot = new Vector2(0f, 0.5f);
                line.offsetMin = new Vector2(lineX, 0f);
                line.offsetMax = new Vector2(lineX + lineWidth, 0f);
            }
            RectTransform branch = NewLine(slot.transform, "KK_Branch");
            branch.anchorMin = new Vector2(0f, 1f);
            branch.anchorMax = new Vector2(0f, 1f);
            branch.pivot = new Vector2(0f, 0.5f);
            branch.anchoredPosition = new Vector2(lineX, -rowMiddle);
            branch.sizeDelta = new Vector2(indent - lineX, lineWidth);
            return slot;
        }


        private static RectTransform NewLine(Transform parent, string objectName)
        {
            GameObject line = new GameObject(objectName, typeof(RectTransform));
            line.transform.SetParent(parent, false);
            line.AddComponent<LayoutElement>().ignoreLayout = true;
            Image image = line.AddComponent<Image>();
            image.color = lineColor;
            image.raycastTarget = false;
            return (RectTransform)line.transform;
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
        private Row NewRow(Transform parent, Transform holder, string objectName)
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
            LayoutElement layout = row.gameObject.GetComponent<LayoutElement>() ?? row.gameObject.AddComponent<LayoutElement>();
            if (layout.preferredHeight <= 0f)
            {
                layout.preferredHeight = rowHeight;
            }
            layout.minHeight = Mathf.Max(layout.minHeight, layout.preferredHeight);
            if (row.toggle != null)
            {
                row.toggle.onValueChanged.RemoveAllListeners();
                row.toggle.group = null;
                row.toggle.isOn = false;
            }
            return row;
        }


        private Row AddBodyRow(Transform parent, Transform holder, CelestialBody body, int count, int moonCount, bool collapsed, GameObject children)
        {
            Row row = NewRow(parent, holder, "KK_Body_" + body.name);
            SetText(row.name, body.bodyDisplayName.LocalizeRemoveGender());
            if (row.name != null)
            {
                row.name.fontStyle |= FontStyles.Bold;
            }
            // like Better Tracking: the planet's own count, (+ the moons' count)
            SetText(row.status, (moonCount > 0) ? count + " (+" + moonCount + ")" : count.ToString());
            SetText(row.info, collapsed ? "Hidden, click to show" : string.Empty);
            if (row.icon != null)
            {
                Sprite picture = BodyThumbnails.Get(body);
                row.icon.sprite = picture;
                row.icon.enabled = picture != null;
                row.icon.color = Color.white;
                row.icon.preserveAspect = true;
            }
            string bodyName = body.name;
            TextMeshProUGUI info = row.info;
            Toggle toggle = row.toggle;
            AddClick(row, () =>
            {
                // a planet row isn't selected: its toggle goes off again after KSP's toggle handled the click
                releaseOnLateUpdate = toggle;
                bool hide = !collapsedBodies.Contains(bodyName);
                if (hide)
                {
                    collapsedBodies.Add(bodyName);
                }
                else
                {
                    collapsedBodies.Remove(bodyName);
                }
                children.SetActive(!hide);
                SetText(info, hide ? "Hidden, click to show" : string.Empty);
            });
            return row;
        }


        private void AddSiteRow(Transform parent, Transform holder, KKLaunchSite site)
        {
            Row row = NewRow(parent, holder, "KK_Site_" + site.LaunchSiteName);
            if (row.toggle != null)
            {
                row.toggle.group = rowGroup;
            }
            SetText(row.name, site.LaunchSiteName);
            string kind = CategoryName(site.sitecategory);
            if (CareerUtils.isCareerGame)
            {
                kind += site.isOpen ? ", open" : ", closed";
            }
            SetText(row.status, kind);
            GetPosition(site, out double latitude, out double longitude);
            double shownLongitude = (longitude < 0) ? longitude + 360 : longitude;
            SetText(row.info, "Lat. " + latitude.ToString("#0.00") + " / Lon. " + shownLongitude.ToString("#0.00"));

            if (row.icon != null)
            {
                Texture texture = MapIconTextures.ForLaunchSite(site);
                Texture2D texture2D = texture as Texture2D;
                if (texture2D != null)
                {
                    row.icon.sprite = Sprite.Create(texture2D, new Rect(0, 0, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f));
                    row.icon.preserveAspect = true;
                    row.icon.color = MapIconTextures.IsOpen(site.isOpen) ? MapIconTextures.openColor : MapIconTextures.closedColor;
                }
            }

            Toggle toggle = row.toggle;
            AddClick(row, () =>
            {
                selectOnLateUpdate = toggle;
                FocusSite(site.body, latitude, longitude);
                // the camera now shows the site in the middle of the screen: the window opens right of it
                MapIconDraw.OpenLaunchSite(site, true);
            });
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


        private static string CategoryName(LaunchSiteCategory category)
        {
            switch (category)
            {
                case LaunchSiteCategory.RocketPad:
                    return "Rocket pad";
                case LaunchSiteCategory.Runway:
                    return "Runway";
                case LaunchSiteCategory.Helipad:
                    return "Helipad";
                case LaunchSiteCategory.Waterlaunch:
                    return "Water launch site";
                default:
                    return "Launch site";
            }
        }


        private static void GetPosition(KKLaunchSite site, out double latitude, out double longitude)
        {
            if (site.staticInstance != null)
            {
                latitude = site.staticInstance.RefLatitude;
                longitude = site.staticInstance.RefLongitude;
            }
            else
            {
                latitude = site.refLat;
                longitude = site.refLon;
            }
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
            if (list != null && list.gameObject.activeSelf && FilterState() != builtFilters)
            {
                Rebuild();
            }
        }

        #endregion


        #region camera

        /// <summary>
        /// Focuses the map camera on the planet and turns it so it looks straight down at the given position.
        /// KSP's map camera sits on the pivot's back axis, the pivot turned by the heading (plus the frame's rotation)
        /// around the up axis and then by the pitch around its right axis.
        /// </summary>
        internal static void FocusSite(CelestialBody body, double latitude, double longitude)
        {
            PlanetariumCamera camera = PlanetariumCamera.fetch;
            if (camera == null || body == null)
            {
                return;
            }
            MapObject target = camera.targets.Find(mapObject => mapObject != null && mapObject.type == MapObject.ObjectType.CelestialBody && mapObject.celestialBody == body);
            if (target != null && camera.target != target)
            {
                camera.SetTarget(target);
            }
            Vector3 direction = ((Vector3)(body.GetWorldSurfacePosition(latitude, longitude, 0) - body.position)).normalized;
            float heading = Mathf.Atan2(-direction.x, -direction.z) * Mathf.Rad2Deg - (float)Planetarium.InverseRotAngle;
            camera.camHdg = heading * Mathf.Deg2Rad;
            camera.camPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)), camera.minPitch, camera.maxPitch);
            camera.SetDistance(Mathf.Max(camera.minDistance, (float)(body.Radius * ScaledSpace.InverseScaleFactor * 3)));
        }

        #endregion


        private void OnDestroy()
        {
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
    /// Left clicks on a row of the launch site list
    /// </summary>
    internal class KKRowClick : MonoBehaviour, IPointerClickHandler
    {
        internal Action action;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                action?.Invoke();
            }
        }
    }
}
