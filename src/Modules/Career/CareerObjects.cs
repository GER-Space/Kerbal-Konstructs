using KerbalKonstructs.Core;
using System.Collections.Generic;
using System.Linq;

namespace KerbalKonstructs.Modules
{
    public class CareerObjects
    {

        internal const string buildingCFGNodeName = "KKBuildings";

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

        /// <summary>What was kept, for BrokenSaveEntries: the model of each static</summary>
        internal static IEnumerable<string> UnloadableNames => unloadable.Select(node => node.GetValue("ModelName") ?? "?");

        internal static void DeleteUnloadable()
        {
            unloadable.Clear();
        }

        public static void SaveBuildings(ConfigNode cfgNode)
        {
            WriteBuildings(cfgNode);
            if (unloadable.Count > 0)
            {
                Log.UserWarning("Kept " + unloadable.Count + " saved static(s) that couldn't be loaded in the savegame");
            }
        }

        internal static void WriteBuildings(ConfigNode cfgNode)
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
                    ConfigNode instanceNode = buildingNode.AddNode("Instance");
                    instanceNode.AddValue("ModelName", instance.model.name);

                    ConfigParser.WriteInstanceConfig(instance, instanceNode);
                }
            }
            foreach (ConfigNode node in unloadable)
            {
                buildingNode.AddNode(node.CreateCopy());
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
            try
            {
                LoadBuilding(instance, cfgNode);
            }
            catch (System.Exception e)
            {
                Log.UserError("LoadFromSave: static " + cfgNode.GetValue("UUID") + " (" + cfgNode.GetValue("ModelName") + "): " + e);
                // also when it is placed already: it would be saved without what is missing, e.g. its facilities
                try
                {
                    KeepUnloadable(instance, cfgNode);
                }
                catch (System.Exception removeError)
                {
                    Log.UserError("LoadFromSave: what was made of it could not be removed: " + removeError);
                }
            }
        }

        private static void KeepUnloadable(StaticInstance instance, ConfigNode cfgNode)
        {
            unloadable.Add(cfgNode.CreateCopy());
            instance.Destroy();
        }

        private static void LoadBuilding(StaticInstance instance, ConfigNode cfgNode)
        {
            instance.isInSavegame = true;

            instance.model = StaticDatabase.GetModelByName(cfgNode.GetValue("ModelName"));
            if (instance.model == null)
            {
                Log.UserError("LoadFromSave: Canot find model named: " + cfgNode.GetValue("ModelName") + ", keeping it in the savegame");
                KeepUnloadable(instance, cfgNode);
                return;
            }
            ConfigParser.ParseInstanceConfig(instance, cfgNode);
            if (instance.CelestialBody == null || instance.Group == null)
            {
                Log.UserError("LoadFromSave: no " + (instance.CelestialBody == null ? "body" : "group") + " for " + instance.model.name + " " + instance.UUID + ", keeping it in the savegame");
                KeepUnloadable(instance, cfgNode);
                return;
            }

            instance.Group = global::KerbalKonstructs.Modules.Career.CareerGroups.CurrentName(instance.CelestialBody, instance.Group);
            instance.Orientate();

            if (!StaticDatabase.HasInstance(instance))
            {
                Log.UserError("LoadFromSave: group " + instance.groupCenterName + " is missing for " + instance.model.name + " " + instance.UUID + ", keeping it in the savegame");
                KeepUnloadable(instance, cfgNode);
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
