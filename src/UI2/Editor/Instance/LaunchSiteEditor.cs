using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Launch site editor: makes the selected static a launch site, or edits its launch site.
    /// UI2 version of the old IMGUI window. Yes/no options are on/off switches; category and type are
    /// rows of buttons with the current choice greyed out. Nothing changes until "Save".
    /// </summary>
    internal class LaunchSiteEditor : KKEditorWindow
    {
        private static LaunchSiteEditor _instance = null;
        internal static LaunchSiteEditor instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new LaunchSiteEditor();
                }
                return _instance;
            }
        }

        protected override string WindowName => "LaunchSiteEditor";
        protected override string WindowTitle => "Launchsite Editor";
        protected override float WindowWidth => 380f;
        protected override Vector2 DefaultPosition => new Vector2(0.45f, 0.5f);

        private const float fieldWidth = 180f;

        #region Holders

        public static StaticInstance selectedObject = null;

        internal string siteName, siteTrans, siteDesc, siteAuthor;
        private bool siteHidden = false;
        private bool ILSActive = false;
        public bool togglePositioning = false;

        private string stOpenCost, stCloseValue, stLength, stWidth, stHeight, sMaxParts, sMaxMass;
        private string initialCameraRotation = "90";
        // the Space Center camera's view (relative to the static), zero: none
        private Vector3 cameraPosition, cameraDirection;
        // the preview of the taken view: saved with the site
        private Texture2D cameraPreview;

        private SiteType siteType = SiteType.Any;
        internal LaunchSiteCategory category = LaunchSiteCategory.Other;

        // the automatic description "<category> at <group> on <planet>": a new launch site gets it and follows any change
        // of the three; an existing site follows only while its description is still the automatic one
        private bool isNewSite = false;
        private LaunchSiteCategory describedCategory;
        private string describedGroup;
        private CelestialBody describedBody;

        #endregion


        internal void Open()
        {
            if (KerbalKonstructs.selectedInstance == null)
            {
                return;
            }
            DismissDialog();
            selectedObject = KerbalKonstructs.selectedInstance;
            ReadSettings();
            Build();
        }


        public override void Close()
        {
            DismissDialog();
        }


        protected override void OnUpdate()
        {
            if (MapView.MapIsEnabled || KerbalKonstructs.selectedInstance == null || KerbalKonstructs.selectedInstance != selectedObject)
            {
                Close();
                return;
            }
            UpdateDescription();
        }


        /// <summary>
        /// "RocketPad at KSC2 on Kerbin"
        /// </summary>
        internal static string AutoDescription(LaunchSiteCategory siteCategory, string group, CelestialBody body)
        {
            string bodyName = (body != null) ? body.bodyDisplayName.LocalizeRemoveGender() : "";
            return siteCategory.ToString() + " at " + group + " on " + bodyName;
        }


        private void RememberDescribedValues()
        {
            describedCategory = category;
            describedGroup = selectedObject.Group;
            describedBody = selectedObject.CelestialBody;
        }


        /// <summary>
        /// Category, group or planet changed: a new launch site gets the new automatic description, an existing one only
        /// if its description was the automatic one (custom text stays)
        /// </summary>
        private void UpdateDescription()
        {
            if (category == describedCategory && selectedObject.Group == describedGroup && selectedObject.CelestialBody == describedBody)
            {
                return;
            }
            bool wasAutomatic = (siteDesc == AutoDescription(describedCategory, describedGroup, describedBody));
            if (isNewSite || wasAutomatic)
            {
                siteDesc = AutoDescription(category, selectedObject.Group, selectedObject.CelestialBody);
            }
            RememberDescribedValues();
        }


        protected override void CreateContent()
        {
            content.Add(new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(), GoldLabel(delegate { return selectedObject.model.title; }), new DialogGUIFlexibleSpace()));

            content.Add(TextRow("Site name:", delegate { return siteName; }, delegate (string s) { siteName = s; }, 60, fieldWidth));
            content.Add(new DialogGUIHorizontalLayout(Label("Transform:"), new DialogGUIFlexibleSpace(), Label(delegate { return siteTrans ?? ""; })));
            content.Add(TextRow("Author:", delegate { return siteAuthor; }, delegate (string s) { siteAuthor = s; }, 60, fieldWidth));

            Separator();
            content.Add(CategoryRow(delegate { return category; }, SetCategory));
            content.Add(SiteTypeRow(delegate { return siteType; }, delegate (SiteType t) { siteType = t; }));

            Separator();
            content.Add(TextRow("Max vessel length:", delegate { return stLength; }, delegate (string s) { stLength = s; }, 10, numberWidth, "m"));
            content.Add(TextRow("Max vessel width:", delegate { return stWidth; }, delegate (string s) { stWidth = s; }, 10, numberWidth, "m"));
            content.Add(TextRow("Max vessel height:", delegate { return stHeight; }, delegate (string s) { stHeight = s; }, 10, numberWidth, "m"));
            content.Add(TextRow("Max vessel mass:", delegate { return sMaxMass; }, delegate (string s) { sMaxMass = s; }, 10, numberWidth, "t"));
            content.Add(TextRow("Max vessel parts:", delegate { return sMaxParts; }, delegate (string s) { sMaxParts = s; }, 10, numberWidth));

            Separator();
            content.Add(TextRow("Open cost:", delegate { return stOpenCost; }, delegate (string s) { stOpenCost = s; }, 10, numberWidth, "\\F"));
            content.Add(TextRow("Close value:", delegate { return stCloseValue; }, delegate (string s) { stCloseValue = s; }, 10, numberWidth, "\\F"));
            content.Add(TextRow("Space center camera heading:", delegate { return initialCameraRotation; }, delegate (string s) { initialCameraRotation = s; }, 10, numberWidth));
            DialogGUIButton viewButton = new DialogGUIButton("Save camera view", SaveCameraView, 140f, itemHeight, false);
            viewButton.tooltipText = "The space center scene starts with the current camera's position and direction at this site";
            DialogGUIButton clearViewButton = new DialogGUIButton("Clear", delegate { cameraPosition = cameraDirection = Vector3.zero; cameraPreview = null; }, delegate { return cameraDirection != Vector3.zero; }, 60f, itemHeight, false);
            clearViewButton.tooltipText = "No saved view: the camera faces the site and shows as many of its group's buildings as possible";
            content.Add(new DialogGUIHorizontalLayout(Label(delegate { return cameraDirection != Vector3.zero ? "Camera view: saved" : "Camera view: automatic"; }), new DialogGUIFlexibleSpace(), viewButton, clearViewButton));

            Separator();
            content.Add(SwitchRow("Site is hidden:", delegate { return siteHidden; }, delegate (bool value) { siteHidden = value; }, "Hidden sites only show up after they were discovered"));
            content.Add(SwitchRow("ILS / HSI on (NavUtilities):", delegate { return ILSActive; }, delegate (bool value) { ILSActive = value; }));
            content.Add(SwitchRow("Toggle positioning behavior:", delegate { return togglePositioning; }, delegate (bool value) { togglePositioning = value; }));

            Separator();
            content.Add(Label("Description:"));
            content.Add(TextArea(delegate { return siteDesc; }, delegate (string s) { siteDesc = s; }, WindowWidth - 30f, 90f));

            Separator();
            DialogGUIButton saveButton = new DialogGUIButton("Save", delegate { SaveSettings(); Close(); }, delegate { return !string.IsNullOrEmpty(siteName) && siteName.Trim().Length > 0; }, 120f, itemHeight, false);
            saveButton.tooltipText = "Save the launch site and close";
            content.Add(new DialogGUIHorizontalLayout(saveButton, new DialogGUIFlexibleSpace(), new DialogGUIButton("Cancel", Close, 120f, itemHeight, false)));
            if (selectedObject.hasLauchSites)
            {
                DialogGUIButton removeButton = new DialogGUIButton("Remove site", ConfirmRemoveSite, 120f, itemHeight, false);
                removeButton.tooltipText = "Remove the launch site; the static stays (asks first)";
                content.Add(new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(), removeButton));
            }
            content.Add(Label("The camera view (saved with the site) is the first view of the space center scene at this site; without one the camera heading is used."));
        }


        #region Utility Functions

        /// <summary>
        /// Picking a pad or runway also picks the editor it launches from (the type can still be changed), as in the
        /// career launch site editor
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


        private void ConfirmRemoveSite()
        {
            if (selectedObject == null || !selectedObject.hasLauchSites)
            {
                return;
            }
            string name = selectedObject.launchSite.LaunchSiteName;
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KKConfirmRemoveLaunchSite", "Remove the launch site " + name + "? The static stays.",
                    "Remove launch site", HighLogic.UISkin,
                    new DialogGUIButton("Remove", RemoveSite, true),
                    new DialogGUIButton("Cancel", delegate { }, true)),
                false, HighLogic.UISkin);
        }


        /// <summary>
        /// Removes the launch site (KSP's facility list, ILS entry, references to its name: the same as the career
        /// launch site editor and API.RemoveLaunchSite) and saves the static without it
        /// </summary>
        private void RemoveSite()
        {
            if (selectedObject == null || !selectedObject.hasLauchSites)
            {
                return;
            }
            string name = selectedObject.launchSite.LaunchSiteName;
            LaunchSiteManager.RemoveLaunchSiteFromStatic(selectedObject.launchSite);
            selectedObject.SaveConfig();
            MiscUtils.HUDMessage("Launch site removed: " + name, 10, 2);
            Close();
        }


        /// <summary>
        /// The flight camera's position and direction, relative to the static: saved with the site
        /// </summary>
        private void SaveCameraView()
        {
            Camera camera = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (camera == null || selectedObject == null || selectedObject.gameObject == null)
            {
                MiscUtils.HUDMessage("No camera to take the view from", 10, 3);
                return;
            }
            SiteCameraView.Capture(selectedObject.transform, camera.transform, out cameraPosition, out cameraDirection);
            cameraPreview = SitePreview.Render(camera.transform.position, camera.transform.rotation);
            MiscUtils.HUDMessage("Camera view taken: press Save to keep it", 10, 2);
        }

        internal void SaveSettings()
        {
            siteName = (siteName ?? "").Trim();
            if (siteName.Length == 0)
            {
                MiscUtils.HUDMessage("LaunchSite not saved: it needs a name", 10, 3);
                return;
            }
            // validate all input first, so a bad field doesn't leave the site half registered
            float newLength, newWidth, newHeight, newMaxMass, newOpenCost, newCloseValue, newCameraRotation;
            int newMaxParts;
            if (!TryParseFloat(stLength, out newLength) || !TryParseFloat(stWidth, out newWidth) || !TryParseFloat(stHeight, out newHeight) ||
                !TryParseFloat(sMaxMass, out newMaxMass) || !TryParseInt(sMaxParts, out newMaxParts) ||
                !TryParseFloat(stOpenCost, out newOpenCost) || !TryParseFloat(stCloseValue, out newCloseValue) ||
                !TryParseFloat(initialCameraRotation, out newCameraRotation))
            {
                Log.UserError("LaunchSite not saved: one or more numeric fields are invalid");
                MiscUtils.HUDMessage("LaunchSite not saved: invalid numeric input", 10, 3);
                return;
            }
            bool newHidden = siteHidden;
            bool newILSActive = ILSActive;

            // a launch site's name is its key (KSP's facility list, career state, vessels' landedAt): it must be unique
            bool rename = selectedObject.hasLauchSites && siteName != selectedObject.launchSite.LaunchSiteName;
            if ((rename || !selectedObject.hasLauchSites) && LaunchSiteManager.checkLaunchSiteExists(siteName))
            {
                Log.UserError("LaunchSite not saved: a launch site named " + siteName + " already exists");
                MiscUtils.HUDMessage("LaunchSite not saved: the name " + siteName + " is taken", 10, 3);
                return;
            }

            bool addToDB = false;
            if (!selectedObject.hasLauchSites)
            {
                Log.Normal("Creating LaunchSite");
                KKLaunchSite lsite = new KKLaunchSite();
                selectedObject.launchSite = lsite;
                Log.Normal("created; lsite = " + lsite + "; launch site = " + selectedObject.launchSite);
                selectedObject.hasLauchSites = true;
                lsite.staticInstance = selectedObject;
                selectedObject.launchSite.body = selectedObject.CelestialBody;
                addToDB = true;
            }

            LaunchSiteCategory oldCategory = selectedObject.launchSite.sitecategory;
            bool oldState = selectedObject.launchSite.ILSIsActive;

            if (addToDB)
            {
                selectedObject.launchSite.LaunchSiteName = siteName;
            }
            // a renamed site keeps its old name until LaunchSiteManager.RenameLaunchSite below
            selectedObject.launchSite.LaunchSiteLength = newLength;
            selectedObject.launchSite.LaunchSiteWidth = newWidth;
            selectedObject.launchSite.LaunchSiteHeight = newHeight;

            selectedObject.launchSite.MaxCraftMass = newMaxMass;
            selectedObject.launchSite.MaxCraftParts = newMaxParts;

            selectedObject.launchSite.LaunchSiteType = siteType;
            selectedObject.launchSite.LaunchPadTransform = siteTrans;
            selectedObject.launchSite.LaunchSiteDescription = siteDesc;
            selectedObject.launchSite.OpenCost = newOpenCost;
            selectedObject.launchSite.CloseValue = newCloseValue;
            selectedObject.launchSite.LaunchSiteIsHidden = newHidden;
            selectedObject.launchSite.ILSIsActive = newILSActive;
            selectedObject.launchSite.LaunchSiteAuthor = siteAuthor;
            selectedObject.launchSite.refLat = (float)selectedObject.RefLatitude;
            selectedObject.launchSite.refLon = (float)selectedObject.RefLongitude;
            selectedObject.launchSite.refAlt = (float)selectedObject.CelestialBody.GetAltitude(selectedObject.position);
            selectedObject.launchSite.sitecategory = category;
            selectedObject.launchSite.InitialCameraRotation = newCameraRotation;
            selectedObject.launchSite.CameraPosition = cameraPosition;
            selectedObject.launchSite.CameraDirection = cameraDirection;

            selectedObject.launchSite.ToggleLaunchPositioning = togglePositioning;

            // re-registers under the new name with the settings above, keeps the open state, moves the ILS entry and
            // what else refers to the site by its name (shared with API.RenameLaunchSite)
            if (rename)
            {
                Log.Normal("Renaming of a LaunchSite triggered");
                LaunchSiteManager.RenameLaunchSite(selectedObject.launchSite, siteName);
            }

            if (ILSConfig.DetectNavUtils())
            {
                Log.Normal("NavUtils detected");

                // a renamed site's ILS entry was renamed by RenameLaunchSite: generate it again
                bool regenerateILSConfig = rename;

                // (the old editor compared the category with itself, so a change was never noticed)
                if (!addToDB && oldCategory != category)
                {
                    ILSConfig.HandleCategoryChange(selectedObject);
                    regenerateILSConfig = true;
                }

                bool state = newILSActive;
                Log.Normal("new state: " + state + "; old state: " + oldState);
                if (oldState != state || regenerateILSConfig)
                {
                    if (state)
                        ILSConfig.GenerateFullILSConfig(selectedObject);
                    else
                        ILSConfig.DropILSConfig(selectedObject.launchSite.LaunchSiteName, true);
                }
            }

            if (addToDB)
            {
                selectedObject.launchSite.ParseLSConfig(selectedObject, null);
                selectedObject.SaveConfig();
                InstanceEditor.instance.enableColliders = true;
                selectedObject.ToggleAllColliders(true);
                LaunchSiteManager.RegisterLaunchSite(selectedObject.launchSite);
                if (LaunchSiteManager.checkLaunchSiteExists(siteName))
                {
                    API.OnLaunchSiteAdded.Invoke(selectedObject.launchSite);
                }
            }

            // the preview of the taken view becomes the site's logo (if it has none of its own)
            if (cameraPreview != null)
            {
                SitePreview.SaveWithSite(selectedObject.launchSite, cameraPreview);
                cameraPreview = null;
            }

            selectedObject.SaveConfig();
        }


        internal void ReadSettings()
        {
            if (selectedObject.hasLauchSites)
            {
                string sLaunchsiteDesc = selectedObject.launchSite.LaunchSiteDescription;

                siteName = selectedObject.launchSite.LaunchSiteName;
                siteTrans = selectedObject.launchSite.LaunchPadTransform;
                siteDesc = !string.IsNullOrEmpty(sLaunchsiteDesc) ? sLaunchsiteDesc : selectedObject.model.description;

                siteHidden = selectedObject.launchSite.LaunchSiteIsHidden;
                ILSActive = selectedObject.launchSite.ILSIsActive;
                siteType = selectedObject.launchSite.LaunchSiteType;
                stOpenCost = string.Format("{0}", selectedObject.launchSite.OpenCost);
                stCloseValue = string.Format("{0}", selectedObject.launchSite.CloseValue);

                category = selectedObject.launchSite.sitecategory;
                initialCameraRotation = selectedObject.launchSite.InitialCameraRotation.ToString();
                cameraPreview = null;
                cameraPosition = selectedObject.launchSite.CameraPosition;
                cameraDirection = selectedObject.launchSite.CameraDirection;
                togglePositioning = selectedObject.launchSite.ToggleLaunchPositioning;

                stLength = Math.Round(selectedObject.launchSite.LaunchSiteLength, 0).ToString();
                stWidth = Math.Round(selectedObject.launchSite.LaunchSiteWidth, 0).ToString();
                stHeight = Math.Round(selectedObject.launchSite.LaunchSiteHeight, 0).ToString();

                sMaxMass = Math.Round(selectedObject.launchSite.MaxCraftMass, 0).ToString();
                sMaxParts = selectedObject.launchSite.MaxCraftParts.ToString();
            }
            else
            {
                // a unique name (every static's GameObject is called "KKBuilding": a second new site was refused)
                siteName = LaunchSiteManager.GetUniqueLaunchSiteName(selectedObject.model.title);
                siteTrans = selectedObject.model.DefaultLaunchPadTransform;
                siteDesc = selectedObject.model.description;

                siteHidden = false;
                ILSActive = false;
                siteType = SiteType.Any;
                stOpenCost = "0";
                stCloseValue = "0";
                initialCameraRotation = "90";
                cameraPosition = cameraDirection = Vector3.zero;
                cameraPreview = null;
                togglePositioning = false;

                category = LaunchSiteCategory.Other;

                stLength = Math.Round(selectedObject.model.DefaultLaunchSiteLength, 0).ToString();
                stWidth = Math.Round(selectedObject.model.DefaultLaunchSiteWidth, 0).ToString();
                stHeight = Math.Round(selectedObject.model.DefaultLaunchSiteHeight, 0).ToString();

                sMaxMass = Math.Round(selectedObject.model.DefaultLaunchSiteMaxMass, 0).ToString();
                sMaxParts = selectedObject.model.DefaultLaunchSiteMaxParts.ToString();
            }

            // a new launch site: the automatic description
            isNewSite = !selectedObject.hasLauchSites;
            if (isNewSite)
            {
                siteDesc = AutoDescription(category, selectedObject.Group, selectedObject.CelestialBody);
            }
            RememberDescribedValues();

            siteAuthor = selectedObject.model.author;
            siteDesc = siteDesc ?? "";
            siteName = siteName ?? "";
            siteAuthor = siteAuthor ?? "";
        }

        #endregion
    }
}
