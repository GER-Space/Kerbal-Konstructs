using KerbalKonstructs.Addons;
using KerbalKonstructs.Core;
using KerbalKonstructs.Modules;
using KerbalKonstructs.UI;
using KerbalKonstructs.UI2;
using KSP.UI.Screens;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;


namespace KerbalKonstructs
{

    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class KerbalKonstructs : MonoBehaviour
    {
        // Hello
        public static KerbalKonstructs instance;

        internal static readonly string sKKVersion = FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location).ProductVersion;

        #region Holders
        internal static StaticInstance selectedInstance = null;
        internal StaticModel selectedModel;
        internal static CameraController camControl = new CameraController();
        private CelestialBody currentBody;
        internal static bool InitialisedFacilities = false;

        internal static bool scCamWasAltered = false;

        internal double recoveryExraRefund = 0;

        internal static double gameTime = -1d;
        internal static float localGroupRange = 25000f;
        internal static bool convertLegacyConfigs = false;

        internal static int vectorLayer = 11;

        #endregion


        #region Configurable Variables    
        internal bool enableRT
        {
            get
            {
                if (RemoteTechAddon.isInstalled)
                {
                    return HighLogic.CurrentGame?.Parameters?.CustomParams<KKCustomParameters0>()?.enableRT == true;
                }
                else
                {
                    return false;
                }
            }
            set
            {
                HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().enableRT = value;
            }
        }
        internal bool enableCommNet
        {
            get
            {
                if (CommNet.CommNetScenario.CommNetEnabled)
                {
                    return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().enableCommNet;
                }
                else
                {
                    return false;
                }
            }
            set
            {
                HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().enableCommNet = value;
            }
        }
        internal bool launchFromAnySite { get { return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters2>().launchFromAnySite; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters2>().launchFromAnySite = value; } }
        internal bool discoverAllBases 
        {
            get
            {
                if (HighLogic.CurrentGame != null)
                {
                    return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters2>().discoverAllBases;
                } else
                {
                    return false;
                }
            }
            set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters2>().discoverAllBases = value; }
        }

        internal bool disableCareerStrategyLayer
        {
            get
            {
                if (HighLogic.CurrentGame != null)
                {
                    return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters2>().disableCareerStrategyLayer;
                } 
                else
                {
                    return false;
                }
            }
            set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters2>().disableCareerStrategyLayer = value; }
        }
        internal bool disableRemoteBaseOpening { get { return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().disableRemoteBaseOpening; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().disableRemoteBaseOpening = value; } }
        internal double facilityUseRange { get { return (double)HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().facilityUseRange; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().facilityUseRange = (float)value; } }
        internal bool disableRemoteRecovery { get { return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().disableRemoteRecovery; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().disableRemoteRecovery = value; } }
        //internal double defaultRecoveryFactor { get { return (double)HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().defaultRecoveryFactor; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().defaultRecoveryFactor = (float)value; } }
        //internal double defaultEffectiveRange { get { return (double)HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().defaultEffectiveRange; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().defaultEffectiveRange = (float)value; } }
        internal bool toggleIconsWithBB { get { return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().toggleIconsWithBB; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().toggleIconsWithBB = value; } }
        internal static float soundMasterVolume { get { return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().soundMasterVolume; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().soundMasterVolume = value; } }
        internal double maxEditorVisRange { get { return (double)HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters1>().maxEditorVisRange; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters1>().maxEditorVisRange = (float)value; } }
        internal bool debugMode
        {
            get
            {
                if (HighLogic.CurrentGame?.Parameters?.CustomParams<KKCustomParameters1>() is KKCustomParameters1 parms)
                    return parms.DebugMode;

                return false;
            }
            set
            {
                if (HighLogic.CurrentGame?.Parameters?.CustomParams<KKCustomParameters1>() is KKCustomParameters1 parms)
                    parms.DebugMode = value;
            }
        }
        internal static string newInstancePath { get { return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters1>().newInstancePath; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters1>().newInstancePath = value; } }
        internal static bool useLegacyCamera => HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters1>().useLegacyCamera;
        internal static bool enableInflightHighlight => HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters1>().enableInflightHighlight;

        internal static bool focusLastLaunchSite { get { return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters0>().focusLastLaunchSite; } }
        internal bool dontRemoveStockCommNet { get { return HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters2>().dontRemoveStockCommNet; } set { HighLogic.CurrentGame.Parameters.CustomParams<KKCustomParameters2>().dontRemoveStockCommNet = value; } }

        // map icon settings. These are saved manually
        [KSPField]
        public Boolean mapShowOpen = true;
        [KSPField]
        public Boolean mapShowClosed = false;
        [KSPField]
        public Boolean mapShowGroundStation = false;
        [KSPField]
        public Boolean mapShowHelipads = true;
        [KSPField]
        public Boolean mapShowRunways = true;
        [KSPField]
        public Boolean mapShowRocketbases = true;
        [KSPField]
        public Boolean mapShowWaterLaunch = true;
        [KSPField]
        public Boolean mapShowOther = false;
        [KSPField]
        public Boolean mapShowRecovery = false;
        // the map icon toolbar was open when the map view was left: open it again
        [KSPField]
        public Boolean mapShowToolbar = false;
        [KSPField]
        public string defaultVABlaunchsite = "LaunchPad";
        [KSPField]
        public string defaultSPHlaunchsite = "Runway";
        [KSPField]
        public string lastLaunchSiteUsed = "LaunchPad";

        #endregion

        internal static List<StaticInstance> deletedInstances = new List<StaticInstance>();
        internal static List<GroupCenter> deletedGroups = new List<GroupCenter>();

        internal static bool calledByAlterMHSelector = false;

        /// <summary>
        /// Unity GameObject Awake function
        /// </summary>
        public void Awake()
        {
            instance = this;
            var TbController = new ToolbarController();
            Log.PerfStart("Awake Function");

            #region Game Event Hooks
            GameEvents.onDominantBodyChange.Add(OnDominantBodyChange);
            GameEvents.onLevelWasLoaded.Add(OnLevelWasLoad);
            GameEvents.onFlightReady.Add(OnFlightReadyTerrain);
            GameEvents.onGUIApplicationLauncherReady.Add(TbController.OnGUIAppLauncherReady);
            GameEvents.onVesselRecoveryProcessing.Add(OnProcessRecoveryProcessing);
            GameEvents.OnVesselRollout.Add(OnVesselLaunched);
            // GameEvents can't take static methods (their target is null): use instance methods
            GameEvents.OnMapEntered.Add(OnMapEnteredMapIcons);
            GameEvents.OnMapExited.Add(OnMapExitedMapIcons);
            // the Space Center scene at the last launch site on another planet, see OffworldSpaceCenter
            GameEvents.onGameSceneLoadRequested.Add(OnGameSceneLoadRequestedOffworld);
            GameEvents.onGameSceneLoadRequested.Add(OnGameSceneLoadRequestedAnchors);
            GameEvents.onFlightReady.Add(OnFlightReadyAnchors);
            GameEvents.OnGameDatabaseLoaded.Add(OnGameDatabaseLoaded);
            GameEvents.onVesselGoOffRails.Add(FixWaterLaunch);
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
            // KSP's editor sets its own default launch site when it has started: KK's is set again
            GameEvents.onEditorStarted.Add(OnEditorStarted);
            // KSP's launch site list (picker, launch checks) is base game, not Making History: kept up to date also when
            // Making History isn't installed or is switched off (e.g. by MakingLessHistory)
            GameEvents.onEditorRestart.Add(OnEditorRestart);
            #endregion

            #region Other Mods Hooks
            StageRecovery.AttachStageRecovery();
            #endregion

            KKGraphics.LoadShaderBundles();
            //SDTest.LoadBundles();

            SpaceCenterManager.setKSC();
            ConnectionManager.ScanForStockCommNet();

            DontDestroyOnLoad(this);
            // keeps the groups' anchors (the parents of the statics) at their place
            gameObject.AddComponent<GroupAnchorUpdater>();

            KKClassExtentions.FakeGameObjectTags();

            // Squad stoff
            SquadStatics.LoadSquadModels();
            MapDecalUtils.GetSquadMaps();

            ConfigParser.LoadAllMapDecalMaps();
            BuiltinCenters.AddAllBuiltinCenters();

            LaunchSiteManager.AddKSCSites();

            ConfigParser.LoadAllGroupCenter();

            ConfigParser.LoadAllMapDecals();



            // KSP's GetFacility and FindVesselsLandedAt are replaced by Harmony patches (GetFacilityPatch, FindVesselsLandedAtPatch)
            LaunchSiteChecks.PrepareSystem();


            Log.PerfStart("Object loading1");

            LoadModels();
            //  SDTest.WriteTextures();

            Log.PerfStop("Object loading1");
            Log.PerfStart("Object loading2");

            LoadModelInstances();

            Log.PerfStop("Object loading2");


            Log.UserInfo("Version is " + sKKVersion + " .");

            Log.UserInfo("StaticDatabase has: " + StaticDatabase.allStaticInstances.Count() + "Entries");

            Log.PerfStop("Awake Function");
            //Log.PerfStart("Model Test");
            //SDTest.GetModelStats();
            //Log.PerfStop("Model Test");
            //SDTest.GetShaderStats();
            //SDTest.ScanParticles();
            //KKGraphics.LoadShaders();
            //KKGraphics.GetBuiltinTexture("", 0);

            //SDTest.InstallDetour();

        }

        public void Start()
        {
            //Log.PerfStart("Object loading1");

            //LoadModels();
            ////  SDTest.WriteTextures();

            //Log.PerfStop("Object loading1");
            //Log.PerfStart("Object loading2");

            //LoadModelInstances();

            //Log.PerfStop("Object loading2");
            UI2.WindowManager2.Initialize();

        }




        #region Game Events

        /// <summary>
        /// called by onVesselGoOffRails
        /// </summary>
        void FixWaterLaunch(Vessel vessel)
        {
            if (vessel.situation == Vessel.Situations.PRELAUNCH)
            {
                KKLaunchSite lastSite = LaunchSiteManager.GetCurrentLaunchSite();
                if ((lastSite.sitecategory == LaunchSiteCategory.Waterlaunch && !lastSite.ToggleLaunchPositioning) || (lastSite.sitecategory != LaunchSiteCategory.Waterlaunch && lastSite.ToggleLaunchPositioning))
                {
                    Log.Normal("Trying to bring the vessel back to the spawn point.");
                    vessel.SetPosition(lastSite.staticInstance.mesh.transform.Find(lastSite.LaunchPadTransform).position);
                }
            }
        }

        internal void OnMapEnteredMapIcons()
        {
            // the map icons (KSP map nodes) of KK's sites, then the toolbar
            MapIconDraw.OnMapEntered();
            // tracking station: the toolbar's buttons go into KSP's filter bar
            TrackingStationMapIconBar.Create();
            // tracking station: a tab with the launch sites next to the tracked objects
            TrackingStationSiteList.Create();
            MapIconManager.OnMapEntered();
        }

        internal void OnGameSceneLoadRequestedOffworld(GameScenes scene)
        {
            OffworldSpaceCenter.OnSceneLoadRequested(scene);
        }

        /// <summary>
        /// The groups' anchors move with their planets through the scene change (KSP reads the spawn point early in the
        /// flight scene). Released in OnLevelWasLoad, before the range check detaches the groups in range again.
        /// </summary>
        internal void OnGameSceneLoadRequestedAnchors(GameScenes scene)
        {
            GroupCenter.HoldAllAnchors();
        }

        /// <summary>
        /// The flight scene is ready (the vessel is spawned): GroupAnchorUpdater detaches the anchors of the groups in range
        /// </summary>
        internal void OnFlightReadyAnchors()
        {
            GroupCenter.holdAnchors = false;
        }

        internal void OnMapExitedMapIcons()
        {
            MapIconSelector.Close();
            SiteListPanel.Hide();
            MapIconManager.OnMapExited();
        }

        internal void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> fromTo)
        {
            // leaving the scene: remove the map icon toolbar, keep whether it was open
            MapIconManager.Hide();
            MapIconSelector.Close();
            SiteListPanel.Hide();
            TextInputLock.Release();
        }

        /// <summary>
        /// Updates the mission log and processes the launch refund.
        /// </summary>
        /// <param name="vVessel"></param>
        void OnVesselLaunched(ShipConstruct vVessel)
        {

            string sitename = LaunchSiteManager.getCurrentLaunchSite();
            FlightGlobals.ActiveVessel.SetLandedAt(sitename);
            FlightGlobals.ActiveVessel.protoVessel.landedAt = sitename;

            if (sitename == "Runway" || sitename == "LaunchPad" || sitename == "KSC" || string.IsNullOrEmpty(sitename))
            {
                return;
            }
            // reset the name to the site, so it can be fetched again
            //KKLaunchSite lastSite = LaunchSiteManager.GetCurrentLaunchSite();
            //lastSite.spaceCenterFacility.name = lastSite.LaunchSiteName;



            if (!CareerUtils.isCareerGame)
            {
                return;
            }
            else
            {
                Log.Normal("OnVesselLaunched is Career");

                KKLaunchSite lsSite = LaunchSiteManager.GetLaunchSiteByName(sitename);
                float fMissionCount = lsSite.MissionCount;
                lsSite.MissionCount = fMissionCount + 1;
                double dSecs = HighLogic.CurrentGame.UniversalTime;

                double hours = dSecs / 60.0 / 60.0;
                double kHours = Math.Floor(hours % 6.0);
                double kMinutes = Math.Floor((dSecs / 60.0) % 60.0);
                double kSeconds = Math.Floor(dSecs % 60.0);
                double kYears = Math.Floor(hours / 2556.5402) + 1; // Kerbin year is 2556.5402 hours
                double kDays = Math.Floor(hours % 2556.5402 / 6.0) + 1;

                string sDate = "Y" + kYears.ToString() + " D" + kDays.ToString() + " " + " " + kHours.ToString("00") + ":" + kMinutes.ToString("00") + ":" + kSeconds.ToString("00");

                string sCraft = vVessel.shipName;
                string sWeight = vVessel.GetTotalMass().ToString();
                string sLogEntry = lsSite.MissionLog + sDate + ", Launched " + sCraft + ", Mass " + sWeight + " t|";
                lsSite.MissionLog = sLogEntry;
            }
        }

        /// <summary>
        /// GameEvent function for toggeling the visiblility of Statics
        /// </summary>
        /// <param name="data"></param>
        /// <summary>
        /// GameEvents.onEditorStarted: KSP's editor startup (EditorDriver.Start) sets the launch site to KSP's own last
        /// one, after KK set its current launch site when the scene was loaded. A site chosen outside the editors (on
        /// the map, in the tracking station) was lost and had to be chosen again in the editor. KK's current launch
        /// site is set again, as when the scene was loaded (the default site if it isn't valid in this editor).
        /// </summary>
        private void OnEditorStarted()
        {
            KKLaunchSite site = LaunchSiteManager.GetCurrentLaunchSite();
            if (!LaunchSiteManager.CheckLaunchSiteIsValid(site))
            {
                site = LaunchSiteManager.GetDefaultSite();
            }
            if (site != null)
            {
                LaunchSiteManager.setLaunchSite(site);
            }
        }


        /// <summary>
        /// Terrain rebuilds for map decals that waited for the flight scene (texture atlas, see MapDecalUtils.RebuildSphere)
        /// </summary>
        internal void OnFlightReadyTerrain()
        {
            if (MapDecalUtils.HasPendingRebuilds)
            {
                StartCoroutine(RebuildPendingSpheresWhenReady());
            }
        }

        /// <summary>
        /// Waits (up to 10 s) until the texture atlas mod can set itself up (FlightGlobals.currentMainBody) and, in the
        /// Space Center, until the KSC buildings are set up, then rebuilds.
        /// A rebuild resets the sphere, which switches the KSC (a PQSCity) off and on again. SpaceCenterBuilding sets
        /// itself up in a coroutine (Start) when the KSC is first switched on, which is about when currentMainBody is
        /// set; switched off then, the coroutine stops and the buildings never get their hover colliders
        /// (SpaceCenterBuildingCollider): no mouse-overs and clicks on the KSC until the next scene change.
        /// </summary>
        private IEnumerator RebuildPendingSpheresWhenReady()
        {
            float end = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < end)
            {
                if (HighLogic.LoadedScene != GameScenes.SPACECENTER || KSCBuildingsReady())
                {
                    if (MapDecalUtils.RebuildPendingSpheres())
                    {
                        yield break;
                    }
                }
                yield return null;
            }
            Log.UserWarning("Map decals: the terrain was rebuilt late (the scene took more than 10 s to set up)");
            MapDecalUtils.RebuildPendingSpheres();
        }


        /// <summary>
        /// All KSC buildings that are shown have finished their setup: SpaceCenterBuilding.Start adds the hover colliders
        /// (SpaceCenterBuildingCollider) to the colliders of the building it stands for, its parent
        /// </summary>
        private static bool KSCBuildingsReady()
        {
            SpaceCenterBuilding[] buildings = FindObjectsOfType<SpaceCenterBuilding>();
            if (buildings.Length == 0)
            {
                // the KSC isn't shown yet
                return false;
            }
            foreach (SpaceCenterBuilding building in buildings)
            {
                Transform facility = building.transform.parent;
                if (facility == null || facility.GetComponentInChildren<SpaceCenterBuildingCollider>(true) == null)
                {
                    return false;
                }
            }
            return true;
        }


        void OnLevelWasLoad(GameScenes data)
        {
            // anchors held attached since the scene change request: released here, in flight when the vessel is spawned
            // (OnFlightReadyAnchors)
            if (data != GameScenes.FLIGHT)
            {
                GroupCenter.holdAnchors = false;
            }

            CameraController.ResetNearCam();

            DeletePreviewObject();

            StaticDatabase.ToggleActiveAllStatics(false);

            if (selectedInstance != null)
            {
                DeselectObject(false, true);
                camControl.active = false;
            }
            CancelInvoke("UpdateCache");

            //FlightCamera.fetch.cameras[0].farClipPlane = 400f;
            //FlightCamera.fetch.cameras[1].nearClipPlane = 397f;

            switch (data)
            {
                case GameScenes.FLIGHT:
                    {

                        //EditorGUI.camInitialized = false;

                        InputLockManager.RemoveControlLock("KKShipLock");
                        InputLockManager.RemoveControlLock("KKEVALock");
                        InputLockManager.RemoveControlLock("KKCamModes");
                        InputLockManager.RemoveControlLock("KKCamModes2");
                        InputLockManager.RemoveControlLock("KKActions");


                        if (FlightGlobals.ActiveVessel != null)
                        {
                            //StaticDatabase.ToggleActiveStaticsOnPlanet(FlightGlobals.ActiveVessel.mainBody, true, true);
                            currentBody = FlightGlobals.ActiveVessel.mainBody;
                            StaticDatabase.OnBodyChanged(FlightGlobals.currentMainBody);
                            UpdateCache();
                            //Hangar.DoHangaredCraftCheck();
                        }
                        else
                        {
                            Log.Debug("Flight scene load. No activevessel. Activating all statics.");
                            StaticDatabase.ToggleActiveAllStatics(true);
                        }
                        InvokeRepeating("UpdateCache", 0, 1);
                    }
                    break;
                case GameScenes.EDITOR:
                    {

                        // Prevent abuse if selector left open when switching to from VAB and SPH
                        Modules.SiteListPanel.Hide();
                        KKLaunchSite currentSite = LaunchSiteManager.GetCurrentLaunchSite();

                        //if (currentSite.LaunchSiteType == SiteType.Any)
                        //{
                        //    currentSite.spaceCenterFacility.editorFacility = EditorDriver.editorFacility;
                        //    LaunchSiteManager.SetupKSPFacilities();
                        //}

                        //Log.Normal("");
                        //Log.Normal("Valid sites");
                        //foreach (var site in EditorDriver.ValidLaunchSites)
                        //{
                        //    Log.Normal("Stock site: " + site);
                        //}

                        // Check if the selected LaunchSite is valid
                        if (LaunchSiteManager.CheckLaunchSiteIsValid(currentSite) == false)
                        {
                            Log.Normal("LS not valid: " + LaunchSiteManager.getCurrentLaunchSite());
                            currentSite = LaunchSiteManager.GetDefaultSite();
                        }
                        LaunchSiteManager.setLaunchSite(currentSite);
                        LaunchSiteManager.AlterMHSelector();

                    }
                    break;
                case GameScenes.SPACECENTER:
                    {
                        Log.PerfStart("SC Scene");
                        // terrain rebuilds for map decals that waited for this scene (texture atlas, see MapDecalUtils.RebuildSphere)
                        if (MapDecalUtils.HasPendingRebuilds)
                        {
                            StartCoroutine(RebuildPendingSpheresWhenReady());
                        }
                        if (convertLegacyConfigs)
                        {
                            Log.UserWarning("KK converts your configs to a new format");
                            SaveObjects();
                            convertLegacyConfigs = false;
                        }
                        InputLockManager.RemoveControlLock("KKShipLock");
                        InputLockManager.RemoveControlLock("KKEVALock");
                        InputLockManager.RemoveControlLock("KKCamModes");
                        InputLockManager.RemoveControlLock("KKCamModes2");
                        InputLockManager.RemoveControlLock("KKActions");
                        //SquadStatics.PimpLevel2Runway();
                        KKLaunchSite currentSite = LaunchSiteManager.GetCurrentLaunchSite();
                        if (currentSite == null)
                        {
                            currentSite = LaunchSiteManager.GetLaunchSiteByName("LaunchPad");
                        }

                        //currentBody = currentSite.body;
                        // the Space Center scene runs on another body when the last launch site is there
                        currentBody = OffworldSpaceCenter.Active ? OffworldSpaceCenter.Body : ConfigUtil.GetCelestialBody("HomeWorld");
                        // 
                        //}
                        Log.Normal("SC Body is: " + currentBody.name);
                        StaticDatabase.OnBodyChanged(currentBody);
                        //updateCache();
                        // save the camera's own KSC start position to the LaunchPad and Runway sites, before KK changes the camera
                        // (not at a site on another body: the camera was set up for that site)
                        if (!OffworldSpaceCenter.Active)
                        {
                            CameraController.SaveStockSpaceCenterCam();
                        }
                        if (scCamWasAltered || focusLastLaunchSite)
                        {
                            CameraController.SetSpaceCenterCam(currentSite);
                        }
                        UpdateCache();
                        Log.PerfStop("SC Scene");
                        // LaunchSiteManager.AlterMHSelector();
                    }
                    break;
                case GameScenes.MAINMENU:
                    {
                        gameTime = -1f;
                        CareerState.ResetFacilitiesOpenState();
                        scCamWasAltered = false;
                        // reset this for the next Newgame
                        if (InitialisedFacilities)
                        {
                            InitialisedFacilities = false;
                        }
                    }
                    break;
                default:
                    break;
            }

        }


        void OnDominantBodyChange(GameEvents.FromToAction<CelestialBody, CelestialBody> data)
        {
            StaticDatabase.OnBodyChanged(data.to);
            currentBody = data.to;
            UpdateCache();
        }


        /// <summary>
        /// The launch dialog of a launch site facility (LaunchSiteFacility) is being set up: KSP filled its list of valid
        /// sites (LaunchScreenSpawnPatch). KK's open sites of that facility are added before the dialog's launch site
        /// picker lists them.
        /// </summary>
        internal void OnLaunchScreenSpawned(GameEvents.VesselSpawnInfo info)
        {
            if (!HighLogic.CurrentGame.Parameters.Difficulty.AllowOtherLaunchSites)
            {
                return;
            }
            Log.Normal("Adding KK's launch sites to the launch dialog");
            LaunchSiteManager.RegisterMHLaunchSites(info.callingFacility.facilityType);

            // the picker lists the sites in its Start, a frame after the dialog was added. Should it be set up already
            // (its list exists), it lists them again.
            foreach (KSP.UI.UILaunchsiteController picker in FindObjectsOfType<KSP.UI.UILaunchsiteController>())
            {
                if (pickerItems?.GetValue(picker) != null)
                {
                    pickerReset?.Invoke(picker, null);
                }
            }
        }

        private static readonly FieldInfo pickerItems = typeof(KSP.UI.UILaunchsiteController).GetField("launchPadItems", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo pickerReset = typeof(KSP.UI.UILaunchsiteController).GetMethod("resetItems", BindingFlags.Instance | BindingFlags.NonPublic);


        public void OnEditorRestart()
        {
            //Log.Normal("On Editor Restart");

            // this is a switch to prevent endless loops. we will call this GameEvent function from within AlterMHSelector so it does some magic for us. 
            // is need to call call it by itself because there might be some editor switch, so we implement this semaphore.
            if (!KerbalKonstructs.calledByAlterMHSelector)
            {
                LaunchSiteManager.AlterMHSelector();
            }
        }


        /// <summary>
        /// fills the basic values of the 
        /// </summary>
        /// <param name="vessel"></param>
        /// <param name="dialog"></param>
        /// <param name="recovery"></param>
        void OnProcessRecoveryProcessing(ProtoVessel vessel, MissionRecoveryDialog dialog, float recovery)
        {
            if (!disableRemoteRecovery && CareerUtils.isCareerGame && (vessel != null))
            {

                Log.Normal("OnProcessRecovery");
                // in a recovery zone KSP already paid the full value (VesselRecoveryPatch)
                if (RecoveryZones.ZoneForRecovery(vessel) != null)
                {
                    return;
                }
                // outside the zones only the home world's bases count: the value drops with the distance to the
                // nearest one (KSP measures it to the KSC)
                CelestialBody body = RecoveryZones.BodyOf(vessel);
                if (body == null || !body.isHomeWorld)
                {
                    return;
                }
                CustomSpaceCenter customSC = RecoveryZones.Nearest(body, vessel.latitude, vessel.longitude, out double smallestDist);
                double kscDist = SpaceCenterManager.KSC.GreatCircleDistance(SpaceCenterManager.KSC.cb.GetRelSurfaceNVector(vessel.latitude, vessel.longitude));
                Log.Normal("Distance to KSC is " + kscDist);

                if (customSC != null && smallestDist < kscDist && recovery > 0)
                {
                    Log.Normal("closest base is " + customSC.SpaceCenterName + ", distance " + smallestDist);
                    float oldRecovery = recovery;
                    double oldFundsEarned = dialog.fundsEarned;
                    double shipvalue = dialog.fundsEarned / oldRecovery;
                    recovery = (float)Math.Max(0, (0.98 - ((smallestDist / 1000) / 2150)));
                    dialog.fundsEarned = shipvalue * recovery;
                    dialog.recoveryFactor = Math.Round(recovery * 100, 1).ToString() + "%";
                    dialog.recoveryLocation = Math.Round(smallestDist / 1000, 1) + "km from " + customSC.SpaceCenterName;

                    foreach (var part in dialog.GetComponentsInChildren<KSP.UI.Screens.SpaceCenter.MissionSummaryDialog.PartWidget>(true))
                    {
                        Log.Normal("Part: " + part.partValue);
                        part.partValue = part.partValue / oldRecovery * recovery;
                        part.totalValue = part.totalValue / oldRecovery * recovery;
                    }

                    foreach (var resource in dialog.GetComponentsInChildren<KSP.UI.Screens.SpaceCenter.MissionSummaryDialog.ResourceWidget>(true))
                    {
                        Log.Normal("Part: " + resource.unitValue);
                        resource.unitValue = resource.unitValue / oldRecovery * recovery;
                        resource.totalValue = resource.totalValue / oldRecovery * recovery;
                    }

                    double missingvalue = dialog.fundsEarned - oldFundsEarned;
                    if (missingvalue > 0)
                    {
                        Funding.Instance.AddFunds(missingvalue, TransactionReasons.VesselRecovery);
                    }
                }
            }
        }


        /// <summary>
        /// Highly experimental Code for reloading all assets after the GameDatabase reloaded
        /// </summary>
        void OnGameDatabaseLoaded()
        {
            Log.UserWarning("GameDatabase Load Event triggered. Trying to rebuild all assets");

            // Delete everything

            // instances
            if (selectedInstance != null)
            {
                DeselectObject(true, false);
            }
            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                if (instance.hasLauchSites)
                {
                    LaunchSiteManager.DeleteLaunchSite(instance.launchSite);
                }
                DeleteInstance(instance);
            }
            deletedInstances.Clear();

            // reset the Database to empty state, as nothing should be loaded anymore
            StaticDatabase.Reset();
            ConnectionManager.ResetAll();
            DecalsDatabase.ResetAll();

            // Load up everything
            // PQSMapDecal
            Log.PerfStart("loading MapDecals");
            MapDecalUtils.GetSquadMaps();
            ConfigParser.LoadAllMapDecalMaps();
            ConfigParser.LoadAllMapDecals();
            Log.PerfStop("loading MapDecals");
            // end PQSMapDecal
            Log.PerfStart("Loading Instances");

            SquadStatics.LoadSquadModels();

            LoadModels();
            //  SDTest.WriteTextures();

            LoadModelInstances();
            Log.PerfStop("Loading Instances");
            if (HighLogic.LoadedScene != GameScenes.MAINMENU)
            {
                //ConfigNode careerNode = ConfigNode.Load(KSPUtil.ApplicationRootPath + "saves/" + HighLogic.SaveFolder + "/persistent.sfs");
                //if (careerNode == null)
                //{
                //    Log.Error("Cannot find persitence file");
                //}
                //else
                //{
                //    CareerState.Load(careerNode.GetNode("SCENARIO", "name", "KerbalKonstructsSettings"));
                //}
                UpdateCache();
            }


        }

        /// <summary>
        /// Unity Late Update. Used for KeyCodes and fixing facility levels on new games...
        /// </summary>
        public void Update()
        {
            // key presses in KK's text fields shouldn't trigger KSP's shortcuts
            TextInputLock.Update();
        }

        public void LateUpdate()
        {

            // Check if we don't have the KSC Buildings in the savegame and save them there if missing.
            // this is needed, because for some reason we set all buildings directly to max level without.
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER && HighLogic.CurrentGame.Mode == Game.Modes.CAREER)
            {
                CareerState.FixKSCFacilities();
            }

            // planet inputs of the KK ground shader (planet frame, haze, steep texture)
            if (HighLogic.LoadedScene == GameScenes.FLIGHT || HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                KKTerrainShader.UpdateGlobals(GetCurrentBody());
            }


            // Ctrl+K in the Space Center: the editor works in flight, so a manual of it
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER && !KKEditorWindow.IsTyping()
                && Input.GetKeyDown(KeyCode.K) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                EditorManual.Toggle();
            }

            if (HighLogic.LoadedScene == GameScenes.FLIGHT)
            {
                InstanceEditor.instance.CheckEditorKeys();

                GroupEditor.instance.CheckEditorKeys();

                CareerEditor.instance.CheckEditorKeys();

                // the gizmo tools of the editor bar (move, rotate, angle snap) with the VAB / SPH keys
                EditorModeSelector.CheckToolKeys();


                // KK's own shortcuts don't act while typing into a text field either
                bool typing = KKEditorWindow.IsTyping();
                if (!typing && Input.GetKeyDown(KeyCode.K) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
                {
                    StaticsEditorGUI.instance.ToggleEditor();
                }
                if (!typing && Input.GetKeyDown(KeyCode.Tab) && KKEditorLogic.IsEditorOpen())
                {
                    StaticsEditorGUI.instance.SelectMouseObject();
                }
                //if (Input.GetMouseButtonDown(0)&& StaticsEditorGUI.instance.IsOpen())
                //{
                //    StaticsEditorGUI.instance.SelectMouseObject();
                //}

                //if (KerbalKonstructs.instance.debugMode && (Input.GetKeyDown(KeyCode.L) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))))
                //{
                //    API.SpawnObject("KKflagDemo");
                //}

                // the camera pivot follows the selection (not its rotation)
                camControl.Follow();

                if (useLegacyCamera && camControl.active)
                {
                    camControl.updateCamera();
                }


            }
        }

        #endregion

        #region Object Methods

        /// <summary>
        /// The model config editor used to spawn a preview static in the world, which was removed here.
        /// It shows a spinning preview in its window now (UI2.ModelEditor), so there is nothing to delete.
        /// Kept because many editor actions call it.
        /// </summary>
        public void DeletePreviewObject()
        {
        }

        /// <summary>
        /// Invoked by invoke repeating and onLevelWasLoaded gameevent. controls the visiblility of Statics
        /// </summary>
        public void UpdateCache()
        {
            KerbalKonstructs.gameTime = HighLogic.CurrentGame.UniversalTime;

            if (HighLogic.LoadedSceneIsGame)
            {
                // Don't update visiblility when Editor is open
                if (KKEditorLogic.IsEditorOpen())
                {
                    return;
                }

                Vector3 playerPos = Vector3.zero;
                if (selectedInstance != null)
                {
                    playerPos = selectedInstance.position;
                    //Log.Normal("updateCache using selectedObject as playerPos");
                }
                else if (FlightGlobals.ActiveVessel != null)
                {
                    playerPos = FlightGlobals.ActiveVessel.GetWorldPos3D();
                    //Log.Normal("updateCache using ActiveVessel as playerPos" + FlightGlobals.ActiveVessel.vesselName);
                }
                else if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
                {
                    SpaceCenterCamera2 spaceCenterCam = Resources.FindObjectsOfTypeAll<SpaceCenterCamera2>().FirstOrDefault();
                    if (spaceCenterCam.gameObject.transform.parent.transform.parent != null)
                    {
                        Log.Normal("using SpaceCenterCam2 as position");
                        Log.Normal("SC2Name: " + spaceCenterCam.gameObject.transform.name);
                        playerPos = spaceCenterCam.gameObject.transform.position;
                    }
                    else
                    {
                        Log.Normal("No SpaceCenterCam Found in SpaceCenter Scene");
                        // we can try the current LaunchSite as fallback
                        playerPos = LaunchSiteManager.GetCurrentLaunchSite().staticInstance.transform.position;
                        //playerPos = SpaceCenter.Instance.transform.position;
                    }
                    //StaticDatabase.activeBodyName = SpaceCenter.Instance.cb.name;
                    // playerPos = SpaceCenter.Instance.transform.position;
                }
                else if (Camera.main != null)
                {
                    playerPos = Camera.main.transform.position;
                    //Log.Normal("updateCache using Camera.main as playerPos");
                }
                else
                {
                    Log.UserInfo("KerbalKonstructs.updateCache could not determine playerPos. All hell now happens.");
                }

                StaticDatabase.UpdateCache(playerPos);
            }
        }


        /// <summary>
        /// Loads and places all model instances from the confignode.
        /// </summary>
        /// <param name="configurl"></param>
        /// <param name="model"></param>
		internal void LoadInstances(UrlDir.UrlConfig configurl, StaticModel model)
        {
            if (model == null)
            {
                Log.UserError("KK: Attempting to loadInstances for a null model. Check your model and config.");
                return;
            }

            if (configurl == null)
            {
                Log.UserError("KK: Attempting to loadInstances for a null ConfigNode. Check your model and config.");
                return;
            }

            foreach (ConfigNode instanceCfgNode in configurl.config.GetNodes("Instances"))
            {
                StaticInstance instance = new StaticInstance
                {
                    model = model,
                    configUrl = configurl,
                    configPath = configurl.url.Substring(0, configurl.url.LastIndexOf('/')) + ".cfg",
                };
                ConfigParser.ParseInstanceConfig(instance, instanceCfgNode);

                if (instance.CelestialBody == null)
                {
                    instance = null;
                    continue;
                }

                if (instance.Group == null)
                {
                    instance = null;
                    continue;
                }

                //instance.mesh = Instantiate(model.prefab);
                //if (instance.mesh == null)
                //{
                //    Log.UserError("KK: Could not find " + model.mesh + ".mu! Did the modder forget to include it or did you actually install it?");
                //    instance = null;
                //    continue;
                //}

                // create RadialPosition, If we don't have one.
                if (instance.RadialPosition.Equals(Vector3.zero) && instance.RelativePosition.Equals(Vector3.zero))
                {
                    if (instance.RefLatitude != 361f && instance.RefLongitude != 361f)
                    {
                        instance.RadialPosition = (instance.CelestialBody.GetRelSurfaceNVector(instance.RefLatitude, instance.RefLongitude).normalized * instance.CelestialBody.Radius);
                        Log.UserInfo("creating new RadialPosition for: " + instance.configPath + " " + instance.RadialPosition.ToString());
                    }
                    else
                    {
                        Log.UserError("Neither RelativePosition, RadialPosition or RefLatitude+RefLongitude found: " + instance.configPath);
                        continue;
                    }
                }

                instance.Orientate();

                if (!StaticDatabase.HasInstance(instance))
                {
                    instance.Destroy();
                    continue;
                }

                //instance.TrySpawn();

                // before the launch site: registering a launch site spawns the static (instance.mesh), and its grass
                // modules read their settings from grassColor2Configs when they start
                instance.grassColor2Configs = instanceCfgNode.GetNodes("GrassColor2").ToList();

                LaunchSiteManager.AttachLaunchSite(instance, instanceCfgNode);
                AttachFacilities(instance, instanceCfgNode);




                // update the references
                foreach (var facility in instance.myFacilities)
                {
                    facility.staticInstance = instance;
                }

                instance.Deactivate();

            }
        }


        /// <summary>
        /// Loads the models and creates the prefab objects, which are referenced by the instance loader
        /// </summary>
		public void LoadModels()
        {
            UrlDir.UrlConfig[] configs = GameDatabase.Instance.GetConfigs("STATIC");

            foreach (UrlDir.UrlConfig conf in configs)
            {

                // ignore referenced objects
                if (conf.config.HasValue("pointername"))
                {
                    if ((!String.IsNullOrEmpty(conf.config.GetValue("pointername")) && !conf.config.GetValue("pointername").Equals("none", StringComparison.CurrentCultureIgnoreCase)))
                    {
                        continue;
                    }
                }
                // Check if an modelname is set we can use, else set one
                string modelName = conf.config.GetValue("name");
                if (String.IsNullOrEmpty(modelName))
                {
                    Log.UserWarning("No Name Found in configuration : " + conf.url.Substring(0, conf.url.LastIndexOf('/')) + ".cfg");
                    string modelTitle = conf.config.GetValue("title");
                    // no title either: fall through to the config-path fallback below instead of throwing
                    modelName = String.IsNullOrEmpty(modelTitle) ? "" : Regex.Replace(modelTitle, @"\s+", "");
                    if (String.IsNullOrEmpty(modelName))
                    {
                        modelName = conf.url.Substring(0, conf.url.LastIndexOf('/')) + ".cfg";
                    }
                    if (!String.IsNullOrEmpty(modelName))
                    {
                        conf.config.SetValue("name", modelName, true);
                    }
                    else
                    {
                        Log.Error("No Name Found in configuration : " + conf.url.Substring(0, conf.url.LastIndexOf('/')) + ".cfg");
                        continue;
                    }
                }

                StaticModel model = new StaticModel
                {
                    path = Path.GetDirectoryName(Path.GetDirectoryName(conf.url)).Replace("\\", "/"),
                    name = modelName,
                    config = conf.url,
                    configPath = conf.url.Substring(0, conf.url.LastIndexOf('/')) + ".cfg"
                };

                ConfigParser.ParseModelConfig(model, conf.config);

                if (String.IsNullOrEmpty(model.mesh))
                {
                    Log.UserError("No mesh found in configuration, skipping: " + model.configPath);
                    continue;
                }

                if (model.mesh.Contains('.'))
                {
                    model.mesh = model.mesh.Substring(0, model.mesh.LastIndexOf('.'));
                    //                model.settings = KKAPI.loadConfig(conf.config, KKAPI.getModelSettings());
                }
                model.prefab = GameDatabase.Instance.GetModelPrefab(model.path + "/" + model.mesh);

                if (model.prefab == null)
                {
                    Log.UserError("Could not find " + model.path + "/" + model.mesh + ".mu!");
                    continue;
                }

                //foreach (MeshRenderer renderer in model.prefab.GetComponentsInChildren<MeshRenderer>(true))
                //{
                //    renderer.sharedMaterial.shader = KKGraphics.GetShader("Standard");
                //}
                //model.prefab.isStatic = true;
                //StaticBatchingUtility.Combine(model.prefab);

                foreach (ConfigNode ins in conf.config.GetNodes("MODULE"))
                {
                    StaticModule module = new StaticModule();
                    foreach (ConfigNode.Value value in ins.values)
                    {
                        switch (value.name)
                        {
                            case "namespace":
                                module.moduleNamespace = value.value;
                                break;
                            case "name":
                                module.moduleClassname = value.value;
                                break;
                            default:
                                module.moduleFields.Add(value.name, value.value);
                                break;
                        }
                    }

                    // grass: a KKTerrain module (drawn like the terrain underneath) instead of a GrasColor or GrassColor2 module
                    KKTerrain.ReplaceGrassModule(module, model.name);

                    // check for unused AdvTexture Modules
                    if (module.moduleClassname == "AdvancedTextures")
                    {
                        bool transformFound = false;
                        string transforms = "";
                        string[] seperators = new string[] { " ", ",", ";" };
                        List<string> targetTransforms = new List<string> { "Any" };

                        if (module.moduleFields.ContainsKey("transforms"))
                        {
                            transforms = module.moduleFields["transforms"];
                            targetTransforms = transforms.Split(seperators, StringSplitOptions.RemoveEmptyEntries).ToList();
                            foreach (MeshRenderer renderer in model.prefab.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                if (!transforms.Equals("Any", StringComparison.CurrentCultureIgnoreCase) && !targetTransforms.Contains(renderer.transform.name))
                                {
                                    continue;
                                }
                                transformFound = true;
                            }
                        }
                        else
                        {
                            transformFound = true;
                        }
                        if (!transformFound)
                        {
                            //Log.Normal("Adv Texture Preload: transforms not found: " + transforms + " on model: " + model.name);
                            continue;
                        }
                    }
                    if (model.modules == null)
                    {
                        model.modules = new List<StaticModule>();
                    }
                    model.modules.Add(module);
                }

                if (model.keepConvex != true)
                {
                    foreach (MeshCollider collider in model.prefab.GetComponentsInChildren<MeshCollider>(true))
                    {
                        Log.Debug("Making collider " + collider.name + " concave.");
                        collider.convex = false;
                    }
                }

                StaticDatabase.RegisterModel(model, modelName);
            }
        }

        /// <summary>
        /// loads all statics with a pointername?!?
        /// </summary>
        public void LoadModelInstances()
        {
            UrlDir.UrlConfig[] configs = GameDatabase.Instance.GetConfigs("STATIC");
            foreach (UrlDir.UrlConfig conf in configs)
            {
                string modelname;
                if (conf.config.HasValue("pointername") && !String.IsNullOrEmpty(conf.config.GetValue("pointername")))
                {
                    modelname = conf.config.GetValue("pointername");
                }
                else
                {
                    //continue;
                    modelname = conf.config.GetValue("name");
                }

                StaticModel model = StaticDatabase.GetModelByName(modelname);
                if (model != null)
                {
                    LoadInstances(conf, model);
                }
                else { Log.UserError("No Model named " + modelname + " found as defined in: " + conf.url.Substring(0, conf.url.LastIndexOf('/')) + ".cfg"); }
            }
        }


        /// <summary>
        /// Parses a cfgnode and adds a corresponding facility component to the static instance.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="cfgNode"></param>
        internal static void AttachFacilities(StaticInstance instance, ConfigNode cfgNode)
        {
            if (!cfgNode.HasValue("FacilityType") && !cfgNode.HasNode("Facility"))
            {
                return;
            }

            KKFacilityType facType;
            try
            {
                facType = (KKFacilityType)Enum.Parse(typeof(KKFacilityType), cfgNode.GetValue("FacilityType"), true);
            }
            catch(ArgumentException ex)
            {
                instance.legacyfacilityID = cfgNode.GetValue("FacilityType");
                instance.FacilityType = "None";
                instance.facilityType = KKFacilityType.None;
                facType = KKFacilityType.None;
                Log.UserWarning(ex.Message);
                //Log.UserError("Unknown Facility Type: " + cfgNode.GetValue("FacilityType") + " in file: " + instance.configPath );
            }


            if (facType == KKFacilityType.None && !cfgNode.HasNode("Facility"))
            {
                return;

            }
            // Stuff for recursive Facilities
            instance.facilityType = facType;
            instance.FacilityType = cfgNode.GetValue("FacilityType");

            switch (facType)
            {
                case KKFacilityType.Merchant:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<Merchant>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.Storage:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<Storage>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.GroundStation:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<GroundStation>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.TrackingStation:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<GroundStation>().ParseConfig(cfgNode));
                    instance.facilityType = KKFacilityType.GroundStation;
                    break;
                case KKFacilityType.FuelTanks:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<FuelTanks>().ParseConfig(cfgNode));
                    instance.facilityType = KKFacilityType.Merchant;
                    break;
                case KKFacilityType.Research:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<Research>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.Business:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<Business>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.Hangar:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<Hangar>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.Barracks:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<Barracks>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.LandingGuide:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<LandingGuide>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.TouchdownGuideL:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<TouchdownGuideL>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.TouchdownGuideR:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<TouchdownGuideR>().ParseConfig(cfgNode));
                    break;
                case KKFacilityType.RecoveryBase:
                    instance.myFacilities.Add(instance.gameObject.AddComponent<RecoveryBase>().ParseConfig(cfgNode));
                    break;
            }


            //attach multiple failities
            foreach (ConfigNode facNode in cfgNode.GetNodes("Facility"))
            {
                AttachFacilities(instance, facNode);
            }

        }


        /// <summary>
        /// saves the model definition and the direct instances
        /// </summary>
        /// <param name="mModelToSave"></param>
        internal void SaveModelConfig(StaticModel mModelToSave)
        {
            StaticModel model = StaticDatabase.GetModelByName(mModelToSave.name);


            ConfigNode staticNode = new ConfigNode("STATIC");
            ConfigNode modelConfig = GameDatabase.Instance.GetConfigNode(model.config);

            ConfigParser.WriteModelConfig(model, modelConfig);


            modelConfig.RemoveNodes("Instances");

            foreach (StaticInstance instance in StaticDatabase.GetInstancesFromModel(model))
            {
                if (instance.isInSavegame) continue;

                ConfigNode inst = new ConfigNode("Instances");
                ConfigParser.WriteInstanceConfig(instance, inst);
                modelConfig.nodes.Add(inst);
            }

            staticNode.AddNode(modelConfig);
            staticNode.Save(KSPUtil.ApplicationRootPath + "GameData/" + model.configPath, "Generated by Kerbal Konstructs");

        }

        /// <summary>
        /// This saves all satic objects to thier instance files.. 
        /// </summary>
        public void SaveObjects()
        {
            ConfigUtil.CreateNewInstanceDirIfNeeded();

            SaveGroupCenters();

            HashSet<string> processedInstances = new HashSet<string>();
            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                if (instance.isInSavegame)
                {
                    continue;
                }

                // ignore allready processed cfg files
                if (processedInstances.Contains(instance.configPath))
                {
                    continue;
                }

                if (instance.configPath == instance.model.configPath)
                {
                    SaveModelConfig(instance.model);
                }
                else
                {
                    // find all instances with the same configPath. 
                    instance.SaveConfig();
                }

                processedInstances.Add(instance.configPath);
            }

            // check for orqhaned files
            foreach (StaticInstance deletedInstance in deletedInstances)
            {
                if (!processedInstances.Contains(deletedInstance.configPath))
                {
                    if (deletedInstance.configPath == deletedInstance.model.configPath)
                    {
                        // keep the mode definition
                        SaveModelConfig(deletedInstance.model);
                    }
                    else
                    {
                        if (!String.IsNullOrEmpty(deletedInstance.configPath))
                        {
                            // remove the file
                            File.Delete(KSPUtil.ApplicationRootPath + "GameData/" + deletedInstance.configPath);
                        }
                    }
                }
                processedInstances.Add(deletedInstance.configPath);

            }
            deletedInstances.Clear();

            ConfigParser.SaveAllMapDecals();

            // the editors' "unsaved" marks
            UI2.InstanceEditor.MarkAllSaved();
            UI2.GroupEditor.MarkAllSaved();
            UI2.TerrainEditor.MarkAllSaved();
        }

        internal void SaveGroupCenters()
        {
            StaticDatabase.allGroupCenters.Where(g => g.isInSavegame && !string.IsNullOrEmpty(g.configPath)).ToList().ForEach(g => deletedGroups.Add(g));

            foreach (GroupCenter center in deletedGroups)
            {
                if (File.Exists(KSPUtil.ApplicationRootPath + "GameData/" + center.configPath))
                {
                    File.Delete(KSPUtil.ApplicationRootPath + "GameData/" + center.configPath);
                }
            }
            deletedGroups.Clear();

            foreach (GroupCenter center in StaticDatabase.allGroupCenters)
            {
                center.Save();
            }
        }


        internal bool hasDeletedInstances
        {
            get
            {
                return (deletedInstances.Count > 0 || deletedGroups.Count > 0);
            }
        }



        /// <summary>
        /// Removes a static on behalf of the player or a mod: tells API.OnStaticRemoved first (while the static still
        /// exists), removes its launch site like API.RemoveLaunchSite (OnLaunchSiteRemoved, ILS entry, default and last
        /// used launch sites fall back to the KSC), then deletes it. Unloading statics (save game, scene) uses
        /// DeleteInstance or StaticInstance.Destroy, without the events.
        /// </summary>
        public void RemoveInstance(StaticInstance instance)
        {
            if (instance == null)
            {
                return;
            }
            API.OnStaticRemoved.Invoke(instance);
            if (instance.hasLauchSites && instance.launchSite != null)
            {
                LaunchSiteManager.RemoveLaunchSiteFromStatic(instance.launchSite);
            }
            DeleteInstance(instance);
        }


        public void DeleteInstance(StaticInstance Instance)
        {
            if (selectedInstance == Instance)
            {
                DeselectObject(true, false);
            }

            InputLockManager.RemoveControlLock("KKShipLock");
            InputLockManager.RemoveControlLock("KKEVALock");
            InputLockManager.RemoveControlLock("KKCamModes");
            InputLockManager.RemoveControlLock("KKCamModes2");
            InputLockManager.RemoveControlLock("KKActions");


            if (camControl.active)
            {
                camControl.disable();
            }

            if (StaticsEditorGUI.instance.snapTargetInstance == Instance)
            {
                StaticsEditorGUI.instance.snapTargetInstance = null;
            }

            Log.Debug("deleteObject");

            // check later when saving if this file is empty
            deletedInstances.Add(Instance);

            Instance.Destroy();
        }



        /// <summary>
        /// Selects an object for editing
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="isEditing"></param>
        /// <param name="bFocus"></param>
        /// <param name="bPreview"></param>
        public static void SelectInstance(StaticInstance instance, bool isEditing)
        {
            InputLockManager.SetControlLock(ControlTypes.ALL_SHIP_CONTROLS, "KKShipLock");
            InputLockManager.SetControlLock(ControlTypes.EVA_INPUT, "KKEVALock");
            InputLockManager.SetControlLock(ControlTypes.ALLBUTCAMERAS, "KKCamModes");
            InputLockManager.SetControlLock(ControlTypes.CAMERAMODES, "KKCamModes2");
            InputLockManager.SetControlLock(ControlTypes.ACTIONS_ALL, "KKActions");

            if (selectedInstance != null)
            {
                DeselectObject(true, true);
            }

            if (camControl.active)
            {
                camControl.disable();
            }

            camControl.enable(instance.gameObject);

            //obj.preview = bPreview;
            selectedInstance = instance;
            if (isEditing)
            {
                if (!selectedInstance.isActive)
                {
                    selectedInstance.Activate();
                }
                selectedInstance.ToggleAllColliders(false);
            }
        }

        public static void DeselectObject(bool disableCam, bool enableColliders)
        {
            if (selectedInstance != null)
            {
                /* selectedObject.editing = false;
				if (enableColliders) selectedObject.ToggleAllColliders(true);
                */

                selectedInstance.DeselectObject(enableColliders);
                selectedInstance = null;
            }

            InputLockManager.RemoveControlLock("KKShipLock");
            InputLockManager.RemoveControlLock("KKEVALock");
            InputLockManager.RemoveControlLock("KKCamModes");
            InputLockManager.RemoveControlLock("KKCamModes2");
            InputLockManager.RemoveControlLock("KKActions");

            if (disableCam)
            {
                camControl.disable();
            }
        }

        #endregion


        #region Get Methods


        public CelestialBody GetCurrentBody()
        {
            return currentBody;
            //ToDo: FlightGlobals.currentMainBody;
        }

        #endregion

        #region Config Methods

        /// <summary>
        /// Loads the settings of KK
        /// </summary>
        /// <returns></returns>
        public void LoadKKConfig(ConfigNode kkConfigNode)
        {

            ConfigNode cfg = null;

            if (kkConfigNode.HasNode("KKSettings"))
            {
                cfg = kkConfigNode.GetNode("KKSettings");
            }

            if (cfg != null)
            {
                foreach (FieldInfo f in GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (Attribute.IsDefined(f, typeof(KSPField)))
                    {
                        if (cfg.HasValue(f.Name))
                        {
                            //Log.Normal("setting value of: " + f.Name + " to´: " + Convert.ChangeType(cfg.GetValue(f.Name), f.FieldType).ToString());
                            f.SetValue(this, Convert.ChangeType(cfg.GetValue(f.Name), f.FieldType));
                        }
                    }
                }
            }
            else
            {
                Log.UserWarning("Settings could not be loaded");
            }
        }

        /// <summary>
        /// Saves the default settings of KK
        /// </summary>
        public void SaveKKConfig(ConfigNode kkConfigNode)
        {
            ConfigNode cfg;
            if (kkConfigNode.HasNode("KKSettings"))
            {
                cfg = kkConfigNode.GetNode("KKSettings");
                cfg.ClearData();
            }
            else
            {
                cfg = kkConfigNode.AddNode("KKSettings");
            }


            foreach (FieldInfo f in GetType().GetFields())
            {
                if (Attribute.IsDefined(f, typeof(KSPField)))
                {
                    cfg.AddValue(f.Name, f.GetValue(this));
                }
            }
        }

        #endregion

    }

}
