using KerbalKonstructs.Core;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Upgradeables;

namespace KerbalKonstructs.Modules
{
    internal static class CareerState
    {
        /// <summary>
        /// Saved states that match nothing at the moment (a mod is uninstalled, or its update removed a facility):
        /// written back unchanged when the game is saved, so they are there when it comes back. Facility states by the
        /// UUID of their static, launch site states by their node name.
        /// </summary>
        private static readonly Dictionary<string, List<ConfigNode>> unmatchedFacilities = new Dictionary<string, List<ConfigNode>>();
        private static readonly Dictionary<string, ConfigNode> unmatchedLaunchSites = new Dictionary<string, ConfigNode>();

        private static void KeepUnmatched(string uuid, ConfigNode facNode)
        {
            if (!unmatchedFacilities.TryGetValue(uuid, out List<ConfigNode> nodes))
            {
                nodes = new List<ConfigNode>();
                unmatchedFacilities.Add(uuid, nodes);
            }
            nodes.Add(facNode.CreateCopy());
        }


        /// <summary>
        /// Gives the facilities of a static their saved states: by index, and when the static's facilities have changed
        /// since the save, by type. One that can't be loaded doesn't stop the others.
        /// </summary>
        private static void LoadFacilityStates(StaticInstance instance, ConfigNode instanceNode)
        {
            HashSet<KKFacility> loaded = new HashSet<KKFacility>();
            List<ConfigNode> moved = new List<ConfigNode>();

            foreach (ConfigNode facNode in instanceNode.GetNodes())
            {
                KKFacility facility = null;
                if (int.TryParse(facNode.GetValue("Index"), out int index) && index >= 0 && index < instance.myFacilities.Count)
                {
                    facility = instance.myFacilities[index];
                }
                if (facility == null || facility.FacilityType != facNode.name || loaded.Contains(facility))
                {
                    moved.Add(facNode);
                    continue;
                }
                loaded.Add(facility);
                LoadFacilityState(instance, facility, facNode);
            }

            foreach (ConfigNode facNode in moved)
            {
                KKFacility facility = instance.myFacilities.Find(f => f.FacilityType == facNode.name && !loaded.Contains(f));
                if (facility == null)
                {
                    Log.UserWarning("No " + facNode.name + " for its saved state on " + instance.gameObject.name + ", keeping it in the savegame");
                    KeepUnmatched(instance.UUID, facNode);
                    continue;
                }
                loaded.Add(facility);
                LoadFacilityState(instance, facility, facNode);
            }
        }


        private static void LoadFacilityState(StaticInstance instance, KKFacility facility, ConfigNode facNode)
        {
            try
            {
                facility.LoadCareerConfig(facNode);
            }
            catch (System.Exception e)
            {
                Log.UserError("Could not load the saved state of " + facNode.name + " on " + instance.gameObject.name + ", keeping it in the savegame: " + e);
                KeepUnmatched(instance.UUID, facNode);
            }
        }


        private static void LoadFacilitiesLegacy(ConfigNode facilityNodes)
        {

            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                if (!instance.hasFacilities)
                {
                    continue;
                }

                if (!facilityNodes.HasNode(CareerUtils.KeyFromString(instance.RadialPosition.ToString())))
                {
                    Log.UserWarning("No entry found in savegame: " + instance.gameObject.name);
                    continue;
                }

                ConfigNode instanceNode = facilityNodes.GetNode(CareerUtils.KeyFromString(instance.RadialPosition.ToString()));
                LoadFacilityStates(instance, instanceNode);
            }

        }


        private static void LoadFacilitiesUUID(ConfigNode facilityNodes)
        {

            foreach (ConfigNode instanceNode in facilityNodes.nodes)
            {
                if (!StaticDatabase.instancedByUUID.ContainsKey(instanceNode.name))
                {
                    Log.UserWarning("No entry found in database for UUID: " + instanceNode.name + ", keeping its facility states in the savegame");
                    foreach (ConfigNode facNode in instanceNode.GetNodes())
                    {
                        KeepUnmatched(instanceNode.name, facNode);
                    }
                    continue;
                }

                LoadFacilityStates(StaticDatabase.instancedByUUID[instanceNode.name], instanceNode);
            }

        }

        /// <summary>
        /// saves the facility settings to the cfg file
        /// </summary>
        internal static void SaveFacilities(ConfigNode facilityNodes)
        {

            foreach (StaticInstance instance in StaticDatabase.GetAllStatics())
            {
                if (!instance.hasFacilities)
                {
                    continue;
                }

                ConfigNode instanceNode = facilityNodes.AddNode(instance.UUID);
                instanceNode.SetValue("FacilityName", instance.gameObject.name, true);
                instanceNode.SetValue("FacilityType", instance.facilityType.ToString(), true);

                for (int i = 0; i < instance.myFacilities.Count; i++)
                {
                    ConfigNode facnode = instanceNode.AddNode(instance.myFacilities[i].FacilityType);
                    facnode.SetValue("Index", i, true);
                    instance.myFacilities[i].SaveCareerConfig(facnode);
                }
            }

            foreach (KeyValuePair<string, List<ConfigNode>> unmatched in unmatchedFacilities)
            {
                ConfigNode instanceNode = facilityNodes.GetNode(unmatched.Key) ?? facilityNodes.AddNode(unmatched.Key);
                foreach (ConfigNode facNode in unmatched.Value)
                {
                    instanceNode.AddNode(facNode.CreateCopy());
                }
            }
        }


        /// <summary>
        /// Loads the state of the LauchSites
        /// </summary>
        internal static void LoadLaunchSitesLegacy(ConfigNode launchSiteNodes)
        {
            HashSet<string> known = new HashSet<string>();
            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                string key = CareerUtils.LSKeyFromName(site.LaunchSiteName);
                known.Add(key);
                if (launchSiteNodes.HasNode(key))
                {
                    try
                    {
                        LaunchSiteParser.LoadCareerConfig(site, launchSiteNodes.GetNode(key));
                    }
                    catch (System.Exception e)
                    {
                        Log.UserError("Could not load the saved state of launch site " + site.LaunchSiteName + ": " + e);
                    }
                }
            }

            foreach (ConfigNode lsNode in launchSiteNodes.GetNodes())
            {
                if (!known.Contains(lsNode.name) && !unmatchedLaunchSites.ContainsKey(lsNode.name))
                {
                    Log.UserWarning("No launch site for the saved state " + lsNode.name + ", keeping it in the savegame");
                    unmatchedLaunchSites.Add(lsNode.name, lsNode.CreateCopy());
                }
            }
        }

        /// <summary>
        /// Loads the state of all facilities and LaunchSites
        /// </summary>
        internal static void Load(ConfigNode kkcfgNode)
        {
            ConfigNode facNode;
            ConfigNode lsNode;
            Log.PerfStart("Loading");
            unmatchedFacilities.Clear();
            unmatchedLaunchSites.Clear();

            bool useUUID = kkcfgNode.HasValue("useUUID");

            if (kkcfgNode.HasNode("Facilities"))
            {
                facNode = kkcfgNode.GetNode("Facilities");
                if (useUUID)
                {
                    LoadFacilitiesUUID(facNode);
                }
                else
                {
                    LoadFacilitiesLegacy(facNode);
                }
            }
            if (kkcfgNode.HasNode("LaunchSites"))
            {
                lsNode = kkcfgNode.GetNode("LaunchSites");
                LoadLaunchSitesLegacy(lsNode);
            }
            Log.PerfStop("Loading");

        }


        internal static void SaveLaunchsites(ConfigNode launchSiteNode)
        {
            string name = null;

            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                //Log.Normal("Saving LS: " + site.LaunchSiteName + " " + site.isOpen);
                name = CareerUtils.LSKeyFromName(site.LaunchSiteName);
                ConfigNode lsNode = launchSiteNode.AddNode(name);
                LaunchSiteParser.SaveCareerConfig(site, lsNode);
            }

            foreach (KeyValuePair<string, ConfigNode> unmatched in unmatchedLaunchSites)
            {
                if (!launchSiteNode.HasNode(unmatched.Key))
                {
                    launchSiteNode.AddNode(unmatched.Value.CreateCopy());
                }
            }
        }

        internal static void Save(ConfigNode kkcfgNode)
        {
            ConfigNode facNode;
            ConfigNode lsNode;

            kkcfgNode.SetValue("useUUID", true, true);

            if (kkcfgNode.HasNode("Facilities"))
            {
                facNode = kkcfgNode.GetNode("Facilities");
                facNode.ClearData();
            }
            else
            {
                facNode = kkcfgNode.AddNode("Facilities");
            }
            SaveFacilities(facNode);

            if (kkcfgNode.HasNode("LaunchSites"))
            {
                lsNode = kkcfgNode.GetNode("LaunchSites");
                lsNode.ClearData();
            }
            else
            {
                lsNode = kkcfgNode.AddNode("LaunchSites");
            }

            SaveLaunchsites(lsNode);




        }

        internal static void ResetFacilitiesOpenState()
        {
            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                if (instance.hasFacilities)
                {
                    foreach (KKFacility facility in instance.myFacilities)
                    {
                        facility.ResetToDefaultState();
                    }
                }
                if (instance.hasLauchSites)
                {
                    instance.launchSite.ResetToDefaultState();
                }
            }
        }


        internal static void FixKSCFacilities()
        {
            if ((HighLogic.LoadedScene == GameScenes.SPACECENTER) && (!KerbalKonstructs.InitialisedFacilities))
            {
                bool newGame = false;
                string saveConfigPath = string.Format("{0}saves/{1}/persistent.sfs", KSPUtil.ApplicationRootPath, HighLogic.SaveFolder);
                if (File.Exists(saveConfigPath))
                {
                    Log.Debug("Found persistent.sfs");
                    ConfigNode rootNode = ConfigNode.Load(saveConfigPath);
                    ConfigNode rootrootNode = rootNode.GetNode("GAME");

                    foreach (ConfigNode ins in rootrootNode.GetNodes("SCENARIO"))
                    {
                        // Debug.Log("KK: ConfigNode is " + ins);
                        if (ins.GetValue("name") == "ScenarioUpgradeableFacilities")
                        {
                            Log.Debug("Found ScenarioUpgradeableFacilities in persistent.sfs");

                            foreach (string kscBuilding in new List<string> {
                                    "SpaceCenter/LaunchPad",
                                    "SpaceCenter/Runway",
                                    "SpaceCenter/VehicleAssemblyBuilding",
                                    "SpaceCenter/SpaceplaneHangar",
                                    "SpaceCenter/TrackingStation",
                                    "SpaceCenter/AstronautComplex",
                                    "SpaceCenter/MissionControl",
                                    "SpaceCenter/ResearchAndDevelopment",
                                    "SpaceCenter/Administration",
                                    "SpaceCenter/FlagPole",
                                    "SpaceCenter/Observatory" })
                            {
                                if (!ins.HasNode(kscBuilding))
                                {
                                    Log.Normal("Could not find " + kscBuilding + " node. Creating node.");
                                    ConfigNode node = ins.AddNode(kscBuilding);
                                    node.AddValue("lvl", 0);
                                    rootNode.Save(saveConfigPath);
                                    newGame = true;
                                }
                            }
                            break;
                        }
                    }

                    if (newGame)
                    {
                        Log.Normal("Resetting Facilitiy Levels");
                        rootNode.Save(saveConfigPath);
                        foreach (UpgradeableFacility facility in GameObject.FindObjectsOfType<UpgradeableFacility>())
                        {
                            facility.SetLevel(0);
                        }
                    }


                    KerbalKonstructs.InitialisedFacilities = true;
                }
            }
        }

    }
}
