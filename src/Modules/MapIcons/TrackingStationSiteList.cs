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
    /// Tracking station: a "Launch Sites" tab next to KSP's "Tracked Objects" tab. It lists the launch sites grouped by
    /// planet, with rows made from KSP's own tracked object rows (TrackingStationWidget): the site's map icon, its name,
    /// its kind (in career games also open or closed) and its position. A click on a planet's row hides or shows its
    /// sites; a click on a site focuses the camera on the planet, turns it so the camera is above the site and opens the
    /// site window. Works with KSP's list and with mods that replace it (e.g. Better Tracking): whatever list the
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
            VerticalLayoutGroup layout = listObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = false;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.spacing = 2f;
            ContentSizeFitter fitter = listObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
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

        private void Rebuild()
        {
            for (int i = list.childCount - 1; i >= 0; i--)
            {
                GameObject old = list.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }
            bool career = CareerUtils.isCareerGame;

            // the sites by planet, in KSP's planet order, sorted by name
            Dictionary<CelestialBody, List<KKLaunchSite>> sitesByBody = new Dictionary<CelestialBody, List<KKLaunchSite>>();
            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                if (site == null || site.body == null || (career && site.LaunchSiteIsHidden && !site.isOpen))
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

            // a temporary inactive parent: the rows' KSP component is removed before it wakes up
            GameObject holder = new GameObject("KK_RowHolder");
            holder.SetActive(false);
            try
            {
                foreach (CelestialBody body in FlightGlobals.Bodies)
                {
                    if (!sitesByBody.TryGetValue(body, out List<KKLaunchSite> sites))
                    {
                        continue;
                    }
                    sites.Sort((a, b) => string.Compare(a.LaunchSiteName, b.LaunchSiteName, StringComparison.OrdinalIgnoreCase));
                    bool collapsed = collapsedBodies.Contains(body.name);
                    AddBodyRow(holder.transform, body, sites.Count, collapsed);
                    if (collapsed)
                    {
                        continue;
                    }
                    foreach (KKLaunchSite site in sites)
                    {
                        AddSiteRow(holder.transform, site, career);
                    }
                }
            }
            finally
            {
                Destroy(holder);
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
        private Row NewRow(Transform holder, string objectName)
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
            row.gameObject.transform.SetParent(list, false);
            if (row.toggle != null)
            {
                row.toggle.onValueChanged.RemoveAllListeners();
                row.toggle.group = null;
                row.toggle.isOn = false;
            }
            return row;
        }


        private void AddBodyRow(Transform holder, CelestialBody body, int count, bool collapsed)
        {
            Row row = NewRow(holder, "KK_Body_" + body.name);
            SetText(row.name, body.bodyDisplayName.LocalizeRemoveGender());
            if (row.name != null)
            {
                row.name.fontStyle |= FontStyles.Bold;
            }
            SetText(row.status, count + ((count == 1) ? " launch site" : " launch sites"));
            SetText(row.info, collapsed ? "Hidden, click to show" : string.Empty);
            if (row.icon != null)
            {
                row.icon.enabled = false;
            }
            string bodyName = body.name;
            AddClick(row, () =>
            {
                if (!collapsedBodies.Remove(bodyName))
                {
                    collapsedBodies.Add(bodyName);
                }
                Rebuild();
            });
        }


        private void AddSiteRow(Transform holder, KKLaunchSite site, bool career)
        {
            Row row = NewRow(holder, "KK_Site_" + site.LaunchSiteName);
            if (row.toggle != null)
            {
                row.toggle.group = rowGroup;
            }
            SetText(row.name, site.LaunchSiteName);
            string kind = CategoryName(site.sitecategory);
            if (career)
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
                MapIconDraw.OpenLaunchSite(site);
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
        /// off), so the selection is set afterwards
        /// </summary>
        private void LateUpdate()
        {
            if (selectOnLateUpdate != null)
            {
                selectOnLateUpdate.isOn = true;
                selectOnLateUpdate = null;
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
