using KerbalKonstructs.Core;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Career launch site editor: gives the static being placed in the career placement editor a launch site, or
    /// renames, retypes or removes its site. Only what makes sense in a running career game: name, category, site
    /// type and the Space Center camera view (as in the full launch site editor). Size and mass limits and the launch pad transform come from the model; the site is open and free
    /// (the mod that placed the static handles any cost); costs, hiding and ILS are left to the full launch site editor.
    /// Uses the same LaunchSiteManager functions as the API (AddLaunchSiteToStatic, RenameLaunchSite, ...).
    /// The site is saved with the static in the save game.
    /// </summary>
    internal class CareerLaunchSiteEditor : KKEditorWindow
    {
        private static CareerLaunchSiteEditor _instance = null;
        internal static CareerLaunchSiteEditor instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new CareerLaunchSiteEditor();
                }
                return _instance;
            }
        }

        protected override string WindowName => "CareerLaunchSiteEditor";
        protected override string WindowTitle => "Launch Site";
        protected override float WindowWidth => 360f;
        protected override Vector2 DefaultPosition => new Vector2(0.62f, 0.5f);

        private const float fieldWidth = 200f;

        private StaticInstance staticInstance = null;
        private string siteName = "";
        private LaunchSiteCategory category = LaunchSiteCategory.RocketPad;
        private SiteType siteType = SiteType.VAB;
        // the Space Center camera's view, relative to the static (zero: none, chosen automatically, see SiteCameraView)
        private Vector3 cameraPosition = Vector3.zero;
        private Vector3 cameraDirection = Vector3.zero;
        private Texture2D cameraPreview = null;


        /// <summary>
        /// Can the static get a launch site here: it has one already, or its model knows where vessels spawn
        /// </summary>
        internal static bool CanEdit(StaticInstance instance)
        {
            return instance != null && (instance.hasLauchSites || !string.IsNullOrEmpty(instance.model.DefaultLaunchPadTransform));
        }


        internal void Open(StaticInstance instance)
        {
            if (!CanEdit(instance))
            {
                return;
            }
            DismissDialog();
            staticInstance = instance;
            ReadSettings();
            Build();
        }


        public override void Close()
        {
            DismissDialog();
        }


        protected override void OnUpdate()
        {
            // the static was deselected, destroyed or the placement editor closed
            if (MapView.MapIsEnabled || staticInstance == null || CareerEditor.selectedInstance != staticInstance || !CareerEditor.instance.IsOpen())
            {
                Close();
            }
        }


        private bool HasSite => staticInstance != null && staticInstance.hasLauchSites && staticInstance.launchSite != null;


        private void ReadSettings()
        {
            if (HasSite)
            {
                KKLaunchSite site = staticInstance.launchSite;
                siteName = site.LaunchSiteName;
                category = site.sitecategory;
                siteType = site.LaunchSiteType;
                cameraPosition = site.CameraPosition;
                cameraDirection = site.CameraDirection;
            }
            else
            {
                siteName = LaunchSiteManager.GetUniqueLaunchSiteName(staticInstance.model.title);
                category = LaunchSiteCategory.RocketPad;
                siteType = SiteType.VAB;
                cameraPosition = cameraDirection = Vector3.zero;
            }
            cameraPreview = null;
        }


        /// <summary>
        /// Picking a pad or runway also picks the editor it launches from (the type can still be changed)
        /// </summary>
        private void SetCategory(LaunchSiteCategory value)
        {
            category = value;
            if (value == LaunchSiteCategory.RocketPad)
            {
                siteType = SiteType.VAB;
            }
            else if (value == LaunchSiteCategory.Runway)
            {
                siteType = SiteType.SPH;
            }
        }


        protected override void CreateContent()
        {
            content.Add(new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(), GoldLabel(delegate { return staticInstance.model.title; }), new DialogGUIFlexibleSpace()));

            content.Add(TextRow("Site name:", delegate { return siteName; }, delegate (string s) { siteName = s; }, 60, fieldWidth));
            Separator();
            content.Add(CategoryRow(delegate { return category; }, SetCategory));
            content.Add(SiteTypeRow(delegate { return siteType; }, delegate (SiteType t) { siteType = t; }));

            Separator();
            DialogGUIButton viewButton = new DialogGUIButton("Save camera view", SaveCameraView, 140f, itemHeight, false);
            viewButton.tooltipText = "The space center scene starts with the current camera's position and direction at this site";
            DialogGUIButton clearViewButton = new DialogGUIButton("Clear", ClearCameraView, delegate { return cameraDirection != Vector3.zero; }, 60f, itemHeight, false);
            clearViewButton.tooltipText = "No saved view: the camera faces the site and shows as many of its group's buildings as possible";
            content.Add(new DialogGUIHorizontalLayout(Label(delegate { return cameraDirection != Vector3.zero ? "Camera view: saved" : "Camera view: automatic"; }), new DialogGUIFlexibleSpace(), viewButton, clearViewButton));

            Separator();
            if (HasSite)
            {
                DialogGUIButton saveButton = new DialogGUIButton("Save", delegate { SaveSite(); }, delegate { return !string.IsNullOrEmpty(siteName); }, 110f, itemHeight, false);
                saveButton.tooltipText = "Save the name, category and type of the launch site";
                DialogGUIButton removeButton = new DialogGUIButton("Remove site", delegate { RemoveSite(); }, 110f, itemHeight, false);
                removeButton.tooltipText = "Remove the launch site; the building stays";
                content.Add(new DialogGUIHorizontalLayout(saveButton, new DialogGUIFlexibleSpace(), removeButton, new DialogGUIButton("Cancel", Close, 80f, itemHeight, false)));
            }
            else
            {
                DialogGUIButton addButton = new DialogGUIButton("Add launch site", delegate { AddSite(); }, delegate { return !string.IsNullOrEmpty(siteName); }, 150f, itemHeight, false);
                addButton.tooltipText = "Vessels can be launched from this building once it is placed";
                content.Add(new DialogGUIHorizontalLayout(addButton, new DialogGUIFlexibleSpace(), new DialogGUIButton("Cancel", Close, 80f, itemHeight, false)));
            }
            content.Add(Label("Size and mass limits come from the model. The site is open right away. The camera view is the first view of the space center scene at this site."));
        }


        /// <summary>
        /// The flight camera's position and direction, relative to the static: kept with the site when it is saved
        /// </summary>
        private void SaveCameraView()
        {
            Camera camera = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (camera == null || staticInstance == null || staticInstance.gameObject == null)
            {
                MiscUtils.HUDMessage("No camera to take the view from", 10, 3);
                return;
            }
            SiteCameraView.Capture(staticInstance.transform, camera.transform, out cameraPosition, out cameraDirection);
            cameraPreview = SitePreview.Render(camera.transform.position, camera.transform.rotation);
            MiscUtils.HUDMessage("Camera view taken: press " + (HasSite ? "Save" : "Add launch site") + " to keep it", 10, 2);
        }


        private void ClearCameraView()
        {
            cameraPosition = cameraDirection = Vector3.zero;
            cameraPreview = null;
        }


        /// <summary>
        /// The camera view goes with the site (saved with the static in the save game). Its picture becomes the site's
        /// preview in KK's preview cache, unless the site has a logo of its own: a save game's building writes nothing
        /// into GameData.
        /// </summary>
        private void ApplyCameraView(KKLaunchSite site)
        {
            site.CameraPosition = cameraPosition;
            site.CameraDirection = cameraDirection;
            if (cameraPreview != null && SitePreview.NeedsPreview(site))
            {
                SitePreview.StoreCached(site, cameraPreview);
            }
            cameraPreview = null;
        }


        private void AddSite()
        {
            ConfigNode settings = new ConfigNode("LaunchSite");
            settings.AddValue("LaunchSiteType", siteType.ToString());
            settings.AddValue("Category", category.ToString());
            settings.AddValue("LaunchSiteDescription", LaunchSiteEditor.AutoDescription(category, staticInstance.Group, staticInstance.CelestialBody));

            KKLaunchSite site = LaunchSiteManager.AddLaunchSiteToStatic(staticInstance, siteName, settings);
            if (site == null)
            {
                MiscUtils.HUDMessage("The launch site could not be added", 10, 3);
                return;
            }
            ApplyCameraView(site);
            MiscUtils.HUDMessage("Launch site added: " + site.LaunchSiteName, 10, 2);
            Close();
        }


        private void SaveSite()
        {
            KKLaunchSite site = staticInstance.launchSite;
            string newName = siteName.Trim();
            bool rename = newName != site.LaunchSiteName;
            if (rename && LaunchSiteManager.checkLaunchSiteExists(newName))
            {
                MiscUtils.HUDMessage("The name " + newName + " is taken", 10, 3);
                return;
            }

            // an automatic description follows the category
            string oldDescription = LaunchSiteEditor.AutoDescription(site.sitecategory, staticInstance.Group, staticInstance.CelestialBody);
            if (string.IsNullOrEmpty(site.LaunchSiteDescription) || site.LaunchSiteDescription == oldDescription)
            {
                site.LaunchSiteDescription = LaunchSiteEditor.AutoDescription(category, staticInstance.Group, staticInstance.CelestialBody);
            }
            site.sitecategory = category;

            // KSP's facility list keeps the editor (VAB/SPH) a site was registered with: register again on a change
            bool retype = site.LaunchSiteType != siteType;
            site.LaunchSiteType = siteType;

            if (rename)
            {
                LaunchSiteManager.RenameLaunchSite(site, newName);
            }
            else if (retype)
            {
                LaunchSiteManager.ReRegisterLaunchSite(site);
            }
            // after a rename: the preview is cached under the new name
            ApplyCameraView(site);
            Close();
        }


        private void RemoveSite()
        {
            string name = staticInstance.launchSite.LaunchSiteName;
            LaunchSiteManager.RemoveLaunchSiteFromStatic(staticInstance.launchSite);
            MiscUtils.HUDMessage("Launch site removed: " + name, 10, 2);
            Close();
        }
    }
}
