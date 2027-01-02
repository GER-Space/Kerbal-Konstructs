using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.Core
{



    public class KKLaunchSite
    {
        [CFGSetting]
        public float OpenCost = 0f;
        [CFGSetting]
        public float CloseValue = 0f;
        [CFGSetting]
        internal string FacilityType;
        [CFGSetting]
        public string FacilityName = "";
        [CFGSetting]
        public string OpenCloseState
        {
            get
            {
                if (isOpen)
                {
                    return "Open";
                }
                else
                {
                    return "Closed";
                }
            }
            set
            {
                openString = value;
                if (value == "Open")
                {
                    openState = true;
                }
                else
                {
                    openState = false;
                }

            }
        }
        [CFGSetting]
        public string LaunchPadTransform;
        [CFGSetting]
        public string LaunchSiteName = "";
        [CFGSetting]
        public string LaunchSiteAuthor = "";
        [CFGSetting]
        public SiteType LaunchSiteType = SiteType.Any;
        [CFGSetting]
        public string LaunchSiteLogo = null;
        [CFGSetting]
        public string LaunchSiteIcon = null;
        [CFGSetting]
        public string LaunchSiteDescription;
        [CFGSetting]
        public float LaunchSiteLength = 0f;
        [CFGSetting]
        public float LaunchSiteWidth = 0f;
        [CFGSetting]
        public float LaunchSiteHeight = 0f;
        [CFGSetting]
        public float MaxCraftMass = 0f;
        [CFGSetting]
        public int MaxCraftParts = 0;
        [CFGSetting]
        public float InitialCameraRotation = 90f;
        // the Space Center camera's view, relative to the site's static (saved in the launch site editor; zero: none,
        // the view is chosen automatically, see SiteCameraView)
        [CFGSetting]
        public Vector3 CameraPosition = Vector3.zero;
        [CFGSetting]
        public Vector3 CameraDirection = Vector3.zero;
        [CFGSetting]
        public bool LaunchSiteIsHidden
        {
            get
            {
                return (_isHidden && !WasSeen && !openState  && ! KerbalKonstructs.instance.discoverAllBases);
            }
            set 
            {
                _isHidden = value;
            }
        }

        private bool _isHidden = false;

        /// <summary>
        /// Is the site hidden in its config? LaunchSiteIsHidden is also false once it was discovered or opened.
        /// </summary>
        internal bool IsHiddenInConfig => _isHidden;

        [CareerSetting]
        public bool WasSeen = false;

        [CFGSetting]
        public bool ILSIsActive = false;
        [CFGSetting]
        public bool ToggleLaunchPositioning = false;

        // legacy API for KTC (needed for KSP 1.2.2 & 1.3.1)
        [CFGSetting]
        public string Category
        {
            get
            {
                return sitecategory.ToString();
            }
            set
            {
                LaunchSiteCategory tmpCat;
                try
                {
                    tmpCat = (LaunchSiteCategory)Enum.Parse(typeof(LaunchSiteCategory), value);

                }
                catch
                {
                    tmpCat = LaunchSiteCategory.Other;
                }
                sitecategory = tmpCat;

            }
        }

        [CareerSetting]
        public bool isOpen
        {
            get
            {
                if ((staticInstance.destructible != null && staticInstance.destructible.IsDestroyed) || staticInstance.isDestroyed)
                {
                    return false;
                }

                // sandbox and science games have no career layer (no funds to open a site with): every site is open,
                // as KK's facilities are. In career, also with "Open everything" (disableCareerStrategyLayer).
                if (HighLogic.CurrentGame != null && !Modules.CareerUtils.isCareerGame)
                {
                    return true;
                }

                if (openState == true || openString == "Open" )
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
            set
            {
                openState = value;
                if (openState == true)
                {
                    WasSeen = true;
                    //LaunchSiteManager.OpenLaunchSite(this);
                    OpenCloseState = "Open";
                }
                else
                {
                    //LaunchSiteManager.CloseLaunchSite(this);
                    OpenCloseState = "Closed";
                }
                LaunchSiteManager.LaunchSitesChanged();
            }
        }
        /// <summary>
        /// isOpen for the save game: a destroyed site counts as closed, but it is open again once it is repaired
        /// </summary>
        internal bool IsOpenInCareer
        {
            get
            {
                bool destroyed = (staticInstance.destructible != null && staticInstance.destructible.IsDestroyed) || staticInstance.isDestroyed;
                return destroyed ? (openState || openString == "Open") : isOpen;
            }
        }

        [CareerSetting]
        public string favouriteSite = "No";
        [CareerSetting]
        public float MissionCount = 0f;
        [CareerSetting]
        public string MissionLog = "No Log";



        private bool openState = false;
        internal string openString = "Closed";
        internal string defaultState = "Closed";

        public StaticInstance staticInstance = null;

        internal Texture logo = null;
        // no logo of its own: the default one, or a rendered preview from the cache (SitePreview)
        internal bool hasDefaultLogo = false;
        internal bool hasCachedPreview = false;
        internal Texture icon = null;

        public LaunchSiteCategory sitecategory = LaunchSiteCategory.Other;

        public float refLon;
        public float refLat;
        public float refAlt;
        public CelestialBody body;

        internal PSystemSetup.SpaceCenterFacility spaceCenterFacility = null;

        internal bool isSquad = false;
        /// <summary>
        /// The launch site itself is KSP's (the KSC's LaunchPad and Runway, PSystemSetup.LaunchSites like Making
        /// History's): KK only shows it, KSP launches from it. KK registers no KSP facility for it (spaceCenterFacility
        /// stays null), so KSP's launch site picker doesn't list it twice.
        /// </summary>
        internal bool isStockSite = false;

        // The space center camera's own start position, saved for the KSC launch sites (LaunchPad and Runway)
        // by CameraController.SaveStockSpaceCenterCam(). InitialCameraRotation holds the heading.
        internal bool hasStockCamera = false;
        internal string cameraPQSName = null;
        internal string cameraTransformName = null;
        internal float cameraAltitude = 10f;
        internal float cameraElevation = 45f;
        internal float cameraZoom = 45f;

        internal FinePrint.Waypoint wayPoint = null;

        public void ParseLSConfig(StaticInstance instance, ConfigNode cfgNode)
        {
            staticInstance = instance;
            body = staticInstance.CelestialBody;

            if (cfgNode != null)
            {
                LaunchSiteParser.ParseConfig(this, cfgNode);
            }




            if (!string.IsNullOrEmpty(LaunchSiteLogo))
            {
                logo = GameDatabase.Instance.GetTexture(LaunchSiteLogo, false);

                if (logo == null)
                {
                    logo = GameDatabase.Instance.GetTexture(staticInstance.model.path + "/" + LaunchSiteLogo, false);
                }
            }
            // use default logo, or a preview rendered before
            hasDefaultLogo = false;
            hasCachedPreview = false;
            if (logo == null)
            {
                logo = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/DefaultSiteLogo", false);
                hasDefaultLogo = true;
                SitePreview.LoadCached(this);
            }

            if (!string.IsNullOrEmpty(LaunchSiteIcon))
            {

                icon = GameDatabase.Instance.GetTexture(LaunchSiteIcon, false);
                if (icon == null)
                {
                    icon = GameDatabase.Instance.GetTexture(staticInstance.model.path + "/" + LaunchSiteIcon, false);
                }
            }

            refLon = (float)Math.Round(KKMath.GetLongitudeInDeg(staticInstance.RadialPosition), 2);
            refLat = (float)Math.Round(KKMath.GetLatitudeInDeg(staticInstance.RadialPosition), 2);

            refAlt = (float)staticInstance.CelestialBody.GetAltitude(staticInstance.position);

        }



        /// <summary>
        /// Open the faclility/Launchsite
        /// </summary>
        internal void SetOpen()
        {
            isOpen = true;

        }

        /// <summary>
        /// Close a facility/LaunchSite
        /// </summary>
        internal void SetClosed()
        {
            isOpen = false;
        }

        // Resets the LaunchSite to its default state: nothing of another save stays
        internal void ResetToDefaultState()
        {
            WasSeen = false;
            favouriteSite = "No";
            MissionCount = 0f;
            MissionLog = "No Log";

            bool defaultOpen = (defaultState == "Open");
            if ((openState || openString == "Open") != defaultOpen)
            {
                if (defaultOpen)
                {
                    SetOpen();
                }
                else
                {
                    SetClosed();
                }
            }
        }
    }


    public enum LaunchSiteCategory
    {
        Runway,
        RocketPad,
        Helipad,
        Waterlaunch,
        Other
    }

    // This is used to determine which editor to open when clicking on a launch site in the space center
    // and the launchsites visible inside the editor (VAB or SPH). If Any is set, it will shouw up in both editors.
    public enum SiteType
    {
        VAB,
        SPH,
        Any
    }
}
