using KerbalKonstructs.Core;
using KSP.Localization;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// The launch site list shared by the tracking station tab (TrackingStationSiteList) and the panel of the flight map
    /// and the editors (SiteListPanel): the sites the map filters let through (in the editors those the editor can use),
    /// in a tree like Better Tracking's. Planets at the top
    /// (by distance from the sun); below each planet first its moons (each with its sites), then its own sites (by
    /// name), joined by green lines. The views make the rows; this class makes the groups, the indents and the lines.
    /// </summary>
    internal class LaunchSiteTree
    {
        /// <summary>
        /// Makes a planet's row in parent: the planet, its own count of sites, its moons' count, whether what is below it
        /// is hidden, and the object holding what is below it (to hide or show it, see ToggleCollapsed)
        /// </summary>
        internal delegate GameObject BodyRowMaker(Transform parent, CelestialBody body, int count, int moonCount, bool collapsed, GameObject children);

        /// <summary>
        /// Makes a site's row in parent
        /// </summary>
        internal delegate GameObject SiteRowMaker(Transform parent, KKLaunchSite site);

        // tree layout (like Better Tracking): indent of each level, the line's position and width, its color
        internal const float indent = 12f;
        private const float lineX = 4f;
        private const float lineWidth = 2f;
        private static readonly Color lineColor = new Color(0.8f, 1f, 0f, 1f);

        // planets whose sites and moons are hidden in the lists (for the rest of the game session)
        private static readonly HashSet<string> collapsedBodies = new HashSet<string>();

        private readonly float rowHeight;
        private readonly float spacing;
        private readonly BodyRowMaker bodyRow;
        private readonly SiteRowMaker siteRow;
        private readonly Func<KKLaunchSite, bool> shows;

        private Dictionary<CelestialBody, List<KKLaunchSite>> sitesByBody = new Dictionary<CelestialBody, List<KKLaunchSite>>();

        /// <summary>
        /// The search of the list's view: only the sites with every word of it in their name, group, planet or kind
        /// (e.g. "duna runway"); empty: all
        /// </summary>
        internal string search = string.Empty;

        /// <summary>The order of a planet's sites (by default by name)</summary>
        internal Comparison<KKLaunchSite> order = (a, b) => string.Compare(a.LaunchSiteName, b.LaunchSiteName, StringComparison.OrdinalIgnoreCase);

        /// <summary>The number of sites in the list as it was built last</summary>
        internal int shownCount { get; private set; }

        internal bool Searching => !string.IsNullOrEmpty(search) && search.Trim().Length > 0;

        /// <param name="shows">the sites in the list (by default those the map filters let through)</param>
        internal LaunchSiteTree(float rowHeight, float spacing, BodyRowMaker bodyRow, SiteRowMaker siteRow, Func<KKLaunchSite, bool> shows = null)
        {
            this.rowHeight = rowHeight;
            this.spacing = spacing;
            this.bodyRow = bodyRow;
            this.siteRow = siteRow;
            this.shows = shows ?? MapIconDraw.ShowsLaunchSite;
        }


        #region updates

        /// <summary>
        /// Calls changed when what the lists show may have changed: the map filters (MapIconManager.OnFiltersChanged),
        /// a site added, removed, opened or closed, KK's launch site or a default launch site
        /// (LaunchSiteManager.OnLaunchSitesChanged)
        /// </summary>
        internal static void Subscribe(Action changed)
        {
            MapIconManager.OnFiltersChanged += changed;
            LaunchSiteManager.OnLaunchSitesChanged += changed;
        }


        internal static void Unsubscribe(Action changed)
        {
            MapIconManager.OnFiltersChanged -= changed;
            LaunchSiteManager.OnLaunchSitesChanged -= changed;
        }

        #endregion


        #region tree

        /// <summary>
        /// Removes the list's content and builds it again
        /// </summary>
        internal void Build(Transform list)
        {
            for (int i = list.childCount - 1; i >= 0; i--)
            {
                GameObject old = list.GetChild(i).gameObject;
                old.SetActive(false);
                UnityEngine.Object.Destroy(old);
            }

            sitesByBody = new Dictionary<CelestialBody, List<KKLaunchSite>>();
            shownCount = 0;
            string[] words = Searching ? search.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) : null;
            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                if (site == null || site.body == null || !shows(site) || (words != null && !Matches(site, words)))
                {
                    continue;
                }
                shownCount++;
                if (!sitesByBody.TryGetValue(site.body, out List<KKLaunchSite> sites))
                {
                    sites = new List<KKLaunchSite>();
                    sitesByBody.Add(site.body, sites);
                }
                sites.Add(site);
            }
            foreach (List<KKLaunchSite> sites in sitesByBody.Values)
            {
                sites.Sort(order);
            }

            // the planets at the top (the sun's own sites first), their moons below them
            CelestialBody sun = (FlightGlobals.Bodies.Count > 0) ? FlightGlobals.Bodies[0] : null;
            if (sun == null)
            {
                return;
            }
            if (OwnSites(sun).Count > 0)
            {
                AddBodyGroup(list, sun, false);
            }
            foreach (CelestialBody planet in Ordered(sun.orbitingBodies))
            {
                if (CountSites(planet) > 0)
                {
                    AddBodyGroup(list, planet, true);
                }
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
        /// A planet's row and, below it and indented, its moons (each with what is below them) and its sites
        /// </summary>
        private void AddBodyGroup(Transform parent, CelestialBody body, bool withMoons)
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
            // while searching, the planets show what was found below them
            bool collapsed = !Searching && collapsedBodies.Contains(body.name);
            children.SetActive(!collapsed);
            GameObject header = bodyRow(group.transform, body, sites.Count, CountSites(body) - sites.Count, collapsed, children);
            header.transform.SetAsFirstSibling();
            SetHeight(header, rowHeight);

            // like Better Tracking: the moons first (each can be hidden with its row), then the planet's own sites
            int total = sites.Count + moons.Count;
            int index = 0;
            foreach (CelestialBody moon in moons)
            {
                GameObject slot = NewSlot(children.transform, ++index == total);
                AddBodyGroup(slot.transform, moon, true);
            }
            foreach (KKLaunchSite site in sites)
            {
                GameObject slot = NewSlot(children.transform, ++index == total);
                SetHeight(siteRow(slot.transform, site), rowHeight);
            }
        }


        /// <summary>
        /// Rows get their height from a LayoutElement
        /// </summary>
        private static void SetHeight(GameObject row, float height)
        {
            LayoutElement layout = row.GetComponent<LayoutElement>() ?? row.AddComponent<LayoutElement>();
            if (layout.preferredHeight <= 0f)
            {
                layout.preferredHeight = height;
            }
            layout.minHeight = Mathf.Max(layout.minHeight, layout.preferredHeight);
        }


        private static GameObject NewGroup(Transform parent, string objectName, float left)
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
        /// Rows and groups get their height from their content, the full width
        /// </summary>
        internal static void ConfigureLayout(VerticalLayoutGroup layout)
        {
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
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


        /// <summary>
        /// Hides or shows what is below a planet; returns whether it is hidden now
        /// </summary>
        /// <summary>
        /// Every body with sites collapsed: only the planets' rows show (rebuild the list to apply it)
        /// </summary>
        internal static void CollapseAll()
        {
            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                for (CelestialBody body = site?.body; body != null && body != FlightGlobals.Bodies[0]; body = body.referenceBody)
                {
                    collapsedBodies.Add(body.name);
                    if (body.referenceBody == body)
                    {
                        break;
                    }
                }
            }
        }


        /// <summary>
        /// Shows what is below a planet (and, for a moon, below the planet it belongs to) when the list is built next
        /// </summary>
        internal static void Expand(CelestialBody body)
        {
            for (; body != null && body != FlightGlobals.Bodies[0]; body = body.referenceBody)
            {
                collapsedBodies.Remove(body.name);
                if (body.referenceBody == body)
                {
                    break;
                }
            }
        }


        internal static bool ToggleCollapsed(CelestialBody body, GameObject children)
        {
            // by what is shown (while searching, a collapsed planet shows what was found below it)
            bool hide = children.activeSelf;
            if (hide)
            {
                collapsedBodies.Add(body.name);
            }
            else
            {
                collapsedBodies.Remove(body.name);
            }
            children.SetActive(!hide);
            return hide;
        }

        #endregion


        #region texts

        /// <summary>
        /// Every word in the site's name, group, planet or kind (the words in lower case)
        /// </summary>
        private static bool Matches(KKLaunchSite site, string[] words)
        {
            string text = (site.LaunchSiteName + " " + ((site.staticInstance != null) ? site.staticInstance.Group : string.Empty) + " "
                + site.body.bodyDisplayName.LocalizeRemoveGender() + " " + CategoryName(site.sitecategory)).ToLowerInvariant();
            foreach (string word in words)
            {
                if (!text.Contains(word))
                {
                    return false;
                }
            }
            return true;
        }

        internal const string hiddenText = "Hidden, click to show";


        /// <summary>
        /// Like Better Tracking: the planet's own count, (+ the moons' count)
        /// </summary>
        internal static string CountText(int count, int moonCount)
        {
            return (moonCount > 0) ? count + " (+" + moonCount + ")" : count.ToString();
        }


        /// <summary>
        /// The site's kind, in career games with open or closed
        /// </summary>
        internal static string KindText(KKLaunchSite site)
        {
            string kind = CategoryName(site.sitecategory);
            if (CareerUtils.isCareerGame)
            {
                kind += site.isOpen ? ", open" : ", closed";
            }
            return kind;
        }


        internal static string PositionText(KKLaunchSite site)
        {
            GetPosition(site, out double latitude, out double longitude);
            double shownLongitude = (longitude < 0) ? longitude + 360 : longitude;
            return "Lat. " + latitude.ToString("#0.00") + " / Lon. " + shownLongitude.ToString("#0.00");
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


        internal static void GetPosition(KKLaunchSite site, out double latitude, out double longitude)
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
        /// The site's map icon as a sprite, and its color (amber when open, grey when closed)
        /// </summary>
        internal static Sprite SiteIcon(KKLaunchSite site, out Color color)
        {
            color = MapIconTextures.IsOpen(site.isOpen) ? MapIconTextures.openColor : MapIconTextures.closedColor;
            Texture2D texture = MapIconTextures.ForLaunchSite(site) as Texture2D;
            if (texture == null)
            {
                return null;
            }
            if (!siteSprites.TryGetValue(texture, out Sprite sprite) || sprite == null)
            {
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                siteSprites[texture] = sprite;
            }
            return sprite;
        }

        private static readonly Dictionary<Texture2D, Sprite> siteSprites = new Dictionary<Texture2D, Sprite>();

        #endregion


        #region click

        /// <summary>
        /// A click on a site: the camera above the site, the site window right of the screen's center (where the site is)
        /// </summary>
        internal static void SelectSite(KKLaunchSite site)
        {
            GetPosition(site, out double latitude, out double longitude);
            FocusSite(site.body, latitude, longitude);
            MapIconDraw.OpenLaunchSite(site, true);
        }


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
    }


    /// <summary>
    /// Left clicks on a row of a launch site list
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
