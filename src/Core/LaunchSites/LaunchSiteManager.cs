using KerbalKonstructs.UI;
using KSP.Localization;
using KSP.UI.Screens;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;


namespace KerbalKonstructs.Core
{
    public class LaunchSiteManager
    {
        private static List<KKLaunchSite> launchSites = new List<KKLaunchSite>();
        private static string currentLaunchSite
        {
            get
            {
                return KerbalKonstructs.instance.lastLaunchSiteUsed;
            }
            set
            {
                KerbalKonstructs.instance.lastLaunchSiteUsed = value;
            }
        }
        
        public static float rangeNearestOpenBase = 0f;
        public static string nearestOpenBase = "";
        public static float rangeNearestBase = 0f;
        public static string nearestBase = "";

        internal static KKLaunchSite runway = new KKLaunchSite { isSquad = true };
        internal static KKLaunchSite launchpad = new KKLaunchSite { isSquad = true };
        internal static KKLaunchSite ksc2 = new KKLaunchSite { isSquad = true };

        private static List<PSystemSetup.SpaceCenterFacility> KKFacilities = null;

        // Handy get of all launchSites
        public static KKLaunchSite[] allLaunchSites = null;

        public static List<string> launchSiteNames = new List<string>();


        // API for Kerbal Construction Time not for internal use
        public static List<KKLaunchSite> AllLaunchSites
        {
            get
            {
                return allLaunchSites.ToList();
            }
        }


        private static float getKSCLon
        {
            get
            {
                CelestialBody body = ConfigUtil.GetCelestialBody("HomeWorld");
                var mods = body.pqsController.transform.GetComponentsInChildren(typeof(PQSCity), true);
                double retval = 0d;

                foreach (var m in mods)
                {
                    PQSCity mod = m as PQSCity;
                    if (mod.name == "KSC")
                    {
                        retval = (KKMath.GetLongitudeInDeg(mod.repositionRadial));
                        break;
                    }
                }
                return (float)retval;
            }
        }

        private static float getKSCLat
        {
            get
            {
                CelestialBody body = ConfigUtil.GetCelestialBody("HomeWorld");
                var mods = body.pqsController.transform.GetComponentsInChildren(typeof(PQSCity), true);
                double retval = 0d;

                foreach (var m in mods)
                {
                    PQSCity mod = m as PQSCity;
                    if (mod.name == "KSC")
                    {
                        retval = (KKMath.GetLatitudeInDeg(mod.repositionRadial));
                        break;
                    }
                }
                return (float)retval;
            }
        }

        /// <summary>
        /// prefills LaunchSiteManager with the runway and the KSC
        /// </summary>
        private static void AddKSC()
        {
            StaticInstance rwInstance = new StaticInstance();
            rwInstance.gameObject = Resources.FindObjectsOfTypeAll<Upgradeables.UpgradeableObject>().Where(x => x.name == "FlagPole").First().gameObject;
            rwInstance.RefLatitude = getKSCLat;
            rwInstance.RefLongitude = getKSCLon;
            rwInstance.CelestialBody = ConfigUtil.GetCelestialBody("HomeWorld");
            rwInstance.RadialPosition = rwInstance.radialPosition;
            rwInstance.hasLauchSites = true;
            rwInstance.launchSite = runway;

            StaticInstance padInstance = new StaticInstance();
            padInstance.gameObject = Resources.FindObjectsOfTypeAll<Upgradeables.UpgradeableObject>().Where(x => x.name == "FlagPole").First().gameObject;
            padInstance.RefLatitude = getKSCLat;
            padInstance.RefLongitude = getKSCLon;
            padInstance.CelestialBody = ConfigUtil.GetCelestialBody("HomeWorld");
            padInstance.RadialPosition = rwInstance.radialPosition;
            padInstance.hasLauchSites = true;
            padInstance.launchSite = launchpad;

            runway.staticInstance = rwInstance;
            runway.isSquad = true;
            runway.isStockSite = true;
            runway.LaunchSiteName = "Runway";
            runway.LaunchSiteAuthor = "Squad";
            runway.LaunchSiteType = SiteType.SPH;
            runway.sitecategory = LaunchSiteCategory.Runway;
            runway.logo = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/KSCRunway", false);
            runway.LaunchSiteDescription = "The KSC runway is a concrete runway measuring about 2.5km long and 70m wide, on a magnetic heading of 90/270. It is not uncommon to see burning chunks of metal sliding across the surface.";
            runway.body = ConfigUtil.GetCelestialBody("HomeWorld");
            runway.refLat = (float)rwInstance.RefLatitude;
            runway.refLon = (float)rwInstance.RefLongitude;
            runway.refAlt = 69f;
            runway.LaunchSiteLength = 2500f;
            runway.LaunchSiteWidth = 0f;
            runway.InitialCameraRotation = -60f;
            runway.staticInstance.mesh = rwInstance.gameObject;
            runway.SetOpen();

            launchpad.staticInstance = padInstance;
            launchpad.isSquad = true;
            launchpad.isStockSite = true;
            launchpad.LaunchSiteName = "LaunchPad";
            launchpad.LaunchSiteAuthor = "Squad";
            launchpad.LaunchSiteType = SiteType.VAB;
            launchpad.sitecategory = LaunchSiteCategory.RocketPad;
            launchpad.logo = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/KSCLaunchpad", false);
            launchpad.LaunchSiteDescription = "The KSC launchpad is a platform used to fire screaming Kerbals into the kosmos. There was a tower here at one point but for some reason nobody seems to know where it went...";
            launchpad.body = ConfigUtil.GetCelestialBody("HomeWorld");
            launchpad.refLat = getKSCLat;
            launchpad.refLon = getKSCLon;
            launchpad.refAlt = 72;
            launchpad.LaunchSiteLength = 0f;
            launchpad.LaunchSiteWidth = 0f;
            launchpad.InitialCameraRotation = -60f;
            launchpad.staticInstance.mesh = Resources.FindObjectsOfTypeAll<Upgradeables.UpgradeableObject>().Where(x => x.name == "FlagPole").First().gameObject;
            launchpad.SetOpen();


            AddLaunchSite(runway);
            AddLaunchSite(launchpad);
        }

        public static void AddKSC2()
        {
            CelestialBody body = ConfigUtil.GetCelestialBody("HomeWorld");
            var mods = body.pqsController.transform.GetComponentsInChildren<PQSCity>(true);
            PQSCity ksc2PQS = null;

            foreach (var m in mods)
            {
                if (m.name == "KSC2")
                {
                    ksc2PQS = m;
                    break;
                }
            }

            if (ksc2PQS == null)
            {
                return;
            }

            StaticInstance ksc2Instance = new StaticInstance();

            ksc2Instance.gameObject = ksc2PQS.gameObject;
            //ksc2Instance.gameObject = ksc2PQS.gameObject.GetComponentsInChildren<Transform>(true).Where(x => x.name.Equals("launchpad", StringComparison.CurrentCultureIgnoreCase)).FirstOrDefault().gameObject;
            ksc2Instance.hasLauchSites = true;
            //ksc2Instance.pqsCity = ksc2PQS;
            ksc2Instance.RadialPosition = ksc2PQS.repositionRadial;
            ksc2Instance.RefLatitude = KKMath.GetLatitudeInDeg(ksc2PQS.repositionRadial);
            ksc2Instance.RefLongitude = KKMath.GetLongitudeInDeg(ksc2PQS.repositionRadial);
            ksc2Instance.CelestialBody = body;
            ksc2Instance.groupCenter = StaticDatabase.GetGroupCenter(body.name + "_KSC2_Builtin");

            ksc2.staticInstance = ksc2Instance;
            ksc2.LaunchSiteName = "KSC2";
            ksc2.LaunchPadTransform = "launchpad/PlatformPlane";

            ksc2.LaunchSiteAuthor = "KerbalKonstructs";
            ksc2.logo = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/DefaultSiteLogo", false);
            ksc2.LaunchSiteType = SiteType.VAB;
            ksc2.sitecategory = LaunchSiteCategory.RocketPad;
            ksc2.LaunchSiteDescription = "The hidden KSC2";
            ksc2.body = ConfigUtil.GetCelestialBody("HomeWorld");
            ksc2.refLat = (float)ksc2Instance.RefLatitude;
            ksc2.refLon = (float)ksc2Instance.RefLongitude;
            ksc2.refAlt = (float)(body.pqsController.GetSurfaceHeight(ksc2PQS.repositionRadial) - body.Radius);
            ksc2.LaunchSiteLength = 15f;
            ksc2.LaunchSiteWidth = 15f;
            ksc2.InitialCameraRotation = 135f;
            ksc2.staticInstance.mesh = ksc2PQS.gameObject;
            ksc2.OpenCost = 1f;
            ksc2.SetClosed();
            ksc2.LaunchSiteIsHidden = true;
            ksc2.isSquad = true;

            ksc2Instance.launchSite = ksc2;
            ksc2Instance.groupCenter.launchsites.Add(ksc2);

            RegisterLaunchSite(ksc2);
        }


        internal static void AddKSCSites ()
        {
            AddKSC();
            AddKSC2();
            AddKSPLaunchSites();
            // their camera views and previews, which ship with KK
            BuiltinSiteViews.LoadAll();
        }


        /// <summary>
        /// KSP's own launch sites (PSystemSetup.LaunchSites: Making History's Desert Airfield, Desert Launch Site and
        /// Woomerang Launch Site, and sites other mods define the same way) as KK sites, like the KSC's LaunchPad and
        /// Runway: in KK's lists, map icons and features, but launched from by KSP (isStockSite: no KSP facility, so
        /// KSP's launch site picker doesn't list them twice; KSP decides when they are valid). Their statics are KSP's
        /// PQSCity2 (or PQSCity) objects, in their built-in groups.
        /// </summary>
        private static void AddKSPLaunchSites()
        {
            if (PSystemSetup.Instance == null || PSystemSetup.Instance.LaunchSites == null)
            {
                return;
            }
            foreach (LaunchSite stockSite in PSystemSetup.Instance.LaunchSites)
            {
                if (stockSite == null || string.IsNullOrEmpty(stockSite.name) || launchSiteNames.Contains(stockSite.name))
                {
                    continue;
                }
                try
                {
                    AddKSPLaunchSite(stockSite);
                }
                catch (System.Exception e)
                {
                    Log.UserWarning("Could not add KSP's launch site " + stockSite.name + ": " + e);
                }
            }
        }


        private static void AddKSPLaunchSite(LaunchSite stockSite)
        {
            // the static: KSP's launch site transform (its spawn points' URLs are relative to it), else its city
            PQSCity2 city2 = stockSite.pqsCity2;
            PQSCity city = stockSite.pqsCity;
            GameObject siteObject = null;
            if (stockSite.launchSiteTransform != null)
            {
                siteObject = stockSite.launchSiteTransform.gameObject;
                if (city2 == null && city == null)
                {
                    city2 = siteObject.GetComponentInParent<PQSCity2>();
                    city = (city2 == null) ? siteObject.GetComponentInParent<PQSCity>() : null;
                }
            }
            else if (city2 != null)
            {
                siteObject = city2.gameObject;
            }
            else if (city != null)
            {
                siteObject = city.gameObject;
            }
            CelestialBody body = (siteObject != null) ? siteObject.GetComponentInParent<CelestialBody>() : null;
            if (body == null && !string.IsNullOrEmpty(stockSite.pqsName))
            {
                body = ConfigUtil.GetCelestialBody(stockSite.pqsName);
            }
            if (siteObject == null || (city2 == null && city == null) || body == null || body.pqsController == null)
            {
                Log.Normal("KSP's launch site " + stockSite.name + " has no object or body: not added");
                return;
            }

            double latitude, longitude;
            if (city2 != null)
            {
                latitude = city2.lat;
                longitude = city2.lon;
            }
            else
            {
                latitude = KKMath.GetLatitudeInDeg(city.repositionRadial);
                longitude = KKMath.GetLongitudeInDeg(city.repositionRadial);
            }
            double altitude = body.pqsController.GetSurfaceHeight(body.GetRelSurfaceNVector(latitude, longitude)) - body.Radius;

            string cityKey = body.name + "_" + (city2 != null ? city2.name : city.name) + "_Builtin";
            GroupCenter group = (city2 != null)
                ? BuiltinCenters.GetOrAddPQSCity2Center(city2, body)
                : (StaticDatabase.HasGroupCenter(cityKey) ? StaticDatabase.GetGroupCenter(cityKey) : null);
            if (group == null)
            {
                Log.Normal("KSP's launch site " + stockSite.name + " has no built-in group: not added");
                return;
            }

            StaticInstance instance = new StaticInstance();
            instance.gameObject = siteObject;
            instance.mesh = siteObject;
            instance.hasLauchSites = true;
            instance.CelestialBody = body;
            instance.RefLatitude = latitude;
            instance.RefLongitude = longitude;
            instance.RadialPosition = KKMath.GetRadiadFromLatLng(body, latitude, longitude);
            instance.groupCenter = group;

            KKLaunchSite site = new KKLaunchSite();
            site.staticInstance = instance;
            site.isSquad = true;
            site.isStockSite = true;
            site.LaunchSiteName = stockSite.name;
            site.LaunchSiteAuthor = "Squad";
            site.LaunchSiteType = (stockSite.editorFacility == EditorFacility.SPH) ? SiteType.SPH : SiteType.VAB;
            site.sitecategory = (site.LaunchSiteType == SiteType.SPH) ? LaunchSiteCategory.Runway : LaunchSiteCategory.RocketPad;
            site.logo = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/DefaultSiteLogo", false);
            site.LaunchSiteDescription = string.IsNullOrEmpty(stockSite.launchSiteName) ? stockSite.name : Localizer.Format(stockSite.launchSiteName);
            site.body = body;
            site.refLat = (float)latitude;
            site.refLon = (float)longitude;
            site.refAlt = (float)altitude;
            if (stockSite.spawnPoints != null && stockSite.spawnPoints.Length > 0 && stockSite.spawnPoints[0] != null)
            {
                site.LaunchPadTransform = stockSite.spawnPoints[0].spawnTransformURL;
            }
            site.InitialCameraRotation = (city2 != null) ? (float)city2.rotation : 0f;
            site.SetOpen();

            instance.launchSite = site;
            AddLaunchSite(site);
            group.launchsites.Add(site);
            Log.Normal("KSP's launch site " + site.LaunchSiteName + " (" + site.LaunchSiteDescription + ", " + site.LaunchSiteType + ") added on " + body.name + " in " + group.Group);
        }



        /// <summary>
        /// contructor
        /// </summary>
        internal static void AttachLaunchSite(StaticInstance instance, ConfigNode instanceNode)
        {
            if (instanceNode.HasValue("LaunchPadTransform") && !string.IsNullOrEmpty(instanceNode.GetValue("LaunchPadTransform")) && instanceNode.HasValue("LaunchSiteName") && !string.IsNullOrEmpty(instanceNode.GetValue("LaunchSiteName")))
            {
                // legacy Launchsite within instanceNode
                CreateLaunchSite(instance, instanceNode);
            }
            else
            {
                // check for new LaunchSite ConfigNode
                if (instanceNode.HasNode("LaunchSite"))
                {
                    ConfigNode lsNode = instanceNode.GetNode("LaunchSite");
                    if (lsNode.HasValue("LaunchPadTransform") && !string.IsNullOrEmpty(lsNode.GetValue("LaunchPadTransform")) && lsNode.HasValue("LaunchSiteName") && !string.IsNullOrEmpty(lsNode.GetValue("LaunchSiteName")))
                    {
                        // legacy Launchsite within instanceNode
                        CreateLaunchSite(instance, lsNode);
                    }
                }
            }
        }


        /// <summary>
        /// Called when a Launchsite is closed
        /// </summary>
        public static void CloseLaunchSite(KKLaunchSite site)
        {
            site.SetClosed();
            if (HighLogic.LoadedScene == GameScenes.EDITOR)
            {
                Log.Normal("Close: " + site.LaunchSiteName);
                AlterMHSelector();
            }
        }

        /// <summary>
        /// Function that is called when a launchSite is opened
        /// </summary>
        public static void OpenLaunchSite(KKLaunchSite site)
        {
            if (site.staticInstance.isSpawned && site.staticInstance.destructible != null)
            {
                site.staticInstance.TrySpawn();
                site.staticInstance.destructible.Reset();
            }

            site.staticInstance.isDestroyed = false;
            site.SetOpen();
            if (HighLogic.LoadedScene == GameScenes.EDITOR)
            {
                Log.Normal("OpenSite: " + site.LaunchSiteName);
                AlterMHSelector();
            }
        }


        /// <summary>
        /// Creates a new LaunchSite out of a cfg-node and Registers it with RegisterLaunchSite
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="cfgNode"></param>
        internal static void CreateLaunchSite(StaticInstance instance, ConfigNode cfgNode)
        {
            //instance.TrySpawn();
            KKLaunchSite mySite = new KKLaunchSite();
            mySite.ParseLSConfig(instance, cfgNode);
            instance.hasLauchSites = true;
            instance.launchSite = mySite;
            RegisterLaunchSite(mySite);
            instance.groupCenter.launchsites.Add(mySite);
            if (mySite.LaunchSiteIsHidden)
            {
                instance.groupCenter.hidden = true;
            }
        }

        /// <summary>
        /// Registers the a created LaunchSite to the PSystemSetup and LaunchSiteManager
        /// </summary>
        /// <param name="site"></param>
        private static readonly Dictionary<CelestialBody, PQS> standInPQS = new Dictionary<CelestialBody, PQS>();

        /// <summary>
        /// The PQS of a launch site's body for KSP's facility. A body without one (gas giant) gets a stand-in: KSP's launch
        /// (FlightDriver) calls facilityPQS.SetTarget and PSystemSetup.SetPQSActive(facilityPQS), and GetLaunchSiteBody
        /// finds the body with facilityPQS.GetComponentInParent&lt;CelestialBody&gt;(). The stand-in is a disabled PQS
        /// under the body's transform: never started (SetPQSActive only starts the PQS it collected at load), SetTarget
        /// only keeps the target.
        /// </summary>
        private static PQS FacilityPQS(CelestialBody body)
        {
            if (body.pqsController != null)
            {
                return body.pqsController;
            }
            PQS pqs;
            if (standInPQS.TryGetValue(body, out pqs) && pqs != null)
            {
                return pqs;
            }
            // added while inactive and disabled: none of its Unity messages (Start, Update) run
            GameObject holder = new GameObject(body.name);
            holder.SetActive(false);
            holder.transform.SetParent(body.transform, false);
            pqs = holder.AddComponent<PQS>();
            pqs.enabled = false;
            holder.SetActive(true);
            standInPQS[body] = pqs;
            Log.Normal("Stand-in PQS for the launch sites on " + body.name + " (no terrain)");
            return pqs;
        }


        public static void RegisterLaunchSite(KKLaunchSite site)
        {

            if (string.IsNullOrEmpty(site.LaunchSiteName))
            {
                Log.UserWarning("No LaunchSiteName specified:" + site);
                return;
            }


            if (site.isSquad)
            {
                if (site.staticInstance.mesh.transform.Find(site.LaunchPadTransform) == null)
                {
                    Log.UserWarning("Launch pad transform \"" + site.LaunchPadTransform + "\" missing for " + site.LaunchSiteName);
                    return;
                }
            }
            else
            {
                if (site.staticInstance.model.prefab.transform.Find(site.LaunchPadTransform) == null)
                {
                    Log.UserWarning("Launch pad transform \"" + site.LaunchPadTransform + "\" missing for " + site.LaunchSiteName);
                    return;
                }
            }

            KKFacilities = PSystemSetup.Instance.SpaceCenterFacilities.ToList();
            if (KKFacilities.Where(fac => fac.facilityName == site.LaunchSiteName).FirstOrDefault() != null)
            {

                Log.Error("Launch site " + site.LaunchSiteName + " already exists.");
                return;
            }


            //site.staticInstance.gameObject.transform.name = site.LaunchSiteName;
            //site.staticInstance.gameObject.name = site.LaunchSiteName;
            Log.Normal("Registering LaunchSite: " + site.LaunchSiteName + " isHidden: " + site.LaunchSiteIsHidden) ;
            PSystemSetup.SpaceCenterFacility spaceCenterFacility = new PSystemSetup.SpaceCenterFacility();
            spaceCenterFacility.name = site.LaunchSiteName;
            spaceCenterFacility.facilityDisplayName = site.LaunchSiteName;
            spaceCenterFacility.facilityName = site.LaunchSiteName;
            spaceCenterFacility.facilityPQS = FacilityPQS(site.staticInstance.CelestialBody);
            spaceCenterFacility.hostBody = site.staticInstance.CelestialBody;
            spaceCenterFacility.facilityTransform = site.staticInstance.mesh.transform;
            if (site.LaunchSiteType == SiteType.VAB)
            {
                spaceCenterFacility.editorFacility = EditorFacility.VAB;
            }
            else
            {
                spaceCenterFacility.editorFacility = EditorFacility.SPH;
            }
            spaceCenterFacility.pqsName = spaceCenterFacility.facilityPQS.gameObject.name;


            //if (site.staticInstance.groupCenter == null)
            //{
            //    spaceCenterFacility.facilityTransformName = site.staticInstance.gameObject.name;
            //}
            //else
            //{
            //    spaceCenterFacility.facilityTransformName = site.staticInstance.groupCenter.gameObject.name + "/" + site.staticInstance.gameObject.name + "/Mesh";
            //}
            // newFacility.facilityTransform = site.lsGameObject.transform.Find(site.LaunchPadTransform);
            //     newFacility.facilityTransformName = instance.gameObject.transform.name;

            PSystemSetup.SpaceCenterFacility.SpawnPoint spawnPoint = new PSystemSetup.SpaceCenterFacility.SpawnPoint
            {
                name = site.LaunchSiteName,
                spawnTransformURL = site.LaunchPadTransform
            };
            spawnPoint.Setup(spaceCenterFacility);
            spawnPoint.SetSpawnPointLatLonAlt();
            spaceCenterFacility.spawnPoints = new PSystemSetup.SpaceCenterFacility.SpawnPoint[] { spawnPoint };

            //spaceCenterFacility.Setup(new PQS[] { site.staticInstance.CelestialBody.pqsController });

            KKFacilities.Add(spaceCenterFacility);
            KKFacilities.Sort(delegate (PSystemSetup.SpaceCenterFacility a, PSystemSetup.SpaceCenterFacility b)
            {
                if (a.editorFacility == EditorFacility.None)
                {
                    return 1;
                }
                return (a.facilityDisplayName).CompareTo(b.facilityDisplayName);
            });

            PSystemSetup.Instance.SpaceCenterFacilities = KKFacilities.ToArray();
            site.spaceCenterFacility = spaceCenterFacility;

            if (site.staticInstance.destructible != null)
            {
                ScenarioDestructibles.RegisterDestructible(site.staticInstance.destructible, site.LaunchSiteName);
            }

            AddLaunchSite(site);

            if (site.staticInstance.gameObject != null)
            {
                CustomSpaceCenter.CreateFromLaunchsite(site);
            }


            //if (PSystemSetup.Instance.SpaceCenterFacilities.ToList().Where(fac => fac.facilityName == site.LaunchSiteName).FirstOrDefault() != null)
            //{
            //    Log.Normal("LaunchSite registered: " + site.LaunchSiteName);
            //}
            //else
            //{
            //    Log.Normal("LaunchSite registration failed: " + site.LaunchSiteName);
            //}

        }


        public static void AlterMHSelector()
        {
            Log.Normal("working on launchsites");
            if (!HighLogic.CurrentGame.Parameters.Difficulty.AllowOtherLaunchSites)
            {
                return;
            }

            RegisterMHLaunchSites(EditorDriver.editorFacility);
            // KK's sites are valid in this editor now: the current one is selected before the launch site list is rebuilt
            SelectInEditor(currentLaunchSite);

            KerbalKonstructs.calledByAlterMHSelector = true;
            GameEvents.onEditorRestart.Fire();

            KerbalKonstructs.calledByAlterMHSelector = false;
        }



        internal static void RegisterMHLaunchSites(EditorFacility facility)
        {
            foreach (KKLaunchSite site in allLaunchSites)
            {
                if (facility == EditorFacility.SPH && site.LaunchSiteType == SiteType.VAB)
                {
                    continue;
                }
                if (facility == EditorFacility.VAB && site.LaunchSiteType == SiteType.SPH)
                {
                    continue;
                }

                // KSP's own sites (KSC, Making History): KSP decides whether they are valid
                if (site.isStockSite || site.spaceCenterFacility == null)
                {
                    continue;
                }

                if (site.isOpen)
                {
                    site.spaceCenterFacility.editorFacility = facility;
                    //CreateMHLaunchSite(site, facility);
                }
                else
                {
                    site.spaceCenterFacility.editorFacility = EditorFacility.None;
                }
            }

            typeof(EditorDriver).GetMethod("setupValidLaunchSites", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            AddMissingValidSites(facility);
        }


        private static readonly FieldInfo editorDriverValidSites = typeof(EditorDriver).GetField("validLaunchSites", BindingFlags.NonPublic | BindingFlags.Static);

        /// <summary>
        /// KSP's list of the sites valid in an editor (EditorDriver.validLaunchSites), which the stock launch site
        /// picker shows and launchVessel checks. KK's open sites on other bodies didn't end up in it: the picker
        /// didn't show them, selected its first entry (the LaunchPad) instead and the vessel was launched from there.
        /// Every open KK site of this editor that is missing is added.
        /// </summary>
        private static void AddMissingValidSites(EditorFacility facility)
        {
            List<string> valid = editorDriverValidSites?.GetValue(null) as List<string>;
            if (valid == null)
            {
                return;
            }
            List<string> added = new List<string>();
            foreach (KKLaunchSite site in allLaunchSites)
            {
                if (site.spaceCenterFacility == null || !site.isOpen || site.spaceCenterFacility.editorFacility != facility)
                {
                    continue;
                }
                if (!valid.Contains(site.LaunchSiteName))
                {
                    valid.Add(site.LaunchSiteName);
                    added.Add(site.LaunchSiteName + " (" + site.body?.name + ")");
                }
            }
            if (added.Count > 0)
            {
                Log.Normal("Launch sites KSP left out of the " + facility + "'s list, added: " + string.Join(", ", added.ToArray()));
            }
        }


        /// <summary>
        /// Adds one KK site to KSP's valid sites of the open editor, when it may be launched from there
        /// (open, CheckLaunchSiteIsValid). Returns whether it is valid now.
        /// </summary>
        private static bool MakeValidInEditor(string siteName)
        {
            if (EditorDriver.ValidLaunchSite(siteName))
            {
                return true;
            }
            KKLaunchSite site = GetLaunchSiteByName(siteName);
            List<string> valid = editorDriverValidSites?.GetValue(null) as List<string>;
            if (valid == null || site == null || site.spaceCenterFacility == null || !site.isOpen || !CheckLaunchSiteIsValid(site))
            {
                return false;
            }
            valid.Add(siteName);
            Log.Normal("Launch site " + siteName + " (" + site.body?.name + ") added to KSP's valid sites of the " + EditorDriver.editorFacility);
            return true;
        }


        /// <summary>
        /// Rebuilds the stock launch site picker from KSP's valid sites, with KSP's selected one marked
        /// </summary>
        private static void ResetStockPicker()
        {
            KSP.UI.UILaunchsiteController picker = Resources.FindObjectsOfTypeAll<KSP.UI.UILaunchsiteController>().FirstOrDefault();
            if (picker == null)
            {
                return;
            }
            typeof(KSP.UI.UILaunchsiteController).GetMethod("resetItems", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(picker, null);
        }

        /// <summary>
        /// Removes the launchSite from the facilities
        /// </summary>
        /// <param name="site"></param>
        public static void UnregisterLaunchSite(KKLaunchSite site)
        {
            if (site.isOpen)
            {
                CloseLaunchSite(site);
            }

            List<PSystemSetup.SpaceCenterFacility> spaceCenters = new List<PSystemSetup.SpaceCenterFacility>();

            foreach (PSystemSetup.SpaceCenterFacility center in PSystemSetup.Instance.SpaceCenterFacilities)
            {
                if (center.facilityDisplayName == site.LaunchSiteName)
                {
                    Log.Normal("Launchsite: " + site.LaunchSiteName + " sucessfully unregistered");
                    continue;
                }
                else
                {
                    spaceCenters.Add(center);
                }
            }

            PSystemSetup.Instance.SpaceCenterFacilities = spaceCenters.ToArray();

        }


        /// <summary>
        /// Deletes a LaunchSite from the internal Database
        /// </summary>
        /// <param name="site2delete"></param>
        public static void DeleteLaunchSite(KKLaunchSite site2delete)
        {
            if (launchSites.Contains(site2delete))
            {
                launchSites.Remove(site2delete);

                CustomSpaceCenter csc = SpaceCenterManager.GetCSC(site2delete.LaunchSiteName);
                if (csc != null)
                {
                    SpaceCenterManager.spaceCenters.Remove(csc);
                }

                allLaunchSites = launchSites.OrderBy(ls => ls.staticInstance.Group).ThenBy(ls => ls.LaunchSiteName).ToArray();
                launchSiteNames.Remove(site2delete.LaunchSiteName);
                UnregisterLaunchSite(site2delete);
                LaunchSitesChanged();
            }
        }

        /// <summary>
        /// Adds a LaunchSite to the internal Database
        /// </summary>
        /// <param name="site2add"></param>
        internal static void AddLaunchSite(KKLaunchSite site2add)
        {
            launchSites.Add(site2add);
            launchSites.Sort(delegate (KKLaunchSite a, KKLaunchSite b)
            {
                return (a.LaunchSiteName).CompareTo(b.LaunchSiteName);
            });
            allLaunchSites = launchSites.OrderBy(ls => ls.staticInstance.Group).ThenBy(ls => ls.LaunchSiteName).ToArray();
            launchSiteNames.Add(site2add.LaunchSiteName);
            LaunchSitesChanged();
        }

        internal static KKLaunchSite GetCurrentLaunchSite()
        {
            string site = getCurrentLaunchSite();
            Log.Normal("retuning CurrentSite: " + site);
            return GetLaunchSiteByName(site);
        }


        /// <summary>
        /// Contract configurator API call
        /// </summary>
        /// <param name="siteName"></param>
        /// <param name="sState"></param>
        public static void setSiteOpenCloseState(string siteName, string state)
        {
            if (checkLaunchSiteExists(siteName))
            {
                if (state == "Open")
                {
                    GetLaunchSiteByName(siteName).SetOpen();
                }
                if (state == "Closed")
                {
                    GetLaunchSiteByName(siteName).SetClosed();
                }


            }
        }

        /// <summary>
        /// Contract configurator API call
        /// </summary>
        /// <param name="siteName"></param>
        public static void setSiteLocked(string siteName)
        {
        }

        /// <summary>
        /// Contract configurator API call
        /// </summary>
        /// <param name="siteName"></param>
        public static void setSiteUnlocked(string siteName)
        {
        }

        /// <summary>
        /// Contract configurator API call
        /// </summary>
        /// <param name="siteName"></param>
        /// <param name="sOpenCloseState"></param>
        /// <param name="fOpenCost"></param>
        public static void getSiteOpenCloseState(string siteName, out string sOpenCloseState, out float fOpenCost)
        {
            if (checkLaunchSiteExists(siteName))
            {
                KKLaunchSite site = GetLaunchSiteByName(siteName);
                sOpenCloseState = site.OpenCloseState;
                fOpenCost = site.OpenCost;
            }
            else
            {
                sOpenCloseState = "Open";
                fOpenCost = 0;
            }
        }

        /// <summary>
        /// Contract configurator API call
        /// </summary>
        /// <param name="siteName"></param>
        /// <returns></returns>
        public static bool getIsSiteLocked(string siteName)
        {
            return false;
        }

        /// <summary>
        /// Contract configurator API call
        /// </summary>
        /// <param name="siteName"></param>
        /// <returns></returns>
        public static bool getIsSiteOpen(string siteName)
        {
            if (checkLaunchSiteExists(siteName))
            {
                return GetLaunchSiteByName(siteName).isOpen;
            }
            else
            {
                return false;
            }
        }

        /// <summary>
        /// Contract configurator API call
        /// </summary>
        /// <param name="siteName"></param>
        /// <returns></returns>
        public static bool getIsSiteClosed(string siteName)
        {
            if (checkLaunchSiteExists(siteName))
            {
                return (!GetLaunchSiteByName(siteName).isOpen);

            }
            else
            {
                return false;
            }
        }


        /// <summary>
        /// Contract configurator API call
        /// </summary>
        /// <param name="siteName"></param>
        /// <returns></returns>
        public static bool checkLaunchSiteExists(string siteName)
        {
            return (launchSiteNames.Contains(siteName));
        }


        /// <summary>
        /// The name itself when no launch site has it yet, otherwise the name with the first free number added
        /// ("Pad (Base)", "Pad (Base) 2", ...). A launch site's name is its key in KSP's facility list, the career
        /// state, the destructibles and in the landedAt of vessels, so it has to be unique across all bodies.
        /// </summary>
        public static string GetUniqueLaunchSiteName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                name = "Launch Site";
            }
            if (!checkLaunchSiteExists(name))
            {
                return name;
            }
            int number = 2;
            while (checkLaunchSiteExists(name + " " + number))
            {
                number++;
            }
            return name + " " + number;
        }


        #region adding, copying, renaming and removing launch sites on statics
        // Shared by the API (src/ExternalAPI/LaunchSiteAPI.cs), the launch site editor and CopyGroup.
        // Saving is left to the caller: statics from config files with StaticInstance.SaveConfig,
        // save-game statics with the game.

        /// <summary>
        /// Sets up the LaunchSite node of a copied launch site: a unique name, visible, open, free to open and worth
        /// nothing when closed, whatever the original is (a template may be hidden; the mod that copies handles any
        /// cost). Used by CopyGroup and API.CopyLaunchSite.
        /// </summary>
        internal static void PrepareCopiedSite(ConfigNode siteNode, string name)
        {
            siteNode.SetValue("LaunchSiteName", GetUniqueLaunchSiteName(name), true);
            siteNode.SetValue("LaunchSiteIsHidden", "False", true);
            siteNode.SetValue("OpenCloseState", "Open", true);
            siteNode.SetValue("OpenCost", "0", true);
            siteNode.SetValue("CloseValue", "0", true);
        }


        /// <summary>
        /// Adds a launch site to a static and registers it. Returns the new site, or null.
        /// name: a number is added when it's taken. settings: optional values of a LaunchSite node; what it leaves out
        /// comes from the model (DefaultLaunchPadTransform, DefaultLaunchSiteLength, ...) or KK's defaults.
        /// Unless the settings say otherwise, the site is visible, open, free to open and worth nothing when closed.
        /// Undone (null) when the site can't be registered, e.g. when the launch pad transform isn't in the model.
        /// </summary>
        internal static KKLaunchSite AddLaunchSiteToStatic(StaticInstance instance, string name, ConfigNode settings = null)
        {
            if (instance.hasLauchSites && instance.launchSite != null)
            {
                Log.UserWarning("The static " + instance.UUID + " already has the launch site " + instance.launchSite.LaunchSiteName);
                return null;
            }

            ConfigNode node = (settings != null) ? settings.CreateCopy() : new ConfigNode("LaunchSite");
            StaticModel model = instance.model;

            SetIfMissing(node, "LaunchPadTransform", model.DefaultLaunchPadTransform);
            SetIfMissing(node, "LaunchSiteLength", model.DefaultLaunchSiteLength.ToString());
            SetIfMissing(node, "LaunchSiteWidth", model.DefaultLaunchSiteWidth.ToString());
            SetIfMissing(node, "LaunchSiteHeight", model.DefaultLaunchSiteHeight.ToString());
            SetIfMissing(node, "MaxCraftMass", model.DefaultLaunchSiteMaxMass.ToString());
            SetIfMissing(node, "MaxCraftParts", model.DefaultLaunchSiteMaxParts.ToString());
            SetIfMissing(node, "LaunchSiteIsHidden", "False");
            SetIfMissing(node, "OpenCloseState", "Open");
            SetIfMissing(node, "OpenCost", "0");
            SetIfMissing(node, "CloseValue", "0");

            if (string.IsNullOrEmpty(node.GetValue("LaunchPadTransform")))
            {
                Log.UserError("No launch pad transform for " + model.name + ": set LaunchPadTransform in the settings or DefaultLaunchPadTransform in the model");
                return null;
            }

            string siteName = GetUniqueLaunchSiteName(string.IsNullOrEmpty(name) ? model.title : name.Trim());
            node.SetValue("LaunchSiteName", siteName, true);

            CreateLaunchSite(instance, node);

            // RegisterLaunchSite refuses a site whose transform is missing in the model: undo then
            if (!checkLaunchSiteExists(siteName))
            {
                Log.UserError("The launch site " + siteName + " could not be registered (is the launch pad transform \"" + node.GetValue("LaunchPadTransform") + "\" in the model?)");
                DetachLaunchSite(instance);
                return null;
            }

            KKLaunchSite site = instance.launchSite;
            if (site.ILSIsActive && ILSConfig.DetectNavUtils())
            {
                ILSConfig.GenerateFullILSConfig(instance);
            }

            API.OnLaunchSiteAdded.Invoke(site);
            return site;
        }


        /// <summary>
        /// Renames a registered launch site. Returns false when the new name is empty or taken (no number is added).
        /// Re-registers the site under the new name and keeps its open state, and carries over what is keyed by the
        /// name: NavUtils' ILS entry, the default and last used launch sites and the landedAt of vessels on the site.
        /// Set the site's other settings before calling this: registering reads them (e.g. the site type).
        /// </summary>
        internal static bool RenameLaunchSite(KKLaunchSite site, string newName)
        {
            newName = newName?.Trim();
            string oldName = site.LaunchSiteName;
            if (string.IsNullOrEmpty(newName))
            {
                return false;
            }
            if (newName == oldName)
            {
                return true;
            }
            if (checkLaunchSiteExists(newName))
            {
                Log.UserWarning("A launch site named " + newName + " already exists");
                return false;
            }

            ReRegisterLaunchSite(site, newName);

            if (ILSConfig.DetectNavUtils())
            {
                ILSConfig.RenameSite(oldName, newName);
            }

            UpdateSiteNameReferences(oldName, newName);
            return true;
        }


        /// <summary>
        /// Sets the limits of vessels launched from a site; null leaves a limit as it is, 0 means no limit.
        /// The pre-launch checks read them at every launch, so nothing has to be registered again.
        /// </summary>
        internal static void SetLaunchSiteLimits(KKLaunchSite site, float? maxMass, int? maxParts, float? maxLength, float? maxWidth, float? maxHeight)
        {
            if (maxMass.HasValue) site.MaxCraftMass = Mathf.Max(0f, maxMass.Value);
            if (maxParts.HasValue) site.MaxCraftParts = Mathf.Max(0, maxParts.Value);
            if (maxLength.HasValue) site.LaunchSiteLength = Mathf.Max(0f, maxLength.Value);
            if (maxWidth.HasValue) site.LaunchSiteWidth = Mathf.Max(0f, maxWidth.Value);
            if (maxHeight.HasValue) site.LaunchSiteHeight = Mathf.Max(0f, maxHeight.Value);
        }


        /// <summary>
        /// Registers a launch site again, e.g. after its type changed (KSP's facility list keeps the VAB or SPH it was
        /// registered with), optionally under a new name; keeps its open state (unregistering closes the site).
        /// Renaming: use RenameLaunchSite, which also carries over what refers to the old name.
        /// </summary>
        internal static void ReRegisterLaunchSite(KKLaunchSite site, string newName = null)
        {
            bool wasOpen = site.isOpen;
            DeleteLaunchSite(site);
            if (!string.IsNullOrEmpty(newName))
            {
                site.LaunchSiteName = newName;
            }
            RegisterLaunchSite(site);
            if (wasOpen)
            {
                OpenLaunchSite(site);
            }
        }


        /// <summary>
        /// Removes the launch site of a static; the static stays. Drops its ILS entry; default and last used launch
        /// sites that pointed to it fall back to the KSC's launch pad or runway.
        /// </summary>
        internal static void RemoveLaunchSiteFromStatic(KKLaunchSite site)
        {
            string name = site.LaunchSiteName;
            if (site.ILSIsActive && ILSConfig.DetectNavUtils())
            {
                ILSConfig.DropILSConfig(name, true);
            }

            DeleteLaunchSite(site);
            DetachLaunchSite(site.staticInstance);

            UpdateSiteNameReferences(name, (site.LaunchSiteType == SiteType.SPH) ? "Runway" : "LaunchPad", true);

            API.OnLaunchSiteRemoved.Invoke(site);
        }


        /// <summary>
        /// Takes the launch site off its static and the static's group (after DeleteLaunchSite, or when it was never
        /// registered).
        /// </summary>
        internal static void DetachLaunchSite(StaticInstance instance)
        {
            if (instance == null)
            {
                return;
            }
            if (instance.groupCenter != null && instance.launchSite != null)
            {
                instance.groupCenter.launchsites.Remove(instance.launchSite);
            }
            instance.launchSite = null;
            instance.hasLauchSites = false;
        }


        /// <summary>
        /// Points what refers to a launch site by its name to another name: the default launch sites of KK and of the
        /// game, the last used one, and, when the site was renamed (not removed), the landedAt of vessels on it.
        /// </summary>
        /// <summary>
        /// KK's current launch site changed (setLaunchSite, a rename of it): its name
        /// </summary>
        internal static event System.Action<string> OnLaunchSiteChanged;

        /// <summary>
        /// What the launch site lists show changed: a site was added, removed, renamed, opened or closed, KK's launch
        /// site or a default launch site of the editors changed. The handlers should only take note (it is fired many times while the
        /// sites load) and update once later.
        /// </summary>
        internal static event System.Action OnLaunchSitesChanged;

        internal static void LaunchSitesChanged()
        {
            try
            {
                OnLaunchSitesChanged?.Invoke();
            }
            catch (System.Exception e)
            {
                Log.UserWarning("Launch sites changed handler failed: " + e);
            }
        }


        private static void FireLaunchSiteChanged()
        {
            try
            {
                OnLaunchSiteChanged?.Invoke(currentLaunchSite);
            }
            catch (System.Exception e)
            {
                Log.UserWarning("Launch site changed handler failed: " + e);
            }
            LaunchSitesChanged();
        }


        internal static void UpdateSiteNameReferences(string oldName, string newName, bool siteRemoved = false)
        {
            KerbalKonstructs kk = KerbalKonstructs.instance;
            if (kk.defaultVABlaunchsite == oldName) kk.defaultVABlaunchsite = siteRemoved ? "LaunchPad" : newName;
            if (kk.defaultSPHlaunchsite == oldName) kk.defaultSPHlaunchsite = siteRemoved ? "Runway" : newName;
            if (currentLaunchSite == oldName)
            {
                currentLaunchSite = newName;
                FireLaunchSiteChanged();
            }
            LaunchSitesChanged();

            Game game = HighLogic.CurrentGame;
            if (game == null)
            {
                return;
            }
            if (game.defaultVABLaunchSite == oldName) game.defaultVABLaunchSite = siteRemoved ? "LaunchPad" : newName;
            if (game.defaultSPHLaunchSite == oldName) game.defaultSPHLaunchSite = siteRemoved ? "Runway" : newName;

            if (siteRemoved)
            {
                return;
            }
            if (game.flightState != null)
            {
                foreach (ProtoVessel protoVessel in game.flightState.protoVessels)
                {
                    if (protoVessel != null && protoVessel.landedAt == oldName)
                    {
                        protoVessel.landedAt = newName;
                    }
                }
            }
            if (FlightGlobals.fetch != null)
            {
                foreach (Vessel vessel in FlightGlobals.Vessels)
                {
                    if (vessel != null && vessel.landedAt == oldName)
                    {
                        vessel.landedAt = newName;
                    }
                }
            }
        }


        private static void SetIfMissing(ConfigNode node, string key, string value)
        {
            if (!node.HasValue(key) && value != null)
            {
                node.AddValue(key, value);
            }
        }

        #endregion


        // Returns a specific Launchsite, keyed by site.name
        public static KKLaunchSite GetLaunchSiteByName(string siteName)
        {
            KKLaunchSite mySite = null;
            if (checkLaunchSiteExists(siteName))
            {

                foreach (KKLaunchSite site in allLaunchSites)
                {
                    if (site.LaunchSiteName.Equals(siteName))
                    {
                        mySite = site;
                        Log.Normal("found LS: " + mySite.LaunchSiteName);
                    }
                }
                return mySite;
            }
            else
            {
                Log.UserError("Could not find Launchsite in list: " + siteName);
                return null;
            }
        }


        // Returns the distance in m from a position to a specified Launchsite
        public static float getDistanceToBase(Vector3 position, KKLaunchSite site)
        {
            return Vector3.Distance(position, site.staticInstance.transform.position);
        }

        // Returns the nearest open Launchsite to a position and range to the Launchsite in m
        // The basic ATC feature is in here for now
        public static void GetNearestOpenBase(Vector3 position, out string sBase, out float flRange, out KKLaunchSite lNearest)
        {
            SpaceCenter KSC = SpaceCenter.Instance;
            var smallestDist = Vector3.Distance(KSC.gameObject.transform.position, position);
            string sNearestBase = "";
            KKLaunchSite lNearestBase = null;
            KKLaunchSite lKSC = null;

            foreach (KKLaunchSite site in allLaunchSites)
            {

                if (site.isOpen)
                {
                    var radialposition = site.staticInstance.transform.position;
                    var dist = Vector3.Distance(position, radialposition);

                    if (site.LaunchSiteName == "Runway")
                    {
                        if (lNearestBase == null)
                        {
                            lNearestBase = site;
                        }

                        lKSC = site;
                    }
                    else
                        if (site.LaunchSiteName != "LaunchPad")
                    {
                        if ((float)dist < (float)smallestDist)
                        {
                            {
                                sNearestBase = site.LaunchSiteName;
                                lNearestBase = site;
                                smallestDist = dist;
                            }
                        }
                    }
                    else
                    {
                        lKSC = site;
                    }
                }
            }

            if (sNearestBase.Length == 0)
            {
                sNearestBase = "KSC";
                lNearestBase = lKSC;
            }

            rangeNearestOpenBase = (float)smallestDist;

            // Air traffic control messaging
            if (LandingGuideUI.instance.IsOpen())
            {
                if (sNearestBase != nearestOpenBase)
                {
                    if (rangeNearestOpenBase < 25000)
                    {
                        nearestOpenBase = sNearestBase;
                        MessageSystemButton.MessageButtonColor color = MessageSystemButton.MessageButtonColor.BLUE;
                        MessageSystem.Message m = new MessageSystem.Message("KK ATC", "You have entered the airspace of " + sNearestBase + " ATC. Please keep this channel open and obey all signal lights. Thank you. " + sNearestBase + " Air Traffic Control out.", color, MessageSystemButton.ButtonIcons.MESSAGE);
                        MessageSystem.Instance.AddMessage(m);
                    }
                    else
                        if (nearestOpenBase.Length != 0)
                    {
                        // you have left ...
                        MessageSystemButton.MessageButtonColor color = MessageSystemButton.MessageButtonColor.GREEN;
                        MessageSystem.Message m = new MessageSystem.Message("KK ATC", "You are now leaving the airspace of " + sNearestBase + ". Safe journey. " + sNearestBase + " Air Traffic Control out.", color, MessageSystemButton.ButtonIcons.MESSAGE);
                        MessageSystem.Instance.AddMessage(m);
                        nearestOpenBase = "";
                    }
                }
            }

            sBase = sNearestBase;
            flRange = rangeNearestOpenBase;
            lNearest = lNearestBase;
        }

        // Returns the nearest Launchsite to a position and range in m to the Launchsite, regardless of whether it is open or closed
        public static void getNearestBase(Vector3 position, out string sBase, out string sBase2, out float flRange, out KKLaunchSite lSite, out KKLaunchSite lSite2)
        {
            SpaceCenter KSC = SpaceCenter.Instance;
            var smallestDist = Vector3.Distance(KSC.gameObject.transform.position, position);
            var lastSmallestDist = Vector3.Distance(KSC.gameObject.transform.position, position);
            string sNearestBase = "";
            KKLaunchSite lTargetSite = null;
            KKLaunchSite lLastSite = null;
            KKLaunchSite lKSC = null;
            string sLastNearest = "";


            foreach (KKLaunchSite site in allLaunchSites)
            {
                if (site.staticInstance.gameObject == null)
                {
                    continue;
                }

                var radialposition = site.staticInstance.gameObject.transform.position;
                var dist = Vector3.Distance(position, radialposition);

                if (radialposition == position)
                {
                    continue;
                }

                if (site.LaunchSiteName == "Runway" || site.LaunchSiteName == "LaunchPad")
                {
                    lKSC = site;
                }
                else
                {
                    if ((float)dist < (float)smallestDist)
                    {
                        sLastNearest = sNearestBase;
                        lLastSite = lTargetSite;
                        lastSmallestDist = smallestDist;
                        sNearestBase = site.LaunchSiteName;
                        smallestDist = dist;
                        lTargetSite = site;
                    }
                    else if (dist < lastSmallestDist)
                    {
                        sLastNearest = site.LaunchSiteName;
                        lastSmallestDist = dist;
                        lLastSite = site;
                    }
                }
            }

            if (sNearestBase.Length == 0)
            {
                sNearestBase = "KSC";
                lTargetSite = lKSC;
            }
            if (sLastNearest.Length == 0)
            {
                sLastNearest = "KSC";
                lLastSite = lKSC;
            }

            rangeNearestBase = (float)smallestDist;

            sBase = sNearestBase;
            sBase2 = sLastNearest;
            flRange = rangeNearestBase;
            lSite = lTargetSite;
            lSite2 = lLastSite;
        }


        public static void ResetLaunchSiteFacilityName()
        {
            string site = getCurrentLaunchSite();
            if (site == "Runway" || site == "LaunchPad" || site == "KSC" || string.IsNullOrEmpty(site))
            {
                return;
            }
            // reset the name to the site, so it can be fetched again
            KKLaunchSite lastSite = LaunchSiteManager.GetCurrentLaunchSite();
            if (lastSite != null && lastSite.spaceCenterFacility != null)
            {
                lastSite.spaceCenterFacility.name = lastSite.LaunchSiteName;
            }
            else
            {
                // do nothing
            }
        }


        // Pokes KSP to change the launchsite to use. There's near hackery here again that may get broken by Squad
        // This only works because they use multiple variables to store the same value, basically its black magic
        // Original author: medsouz
        public static void setLaunchSite(KKLaunchSite site)
        {
            setLaunchSite(site, false);
        }

        /// <param name="overrideStaticSpaceCenterTarget">
        /// Set true only when this launch-site selection should replace a stored static Space Center target regardless of game settings.
        /// </param>
        public static void setLaunchSite(KKLaunchSite site, bool overrideStaticSpaceCenterTarget)
        {

            ResetLaunchSiteFacilityName();

            ////Log.Normal("EditorDriver thinks this is: " + EditorDriver.SelectedLaunchSiteName);
            //// without detouring some internal functions we have to fake the facility name... which is pretty bad
            //if (site.spaceCenterFacility != null)
            //{
            //    if (EditorDriver.editorFacility == EditorFacility.SPH)
            //    {
            //        site.spaceCenterFacility.name = "Runway";
            //    }
            //    else
            //    {
            //        site.spaceCenterFacility.name = "LaunchPad";
            //    }

            //    //var field = typeof(EditorDriver).GetField("selectedlaunchSiteName", BindingFlags.Static | BindingFlags.NonPublic);
            //    //field.SetValue(null, site.LaunchSiteName);
            //}

            Log.Normal("Setting LaunchSite to " + site.LaunchSiteName);
            if (overrideStaticSpaceCenterTarget || !OffworldSpaceCenter.IsStaticTarget(currentLaunchSite))
            {
                currentLaunchSite = site.LaunchSiteName;
                FireLaunchSiteChanged();
            }

            // KSP's own last launch site of the editors: they start with it (EditorDriver.Start), also when the site was
            // chosen outside them (map, tracking station)
            Game game = HighLogic.CurrentGame;
            if (game != null)
            {
                if (site.LaunchSiteType != SiteType.SPH)
                {
                    game.defaultVABLaunchSite = site.LaunchSiteName;
                }
                if (site.LaunchSiteType != SiteType.VAB)
                {
                    game.defaultSPHLaunchSite = site.LaunchSiteName;
                }
            }
            SelectInEditor(site.LaunchSiteName);
        }


        private static readonly MethodInfo editorDriverSetLaunchSite = typeof(EditorDriver).GetMethod("setLaunchSite", BindingFlags.NonPublic | BindingFlags.Static);

        /// <summary>
        /// In an editor: the launch site of EditorLogic and KSP's selected one (EditorDriver), which Making History's
        /// launch site list shows and launches from. KSP only takes a site that is valid in this editor.
        /// </summary>
        private static void SelectInEditor(string siteName)
        {
            if (OffworldSpaceCenter.IsStaticTarget(siteName))
            {
                siteName = "LaunchPad";
            }
            if (EditorLogic.fetch == null)
            {
                return;
            }
            EditorLogic.fetch.launchSiteName = siteName;
            bool wasValid = EditorDriver.ValidLaunchSite(siteName);
            if (editorDriverSetLaunchSite != null && MakeValidInEditor(siteName))
            {
                editorDriverSetLaunchSite.Invoke(null, new object[] { siteName });
                if (!wasValid)
                {
                    // the picker was built without the site: rebuilt with it, marked as selected
                    ResetStockPicker();
                }
            }
        }



        // Returns the internal launchSite that KSP has been told is the launchsite
        public static string getCurrentLaunchSite()
        {
            return OffworldSpaceCenter.IsStaticTarget(currentLaunchSite) ? "LaunchPad" : currentLaunchSite;

        }

        internal static bool CheckLaunchSiteIsValid(KKLaunchSite site)
        {
            // check for deleted launchsites
            if (site == null)
            {
                return false;
            }

            if (!KerbalKonstructs.instance.launchFromAnySite && (EditorDriver.editorFacility == EditorFacility.VAB) && (site.LaunchSiteType == SiteType.SPH))
            {
                return false;
            }
            if (!KerbalKonstructs.instance.launchFromAnySite && (EditorDriver.editorFacility == EditorFacility.SPH) && (site.LaunchSiteType == SiteType.VAB))
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Returns the currently available default LaunchSite in a editor
        /// </summary>
        /// <returns></returns>
        internal static KKLaunchSite GetDefaultSite()
        {
            KKLaunchSite defaultSite ;
            if (EditorDriver.editorFacility == EditorFacility.VAB)
            {
                try
                {

                    defaultSite = GetLaunchSiteByName(KerbalKonstructs.instance.defaultVABlaunchsite);
                    if (defaultSite != null && defaultSite.isOpen)
                    {
                        return defaultSite;
                    }
                    else
                    {
                        Log.UserError("DefaultSite is null");
                        defaultSite = GetLaunchSiteByName("LaunchPad");
                        KerbalKonstructs.instance.defaultVABlaunchsite = "LaunchPad";
                        LaunchSitesChanged();
                        return defaultSite;
                    }

                }
                catch
                {

                    Log.Error("LaunchSite is broken");
                    defaultSite = GetLaunchSiteByName("LaunchPad");
                    KerbalKonstructs.instance.defaultVABlaunchsite = "LaunchPad";
                    LaunchSitesChanged();
                    return defaultSite;
                }
            }

            else
            {
                try
                {
                    defaultSite = GetLaunchSiteByName(KerbalKonstructs.instance.defaultSPHlaunchsite);
                    if (defaultSite != null && defaultSite.isOpen)
                    {
                        Log.Normal("defaultSite retuned: " + defaultSite.LaunchSiteName);
                        return defaultSite;
                    }
                    else
                    {
                        Log.Error("LaunchSite is invalid");
                        defaultSite = GetLaunchSiteByName("Runway");
                        KerbalKonstructs.instance.defaultSPHlaunchsite = "Runway";
                        LaunchSitesChanged();
                        return defaultSite;
                    }
                }
                catch
                {
                    Log.Error("LaunchSite is broken");
                    defaultSite = GetLaunchSiteByName("Runway");
                    KerbalKonstructs.instance.defaultSPHlaunchsite = "Runway";
                    LaunchSitesChanged();
                    return defaultSite;
                }

            }
        }

    }
}