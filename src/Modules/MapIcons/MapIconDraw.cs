using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using KerbalKonstructs.Utilities;
using System;
using System.Collections.Generic;
using UnityEngine;


namespace KerbalKonstructs.Modules
{
    class MapIconDraw : KKWindow
    {
        private static MapIconDraw _instance = null;
        internal static MapIconDraw instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new MapIconDraw();

                }
                return _instance;
            }
        }

        private Boolean displayingTooltip = false;
        private Boolean displayingTooltip2 = false;

        static StaticInstance selectedFacility = null;

        /// <summary>
        /// What happens with icons behind the planet: hidden, half transparent (like the stock icons) or shown normally.
        /// It is KSP's own setting for map icons behind a planet (GameSettings.MAPNODE_BEHINDBODY_OPACITY: 0, 0.5, 1),
        /// so KK's and KSP's icons always behave the same (StockMapNodes).
        /// </summary>
        internal enum OccludedIcons
        {
            Hide = 0,
            Fade = 1,
            Show = 2
        }


        internal static OccludedIcons occludedIcons
        {
            get
            {
                return StockMapNodes.OccludedIconsFromOpacity(GameSettings.MAPNODE_BEHINDBODY_OPACITY);
            }
            set
            {
                StockMapNodes.SetBehindBodyOpacity(StockMapNodes.OpacityFromOccludedIcons(value));
            }
        }

        /// <summary>
        /// The opacity of an icon at a position, or 0 if it isn't shown because it is behind the planet
        /// </summary>
        private float IconAlpha(Vector3d position, CelestialBody body)
        {
            OccludedIcons mode = occludedIcons;
            if (mode == OccludedIcons.Show || !IsOccluded(position, body))
            {
                return 1f;
            }
            // half transparent: the same opacity as KSP's own icons behind the planet (KSP setting, 0.5 by default)
            return (mode == OccludedIcons.Fade) ? GameSettings.MAPNODE_BEHINDBODY_OPACITY : 0f;
        }

        private static List<StaticInstance> groundStations;
        private static KKLaunchSite[] lauchSites;

        private static CustomSpaceCenter[] spaceCenters;

        private KKLaunchSite launchSite;
        private CelestialBody body;
        private StaticInstance groundStation;
        private bool isOpen = false;

        private bool cscIsOpen = false;

        private const float KerbinRadius = 600000f;

        Rect screenRect;

        public override void Draw()
        {
            if ((!KerbalKonstructs.instance.toggleIconsWithBB) || (KerbalKonstructs.instance.toggleIconsWithBB && this.IsOpen()))
            {
                drawTrackingStations();
                DrawLaunchsites();
                DrawSpaceCenters();
            }
        }

        public override void Open()
        {
            CacheGroundStations();
            CacheObjects();
            base.Open();
        }

        /// <summary>
        /// Generates a list of available groundstations and saves this in the this.groundStations
        /// </summary>
        private void CacheGroundStations()
        {
            groundStations = new List<StaticInstance>(15);

            // Test for later
            //var bla = Resources.FindObjectsOfTypeAll<GroundStation>();

            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                if (instance.facilityType != KKFacilityType.GroundStation && instance.facilityType != KKFacilityType.TrackingStation)
                {
                    continue;
                }

                if (instance.Group == "KSCUpgrades")
                    continue;

                if (((GroundStation)instance.myFacilities[0]).TrackingShort == 0f)
                    continue;

                groundStations.Add(instance);
            }
        }

        /// <summary>
        /// Caches the launchsites for later use
        /// </summary>
        private void CacheObjects()
        {
            lauchSites = LaunchSiteManager.allLaunchSites;
            spaceCenters = SpaceCenterManager.spaceCenters.ToArray();

        }



        /// <summary>
        /// Draws the groundStation icons on the map
        /// </summary>
        public void drawTrackingStations()
        {
            if (CareerUtils.isSandboxGame)
            {
                KerbalKonstructs.instance.mapShowClosed = true;
                KerbalKonstructs.instance.mapShowOpen = true;
            }

            if (!KerbalKonstructs.instance.mapShowGroundStation)
            {
                return;
            }

            body = PlanetariumCamera.fetch.target.GetReferenceBody();

            displayingTooltip2 = false;

            // Do tracking stations first
            for (int i = 0; i < groundStations.Count; i++)
            {
                groundStation = groundStations[i];
                float alpha = IconAlpha(groundStation.position, body);
                if (alpha <= 0f)
                {
                    continue;
                }

                if (groundStation.CelestialBody != body) continue;

                isOpen = ((GroundStation)groundStation.myFacilities[0]).isOpen;


                if (!KerbalKonstructs.instance.mapShowClosed && !isOpen)
                {
                    continue;
                }

                if (!KerbalKonstructs.instance.mapShowOpen && isOpen)
                {
                    continue;
                }

                if (groundStation.groupCenter.isHidden && !isOpen || groundStation.groupCenter.isHidden && (((GroundStation)groundStation.myFacilities[0]).OpenCost == 0))
                {
                    continue;
                }

				Vector3d worldPos = groundStation.CelestialBody.GetWorldSurfacePosition(groundStation.RefLatitude, groundStation.RefLongitude, groundStation.RadiusOffset);
				Vector3d scaledSpacePos = ScaledSpace.LocalToScaledSpace(worldPos);
				Vector3 pos = MapView.MapCamera.GetComponent<Camera>().WorldToScreenPoint(scaledSpacePos);

                // Distance between camera and spawnpoint sort of
                float fPosZ = pos.z;
                float fRadarRadius = (12800 / fPosZ) * ((float)groundStation.CelestialBody.Radius / KerbinRadius);
                if (fRadarRadius <= 15)
                {
                    continue;
                }

                Rect screenRect6 = MapIconTextures.Draw(new Vector2(pos.x, Screen.height - pos.y), MapIconTextures.TrackingStation, MapIconTextures.IsOpen(isOpen), true, alpha);


                if (screenRect6.Contains(Event.current.mousePosition) && !displayingTooltip2)
                {


                    var objectpos2 = groundStation.CelestialBody.transform.InverseTransformPoint(groundStation.position);

                    var disObjectLat2 = KKMath.GetLatitudeInDeg(objectpos2);
                    var disObjectLon2 = KKMath.GetLongitudeInDeg(objectpos2);

                    if (disObjectLon2 < 0) disObjectLon2 = disObjectLon2 + 360;

                    //Only display one tooltip at a time
                    DisplayMapIconToolTip("Tracking Station " + "\n(Lat." + disObjectLat2.ToString("#0.00") + "/ Lon." + disObjectLon2.ToString("#0.00") + ")", pos);

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                    {
                        selectedFacility = groundStation;
                        FacilityManager.selectedInstance = groundStation;
                        FacilityManager.instance.Open();
                    }
                }
            }
        }


        public void DrawLaunchsites()
        {
            displayingTooltip = false;
            body = PlanetariumCamera.fetch.target.GetReferenceBody();

            bool isOpen = false;

            // Then do launchsites
            for (int index = 0; index < lauchSites.Length; index++)
            {
                launchSite = lauchSites[index];
                // check if we should display the site or not this is the fastst check, so it shoud be first
                isOpen = launchSite.isOpen;

                if (!KerbalKonstructs.instance.mapShowHelipads && launchSite.sitecategory == LaunchSiteCategory.Helipad)
                    continue;
                if (!KerbalKonstructs.instance.mapShowOther && (launchSite.sitecategory == LaunchSiteCategory.Other))
                    continue;
                if (!KerbalKonstructs.instance.mapShowWaterLaunch && (launchSite.sitecategory == LaunchSiteCategory.Waterlaunch))
                    continue;
                if (!KerbalKonstructs.instance.mapShowRocketbases && launchSite.sitecategory == LaunchSiteCategory.RocketPad)
                    continue;
                if (!KerbalKonstructs.instance.mapShowRunways && launchSite.sitecategory == LaunchSiteCategory.Runway)
                    continue;

                if (MiscUtils.isCareerGame())
                {
                    if (!KerbalKonstructs.instance.mapShowOpen && isOpen)
                        continue;
                    if (!KerbalKonstructs.instance.mapShowClosed && !isOpen)
                        continue;
                    // don't show hidden bases when closed
                    if (launchSite.LaunchSiteIsHidden && !isOpen)
                        continue;
                }

                //   launchSitePosition = (Vector3)launchSite.lsGameObject.transform.position - MapView.MapCamera.GetComponent<Camera>().transform.position;
                Vector3d launchSitePosition = launchSite.body.GetWorldSurfacePosition(launchSite.staticInstance.RefLatitude, launchSite.staticInstance.RefLongitude, launchSite.staticInstance.RadiusOffset);

                float alpha = IconAlpha(launchSitePosition, body);
                if (alpha <= 0f)
                {
                    continue;
                }

                if (launchSite.body != body) continue;

                Vector3 lsPosition = MapView.MapCamera.GetComponent<Camera>().WorldToScreenPoint(ScaledSpace.LocalToScaledSpace(launchSitePosition));

                // Distance between camera and spawnpoint sort of
                float fPosZ = lsPosition.z;

                float fRadarRadius = (12800 / fPosZ) * ((float)launchSite.body.Radius / KerbinRadius);
                if (fRadarRadius <= 15)
                {
                    continue;
                }

                // own icons (LaunchSiteIcon) keep their colors when open
                screenRect = MapIconTextures.Draw(new Vector2(lsPosition.x, Screen.height - lsPosition.y), MapIconTextures.ForLaunchSite(launchSite), MapIconTextures.IsOpen(isOpen), launchSite.icon == null, alpha);

                // Tooltip
                if (!displayingTooltip && screenRect.Contains(Event.current.mousePosition))
                {
                    //Only display one tooltip at a time
                    string sToolTip = "";
                    sToolTip = launchSite.LaunchSiteName;
                    if (launchSite.LaunchSiteName == "Runway") sToolTip = "KSC Runway";
                    if (launchSite.LaunchSiteName == "LaunchPad") sToolTip = "KSC LaunchPad";
                    DisplayMapIconToolTip(sToolTip, lsPosition);

                    // Select a base by clicking on the icon
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                    {
                        MapIconSelector.Close();
                        MapIconSelector.selectedSite = launchSite;
                        MapIconSelector.useLaunchSite = true;
                        MapIconSelector.Open();
                        NavGuidanceSystem.setTargetSite(launchSite);
                    }
                }
            }
        }


        private void DrawSpaceCenters()
        {
            if (!KerbalKonstructs.instance.mapShowRecovery)
                return;

            body = PlanetariumCamera.fetch.target.GetReferenceBody();

            displayingTooltip2 = false;

            // Do tracking stations first
            foreach (CustomSpaceCenter customSpaceCenter in spaceCenters)
            {
                float alpha = IconAlpha(customSpaceCenter.gameObject.transform.position, body);
                if (alpha <= 0f)
                {
                    continue;
                }

                if (customSpaceCenter.staticInstance.CelestialBody != body) continue;

                cscIsOpen = customSpaceCenter.isOpen;


                if ((!cscIsOpen && !KerbalKonstructs.instance.mapShowClosed) || (cscIsOpen && !KerbalKonstructs.instance.mapShowOpen))
                {
                    continue;
                }

                if ((customSpaceCenter.staticInstance.groupCenter != null) && (customSpaceCenter.staticInstance.groupCenter.isHidden && !cscIsOpen))
                {
                    continue;
                }


				Vector3d worldPos = body.GetWorldSurfacePosition(customSpaceCenter.staticInstance.RefLatitude, customSpaceCenter.staticInstance.RefLongitude, customSpaceCenter.staticInstance.RadiusOffset);
				Vector3 pos = MapView.MapCamera.GetComponent<Camera>().WorldToScreenPoint(ScaledSpace.LocalToScaledSpace(worldPos));

                // Distance between camera and spawnpoint sort of
                float fPosZ = pos.z;
                float fRadarRadius = (12800 / fPosZ) * ((float)body.Radius / KerbinRadius);
                if (fRadarRadius <= 15)
                {
                    continue;
                }

                Rect screenRect6 = MapIconTextures.Draw(new Vector2(pos.x, Screen.height - pos.y), MapIconTextures.RecoveryBase, MapIconTextures.IsOpen(cscIsOpen), true, alpha);

                if (screenRect6.Contains(Event.current.mousePosition) && !displayingTooltip2)
                {


                    var objectpos2 = customSpaceCenter.staticInstance.CelestialBody.transform.InverseTransformPoint(customSpaceCenter.gameObject.transform.position);

                    var disObjectLat2 = KKMath.GetLatitudeInDeg(objectpos2);
                    var disObjectLon2 = KKMath.GetLongitudeInDeg(objectpos2);

                    if (disObjectLon2 < 0)
                        disObjectLon2 = disObjectLon2 + 360;

                    //Only display one tooltip at a time
                    if (customSpaceCenter.isFromFacility)
                    {
                        DisplayMapIconToolTip(customSpaceCenter.staticInstance.GetFacility(KKFacilityType.RecoveryBase).FacilityName + "\n(Lat." + disObjectLat2.ToString("#0.00") + "/ Lon." + disObjectLon2.ToString("#0.00") + ")", pos);
                    }
                    else
                    {
                        DisplayMapIconToolTip(customSpaceCenter.staticInstance.launchSite.LaunchSiteName + "\n(Lat." + disObjectLat2.ToString("#0.00") + "/ Lon." + disObjectLon2.ToString("#0.00") + ")", pos);
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                    {
                        if (customSpaceCenter.isFromFacility)
                        {
                            MapIconSelector.Close();
                            MapIconSelector.useLaunchSite = false;
                            MapIconSelector.staticInstance = customSpaceCenter.staticInstance;
                            MapIconSelector.Open();

                        }
                        else
                        {
                            MapIconSelector.Close();
                            MapIconSelector.selectedSite = customSpaceCenter.staticInstance.launchSite;
                            MapIconSelector.useLaunchSite = true;
                            MapIconSelector.Open();

                        }
                    }
                }
            }

        }


        private bool IsOccluded(Vector3d loc, CelestialBody body)
        {
            Vector3d camPos = ScaledSpace.ScaledToLocalSpace(PlanetariumCamera.Camera.transform.position);

            if (Vector3d.Angle(camPos - loc, body.position - loc) > 90)
                return false;

            return true;
        }


        public void DisplayMapIconToolTip(string sitename, Vector3 pos)
        {
            displayingTooltip = true;
            GUI.Label(new Rect(pos.x + MapIconTextures.iconSize / 2f + 4f, (Screen.height - pos.y) - MapIconTextures.iconSize / 2f, 210, 40), sitename);
        }



    }

}
