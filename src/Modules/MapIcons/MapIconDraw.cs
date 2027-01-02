using FinePrint;
using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using KerbalKonstructs.Utilities;
using KSP.UI.Screens.Mapview;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// Shows KK's launch sites, tracking stations and recovery bases on the map as KSP map icons (MapNode), the way KSP
    /// shows its own KSC and launch sites. KSP draws them batched with the other map icons, fades them behind planets,
    /// shows their captions on hover and pins them with the right mouse button; a left click opens KK's site menu.
    /// KSP only reports right clicks on map icons that don't block input (MapNode.OnClick), so left clicks are detected
    /// here: the left mouse button released while KSP marks the icon as hovered.
    /// Sites on every planet are shown once the camera is close enough to their planet.
    /// KSP's own launch sites (Making History, the Island Airfield, ...) are KK launch sites too: KSP's icon (SiteNode) is
    /// hidden and KK's shown, so they look the same and follow the filters of the map icon toolbar. The KSC's icon is hidden
    /// too: its launch pad and runway have KK's icons. A site of KSP that KK doesn't have keeps its icon, with the same
    /// distance and behind-the-planet rules.
    /// One instance per scene, created when the map view is entered.
    /// </summary>
    internal class MapIconDraw : MonoBehaviour
    {
        // MapNode copies GameSettings.MAPNODE_BEHINDBODY_OPACITY into this private field when it is created
        private static readonly FieldInfo behindBodyOpacityField = typeof(MapNode).GetField("behindBodyOpacity", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// The opacity of map icons behind a planet (0 hidden, 1 shown): KSP's own public setting
        /// GameSettings.MAPNODE_BEHINDBODY_OPACITY, set with the slider of the map icon toolbar, so KK's and KSP's icons
        /// behave the same. Map icons that already exist get a new value through reflection, new ones read the setting.
        /// SaveBehindBodyOpacity writes it to settings.cfg.
        /// </summary>
        internal static float BehindBodyOpacity
        {
            get
            {
                return GameSettings.MAPNODE_BEHINDBODY_OPACITY;
            }
            set
            {
                float opacity = Mathf.Clamp01(value);
                GameSettings.MAPNODE_BEHINDBODY_OPACITY = opacity;
                if (behindBodyOpacityField == null)
                {
                    return;
                }
                foreach (MapNode node in MapNode.AllMapNodes)
                {
                    if (node != null)
                    {
                        behindBodyOpacityField.SetValue(node, opacity);
                    }
                }
            }
        }

        /// <summary>
        /// At 0 site icons behind a planet are switched off completely: KSP would still show them while hovered
        /// </summary>
        internal static bool HideBehindBody => BehindBodyOpacity <= 0.001f;

        internal static void SaveBehindBodyOpacity()
        {
            GameSettings.SaveSettings();
        }

        // icons of a planet are shown while the camera is closer than this many planet radii
        // (the distance the old icons used: 12800 / z * R / 600000 > 15)
        private const double showDistanceInRadii = 8.5;

        private static MapIconDraw instance = null;
        private static readonly FieldInfo imageField = typeof(MapNode).GetField("img", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Dictionary<Texture, Sprite> sprites = new Dictionary<Texture, Sprite>();

        private enum SiteKind
        {
            LaunchSite,
            TrackingStation,
            RecoveryBase
        }

        /// <summary>
        /// One KK site on the map
        /// </summary>
        private class SiteIcon
        {
            internal SiteKind kind;
            internal object site;
            internal MapNode node;
            internal Image image;
            internal KKLaunchSite launchSite;
            internal StaticInstance groundStation;
            internal CustomSpaceCenter spaceCenter;
        }

        private readonly Dictionary<object, SiteIcon> icons = new Dictionary<object, SiteIcon>();
        private readonly List<SiteIcon> iconList = new List<SiteIcon>();

        // KSP's site icons that stay (sites KK doesn't have) and open KK's menu for their waypoint, and KK's visibility
        // handlers of all of KSP's site icons
        private readonly Dictionary<MapNode, Waypoint> stockOtherSites = new Dictionary<MapNode, Waypoint>();
        private readonly Dictionary<MapNode, Callback<MapNode, MapNode.IconData>> stockVisibleHandlers = new Dictionary<MapNode, Callback<MapNode, MapNode.IconData>>();


        #region map view

        /// <summary>
        /// Map view (or tracking station) entered: create the icons of new sites
        /// </summary>
        internal static void OnMapEntered()
        {
            if (instance == null)
            {
                instance = new GameObject("KK_MapIcons").AddComponent<MapIconDraw>();
            }
            instance.Sync();
        }


        private void Sync()
        {
            HookStockSites();

            HashSet<object> current = new HashSet<object>();

            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                if (site == null || site.staticInstance == null || site.body == null)
                {
                    continue;
                }
                current.Add(site);
                AddIcon(site, SiteKind.LaunchSite);
            }

            foreach (StaticInstance staticInstance in StaticDatabase.allStaticInstances)
            {
                if (!IsTrackingStation(staticInstance))
                {
                    continue;
                }
                current.Add(staticInstance);
                AddIcon(staticInstance, SiteKind.TrackingStation);
            }

            foreach (CustomSpaceCenter spaceCenter in SpaceCenterManager.spaceCenters)
            {
                if (spaceCenter == null || spaceCenter.staticInstance == null || spaceCenter.staticInstance.CelestialBody == null)
                {
                    continue;
                }
                current.Add(spaceCenter);
                AddIcon(spaceCenter, SiteKind.RecoveryBase);
            }

            // sites that no longer exist
            for (int i = iconList.Count - 1; i >= 0; i--)
            {
                SiteIcon icon = iconList[i];
                if (!current.Contains(icon.site))
                {
                    RemoveIcon(icon);
                }
            }
        }


        private static bool IsTrackingStation(StaticInstance staticInstance)
        {
            if (staticInstance == null || staticInstance.CelestialBody == null)
            {
                return false;
            }
            if (staticInstance.facilityType != KKFacilityType.GroundStation && staticInstance.facilityType != KKFacilityType.TrackingStation)
            {
                return false;
            }
            if (staticInstance.Group == "KSCUpgrades" || staticInstance.myFacilities.Count == 0)
            {
                return false;
            }
            GroundStation station = staticInstance.myFacilities[0] as GroundStation;
            return (station != null && station.TrackingShort != 0f);
        }


        private void AddIcon(object site, SiteKind kind)
        {
            if (icons.ContainsKey(site))
            {
                return;
            }
            SiteIcon icon = new SiteIcon { kind = kind, site = site };
            switch (kind)
            {
                case SiteKind.LaunchSite:
                    icon.launchSite = (KKLaunchSite)site;
                    break;
                case SiteKind.TrackingStation:
                    icon.groundStation = (StaticInstance)site;
                    break;
                case SiteKind.RecoveryBase:
                    icon.spaceCenter = (CustomSpaceCenter)site;
                    break;
            }

            MapNode node = MapNode.Create("KK_" + kind + "_" + GetName(icon), Color.white, (int)MapIconTextures.iconSize, true, true, false);
            node.OnUpdateVisible += delegate (MapNode n, MapNode.IconData data) { UpdateVisible(icon, data); };
            node.OnUpdatePosition += delegate (MapNode n) { return ScaledSpace.LocalToScaledSpace(GetWorldPosition(icon)); };
            node.OnUpdateCaption += delegate (MapNode n, MapNode.CaptionData data) { UpdateCaption(icon, data); };
            node.OnUpdateType += delegate (MapNode n, MapNode.TypeData data) { data.oType = MapObject.ObjectType.Site; data.sType = MapNode.SiteType.LaunchSite; };
            icon.node = node;

            icons.Add(site, icon);
            iconList.Add(icon);
        }


        private void RemoveIcon(SiteIcon icon)
        {
            icons.Remove(icon.site);
            iconList.Remove(icon);
            if (icon.node != null)
            {
                icon.node.Terminate();
            }
        }


        /// <summary>
        /// KSP's own site icons: those of a KK launch site are hidden, KK's icon is shown instead, and so is the KSC's (KK has
        /// its launch pad and runway). KSP shows sites at any distance, so the ones KK doesn't have get the same distance and
        /// behind-the-planet rules as KK's icons.
        /// </summary>
        private void HookStockSites()
        {
            foreach (SiteNode siteNode in FindObjectsOfType<SiteNode>())
            {
                if (siteNode.siteObject == null || siteNode.wayPoint == null || siteNode.wayPoint.node == null)
                {
                    continue;
                }
                MapNode node = siteNode.wayPoint.node;

                if (stockVisibleHandlers.ContainsKey(node))
                {
                    continue;
                }
                // the handlers run after KSP's own visibility handler (added when the node was created)
                Callback<MapNode, MapNode.IconData> visibleHandler;
                string siteName = siteNode.siteObject.GetName();
                if (siteName == "KSC" || HasLaunchSite(siteName))
                {
                    visibleHandler = delegate (MapNode n, MapNode.IconData data) { data.visible = false; };
                }
                else
                {
                    SiteNode stockSite = siteNode;
                    visibleHandler = delegate (MapNode n, MapNode.IconData data)
                    {
                        if (data.visible && stockSite != null && stockSite.siteObject != null)
                        {
                            data.visible = IsShownAt(GetStockSiteBody(stockSite), stockSite.siteObject.GetWorldPos().position);
                        }
                    };
                    stockOtherSites.Add(node, siteNode.wayPoint);
                }
                node.OnUpdateVisible += visibleHandler;
                stockVisibleHandlers.Add(node, visibleHandler);
            }
        }


        /// <summary>
        /// The planet of a stock site: its launch site's planet, the home planet for the KSC
        /// </summary>
        private static CelestialBody GetStockSiteBody(SiteNode siteNode)
        {
            LaunchSite launchSite = siteNode.siteObject as LaunchSite;
            if (launchSite != null && launchSite.Body != null)
            {
                return launchSite.Body;
            }
            return FlightGlobals.GetHomeBody();
        }


        /// <summary>
        /// Whether KK has a launch site with this name that gets an icon
        /// </summary>
        private static bool HasLaunchSite(string name)
        {
            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                if (site != null && site.LaunchSiteName == name)
                {
                    return site.staticInstance != null && site.body != null;
                }
            }
            return false;
        }


        private void LateUpdate()
        {
            for (int i = 0; i < iconList.Count; i++)
            {
                SiteIcon icon = iconList[i];
                if (icon.node == null)
                {
                    continue;
                }
                icon.node.NodeUpdate();
                ApplySprite(icon);
            }

            if (!LeftClicked())
            {
                return;
            }
            // one menu per click: KK's icons first, then KSP's site icons
            for (int i = 0; i < iconList.Count; i++)
            {
                SiteIcon icon = iconList[i];
                if (icon.node != null && icon.node.gameObject.activeSelf && icon.node.Hover)
                {
                    OnClick(icon);
                    return;
                }
            }
            foreach (KeyValuePair<MapNode, Waypoint> entry in stockOtherSites)
            {
                if (entry.Key != null && entry.Key.gameObject.activeSelf && entry.Key.Hover)
                {
                    MapIconSelector.OpenStockSite(entry.Value);
                    return;
                }
            }
        }


        /// <summary>
        /// The left mouse button was released in the map view, not over a window
        /// </summary>
        private static bool LeftClicked()
        {
            if (!Input.GetMouseButtonUp(0) || !MapView.MapIsEnabled || !InputLockManager.IsUnlocked(ControlTypes.MAP_UI))
            {
                return false;
            }
            // map icons that don't block input aren't UI raycast targets, so this is true only over windows
            return (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
        }


        private void OnDestroy()
        {
            foreach (SiteIcon icon in iconList)
            {
                if (icon.node != null)
                {
                    icon.node.Terminate();
                }
            }
            iconList.Clear();
            icons.Clear();

            stockOtherSites.Clear();
            foreach (KeyValuePair<MapNode, Callback<MapNode, MapNode.IconData>> entry in stockVisibleHandlers)
            {
                if (entry.Key != null)
                {
                    entry.Key.OnUpdateVisible -= entry.Value;
                }
            }
            stockVisibleHandlers.Clear();

            if (instance == this)
            {
                instance = null;
            }
        }

        #endregion


        #region icon state

        /// <summary>
        /// KSP picks the picture of a map icon by its type and only replaces it when the type changes: replace it with KK's
        /// </summary>
        private static void ApplySprite(SiteIcon icon)
        {
            if (icon.image == null)
            {
                if (imageField == null || !icon.node.gameObject.activeSelf)
                {
                    return;
                }
                icon.image = imageField.GetValue(icon.node) as Image;
                if (icon.image == null)
                {
                    return;
                }
            }
            Sprite sprite = GetSprite(GetTexture(icon));
            if (sprite != null && icon.image.sprite != sprite)
            {
                icon.image.sprite = sprite;
                icon.image.type = Image.Type.Simple;
                icon.image.preserveAspect = true;
            }
        }


        private static Sprite GetSprite(Texture texture)
        {
            Texture2D texture2D = texture as Texture2D;
            if (texture2D == null)
            {
                return null;
            }
            Sprite sprite;
            if (!sprites.TryGetValue(texture, out sprite) || sprite == null)
            {
                sprite = Sprite.Create(texture2D, new Rect(0, 0, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f));
                sprites[texture] = sprite;
            }
            return sprite;
        }


        private static Texture GetTexture(SiteIcon icon)
        {
            switch (icon.kind)
            {
                case SiteKind.LaunchSite:
                    return MapIconTextures.ForLaunchSite(icon.launchSite);
                case SiteKind.TrackingStation:
                    return MapIconTextures.TrackingStation;
                default:
                    return MapIconTextures.RecoveryBase;
            }
        }


        private static CelestialBody GetBody(SiteIcon icon)
        {
            switch (icon.kind)
            {
                case SiteKind.LaunchSite:
                    return icon.launchSite.body;
                case SiteKind.TrackingStation:
                    return icon.groundStation.CelestialBody;
                default:
                    return icon.spaceCenter.staticInstance.CelestialBody;
            }
        }


        private static StaticInstance GetInstance(SiteIcon icon)
        {
            switch (icon.kind)
            {
                case SiteKind.LaunchSite:
                    return icon.launchSite.staticInstance;
                case SiteKind.TrackingStation:
                    return icon.groundStation;
                default:
                    return icon.spaceCenter.staticInstance;
            }
        }


        private static Vector3d GetWorldPosition(SiteIcon icon)
        {
            StaticInstance staticInstance = GetInstance(icon);
            return GetBody(icon).GetWorldSurfacePosition(staticInstance.RefLatitude, staticInstance.RefLongitude, staticInstance.RadiusOffset);
        }


        private static string GetName(SiteIcon icon)
        {
            switch (icon.kind)
            {
                case SiteKind.LaunchSite:
                    if (icon.launchSite.LaunchSiteName == "Runway")
                    {
                        return "KSC Runway";
                    }
                    if (icon.launchSite.LaunchSiteName == "LaunchPad")
                    {
                        return "KSC LaunchPad";
                    }
                    if (icon.launchSite.isStockSite && PSystemSetup.Instance != null)
                    {
                        // KSP's name for it, as its own icon had: "Desert Airfield" instead of "Desert_Airfield"
                        string displayName = PSystemSetup.Instance.GetLaunchSiteDisplayName(icon.launchSite.LaunchSiteName);
                        if (!string.IsNullOrEmpty(displayName))
                        {
                            return displayName;
                        }
                    }
                    return icon.launchSite.LaunchSiteName;
                case SiteKind.TrackingStation:
                    return "Tracking Station";
                default:
                    if (icon.spaceCenter.isFromFacility)
                    {
                        KKFacility facility = icon.spaceCenter.staticInstance.GetFacility(KKFacilityType.RecoveryBase);
                        return (facility != null) ? facility.FacilityName : icon.spaceCenter.SpaceCenterName;
                    }
                    return (icon.spaceCenter.staticInstance.launchSite != null) ? icon.spaceCenter.staticInstance.launchSite.LaunchSiteName : icon.spaceCenter.SpaceCenterName;
            }
        }


        private static bool IsOpen(SiteIcon icon)
        {
            switch (icon.kind)
            {
                case SiteKind.LaunchSite:
                    return icon.launchSite.isOpen;
                case SiteKind.TrackingStation:
                    return ((GroundStation)icon.groundStation.myFacilities[0]).isOpen;
                default:
                    return icon.spaceCenter.isOpen;
            }
        }


        /// <summary>
        /// Whether the toolbar filters, the open state and a hidden group allow the launch site on the map
        /// (also used by the tracking station's launch site list)
        /// </summary>
        internal static bool ShowsLaunchSite(KKLaunchSite site)
        {
            KerbalKonstructs kk = KerbalKonstructs.instance;
            bool career = MiscUtils.isCareerGame();
            bool isOpen = site.isOpen;
            if (career && ((isOpen && !kk.mapShowOpen) || (!isOpen && !kk.mapShowClosed)))
            {
                return false;
            }
            return ShowsCategory(site.sitecategory) && !(career && site.LaunchSiteIsHidden && !isOpen);
        }


        /// <summary>
        /// Whether the toolbar filter of the launch site category is on
        /// </summary>
        internal static bool ShowsCategory(LaunchSiteCategory category)
        {
            KerbalKonstructs kk = KerbalKonstructs.instance;
            switch (category)
            {
                case LaunchSiteCategory.RocketPad:
                    return kk.mapShowRocketbases;
                case LaunchSiteCategory.Runway:
                    return kk.mapShowRunways;
                case LaunchSiteCategory.Helipad:
                    return kk.mapShowHelipads;
                case LaunchSiteCategory.Waterlaunch:
                    return kk.mapShowWaterLaunch;
                default:
                    return kk.mapShowOther;
            }
        }


        /// <summary>
        /// Whether the toolbar filters, the open state and hidden groups allow the site on the map
        /// </summary>
        private static bool PassesFilters(SiteIcon icon, bool isOpen)
        {
            KerbalKonstructs kk = KerbalKonstructs.instance;
            bool career = MiscUtils.isCareerGame();
            if (career && ((isOpen && !kk.mapShowOpen) || (!isOpen && !kk.mapShowClosed)))
            {
                return false;
            }

            switch (icon.kind)
            {
                case SiteKind.LaunchSite:
                    if (!ShowsCategory(icon.launchSite.sitecategory))
                    {
                        return false;
                    }
                    // don't show hidden bases when closed
                    return !(career && icon.launchSite.LaunchSiteIsHidden && !isOpen);

                case SiteKind.TrackingStation:
                    if (!kk.mapShowGroundStation)
                    {
                        return false;
                    }
                    GroupCenter group = icon.groundStation.groupCenter;
                    GroundStation station = (GroundStation)icon.groundStation.myFacilities[0];
                    return !(group != null && group.isHidden && (!isOpen || station.OpenCost == 0));

                default:
                    if (!kk.mapShowRecovery)
                    {
                        return false;
                    }
                    GroupCenter centerGroup = icon.spaceCenter.staticInstance.groupCenter;
                    return !(centerGroup != null && centerGroup.isHidden && !isOpen);
            }
        }


        private static void UpdateVisible(SiteIcon icon, MapNode.IconData data)
        {
            data.visible = false;
            if (!MapView.MapIsEnabled || KerbalKonstructs.instance == null || PlanetariumCamera.Camera == null)
            {
                return;
            }

            bool isOpen = IsOpen(icon);
            if (!PassesFilters(icon, isOpen))
            {
                return;
            }

            if (!IsShownAt(GetBody(icon), GetWorldPosition(icon)))
            {
                return;
            }

            data.visible = true;
            bool open = MapIconTextures.IsOpen(isOpen);
            bool tint = (icon.kind != SiteKind.LaunchSite || icon.launchSite.icon == null);
            data.color = open ? (tint ? MapIconTextures.openColor : Color.white) : MapIconTextures.closedColor;
        }


        /// <summary>
        /// Whether a site icon at a position on a planet is shown: only while the camera is near enough to the planet (on
        /// every planet), and not behind the planet when those icons are hidden. KSP fades icons behind a planet
        /// (MAPNODE_BEHINDBODY_OPACITY), but a hidden icon would still pop up when the mouse is over it.
        /// </summary>
        private static bool IsShownAt(CelestialBody body, Vector3d worldPosition)
        {
            if (body == null || PlanetariumCamera.Camera == null)
            {
                return true;
            }
            Vector3d cameraPosition = ScaledSpace.ScaledToLocalSpace(PlanetariumCamera.Camera.transform.position);
            if ((cameraPosition - worldPosition).magnitude > body.Radius * showDistanceInRadii)
            {
                return false;
            }
            if (HideBehindBody && Vector3d.Angle(cameraPosition - worldPosition, body.position - worldPosition) <= 90)
            {
                return false;
            }
            return true;
        }


        private static void UpdateCaption(SiteIcon icon, MapNode.CaptionData data)
        {
            data.Header = GetName(icon);
            // launch sites: only the name
            if (icon.kind == SiteKind.LaunchSite)
            {
                data.captionLine1 = string.Empty;
                return;
            }
            StaticInstance staticInstance = GetInstance(icon);
            double longitude = staticInstance.RefLongitude;
            if (longitude < 0)
            {
                longitude += 360;
            }
            data.captionLine1 = "Lat. " + staticInstance.RefLatitude.ToString("#0.00") + " / Lon. " + longitude.ToString("#0.00");
        }

        #endregion


        #region site menu

        private static void OnClick(SiteIcon icon)
        {
            switch (icon.kind)
            {
                case SiteKind.LaunchSite:
                    OpenLaunchSite(icon.launchSite);
                    break;
                case SiteKind.TrackingStation:
                    FacilityManager.selectedInstance = icon.groundStation;
                    FacilityManager.instance.Open();
                    break;
                default:
                    CustomSpaceCenter spaceCenter = icon.spaceCenter;
                    MapIconSelector.Close();
                    if (spaceCenter.isFromFacility)
                    {
                        MapIconSelector.useLaunchSite = false;
                        MapIconSelector.staticInstance = spaceCenter.staticInstance;
                    }
                    else
                    {
                        MapIconSelector.selectedSite = spaceCenter.staticInstance.launchSite;
                        MapIconSelector.useLaunchSite = true;
                    }
                    MapIconSelector.Open();
                    break;
            }
        }


        /// <param name="rightOfCenter">the window opens right of the screen's center (the camera was focused on the site)
        /// instead of next to the mouse</param>
        internal static void OpenLaunchSite(KKLaunchSite site, bool rightOfCenter = false)
        {
            MapIconSelector.Close();
            MapIconSelector.selectedSite = site;
            MapIconSelector.useLaunchSite = true;
            if (rightOfCenter)
            {
                MapIconSelector.OpenRightOfCenter();
            }
            else
            {
                MapIconSelector.Open();
            }
        }

        #endregion
    }
}
