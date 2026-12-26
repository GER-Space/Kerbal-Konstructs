using KerbalKonstructs.Core;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.Modules
{
    public class CareerObjects
    {

        private static string buildingCFGNodeName = "KKBuildings";

        /// <summary>
        /// Saved statics that couldn't be loaded (their model, body or group is missing, e.g. a mod is uninstalled or
        /// its model failed to load). They are written back unchanged when the game is saved, so they come back once
        /// the model loads again instead of being lost with the next save.
        /// </summary>
        private static readonly List<ConfigNode> unloadable = new List<ConfigNode>();

        /// <summary>Is a static with this UUID in the savegame, but couldn't be loaded?</summary>
        internal static bool IsUnloadable(string uuid)
        {
            return !string.IsNullOrEmpty(uuid) && unloadable.Any(node => node.GetValue("UUID") == uuid);
        }

        public static void SaveBuildings(ConfigNode cfgNode)
        {

            if (cfgNode.HasNode(buildingCFGNodeName))
            {
                cfgNode.RemoveNode(buildingCFGNodeName);
            }
            ConfigNode buildingNode = cfgNode.AddNode(buildingCFGNodeName);

            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                if (instance.isInSavegame)
                {
                    Debug.Log($"Saving instance {instance.UUID} ({instance.groupCenterName}) in savegame");
                    ConfigNode instanceNode = buildingNode.AddNode("Instance");
                    instanceNode.AddValue("ModelName", instance.model.name);

                    ConfigParser.WriteInstanceConfig(instance, instanceNode);
                }
            }
            foreach (ConfigNode node in unloadable)
            {
                buildingNode.AddNode(node.CreateCopy());
            }
            if (unloadable.Count > 0)
            {
                Log.UserWarning("Kept " + unloadable.Count + " saved static(s) that couldn't be loaded in the savegame");
            }
        }

        public static void LoadBuildings(ConfigNode cfgNode)
        {
            RemoveAllBuildings();
            unloadable.Clear();

            ConfigNode buildingNode;
            if (cfgNode.HasNode(buildingCFGNodeName))
            {
                buildingNode = cfgNode.GetNode(buildingCFGNodeName);
            }
            else
            {
                return;
            }


            foreach (ConfigNode instanceNode in buildingNode.GetNodes())
            {
                LoadBuilding(instanceNode);
            }
        }

        public static void RemoveAllBuildings()
        {
            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                if (instance.isInSavegame)
                {
                    instance.Destroy();
                }
            }
        }

        public static void RemoveBuilding(StaticInstance instance)
        {
            if (instance.isInSavegame)
            {
                instance.Destroy();
            }
        }

        public static void LoadBuilding(ConfigNode cfgNode)
        {
            StaticInstance instance = new StaticInstance();

            instance.isInSavegame = true;

            Debug.Log($"ModelName: {cfgNode.GetValue("ModelName")}");
            instance.model = StaticDatabase.GetModelByName(cfgNode.GetValue("ModelName"));
            if (instance.model == null)
            {
                Log.UserError("LoadFromSave: Canot find model named: " + cfgNode.GetValue("ModelName") + ", keeping it in the savegame");
                unloadable.Add(cfgNode.CreateCopy());
                return;
            }
            ConfigParser.ParseInstanceConfig(instance, cfgNode);
            if (instance.CelestialBody == null || instance.Group == null)
            {
                Log.UserError("LoadFromSave: no " + (instance.CelestialBody == null ? "body" : "group") + " for " + instance.model.name + " " + instance.UUID + ", keeping it in the savegame");
                unloadable.Add(cfgNode.CreateCopy());
                return;
            }

            instance.Group = global::KerbalKonstructs.Modules.Career.CareerGroups.CurrentName(instance.CelestialBody, instance.Group);
            instance.Orientate();

            if (!StaticDatabase.HasInstance(instance))
            {
                instance.Destroy();
                return;
            }

            // before the launch site: registering a launch site spawns the static (instance.mesh), and its grass
            // modules read their settings from grassColor2Configs when they start
            instance.grassColor2Configs = cfgNode.GetNodes("GrassColor2").ToList();

            LaunchSiteManager.AttachLaunchSite(instance, cfgNode);
            KerbalKonstructs.AttachFacilities(instance, cfgNode);




            // update the references
            foreach (var facility in instance.myFacilities)
            {
                facility.staticInstance = instance;
            }

            instance.Deactivate();
        }

    }
}
