using KerbalKonstructs.Core;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Career launch site editor: gives the static being placed in the career placement editor a launch site, or
    /// renames, retypes or removes its site. Only what makes sense in a running career game: name, category and
    /// site type. Size and mass limits and the launch pad transform come from the model; the site is open and free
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
            }
            else
            {
                siteName = LaunchSiteManager.GetUniqueLaunchSiteName(staticInstance.model.title);
                category = LaunchSiteCategory.RocketPad;
                siteType = SiteType.VAB;
            }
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
            content.Add(Label("Size and mass limits come from the model. The site is open right away."));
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
