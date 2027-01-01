using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace KerbalKonstructs.Modules.Career
{
    public class CareerGroups
    {
        internal const string groupCFGNodeName = "KKGroups";

        /// <summary>
        /// Saved groups whose body is missing (e.g. a planet pack is uninstalled): written back unchanged, like the
        /// statics that can't be loaded (CareerObjects)
        /// </summary>
        private static readonly List<ConfigNode> unloadable = new List<ConfigNode>();

        public static void SaveGroups(ConfigNode cfgNode)
        {
            WriteGroups(cfgNode);
        }

        internal static void WriteGroups(ConfigNode cfgNode)
        {
            if (cfgNode.HasNode(groupCFGNodeName)) cfgNode.RemoveNode(groupCFGNodeName);

            ConfigNode buildingNode = cfgNode.AddNode(groupCFGNodeName);

            StaticDatabase.allGroupCenters.Where(g => g.isInSavegame).ToList().ForEach(center =>
            {
                ConfigNode instanceNode = buildingNode.AddNode("Group");

                center.WriteConfig(instanceNode);
            });

            foreach (ConfigNode node in unloadable)
            {
                buildingNode.AddNode(node.CreateCopy());
            }
        }

        /// <summary>What was kept, for BrokenSaveEntries: the name of each group</summary>
        internal static IEnumerable<string> UnloadableNames => unloadable.Select(node => node.GetValue("Group") ?? "?");

        internal static void DeleteUnloadable()
        {
            unloadable.Clear();
        }

        public static void LoadGroups(ConfigNode cfgNode)
        {
            newNames.Clear();
            RemoveAllGroups();
            unloadable.Clear();

            if (cfgNode.HasNode(groupCFGNodeName))
            {
                ConfigNode groupNode = cfgNode.GetNode(groupCFGNodeName);

                foreach (ConfigNode instanceNode in groupNode.GetNodes())
                {
                    if (!ConfigUtil.LoadGuarded("Group " + instanceNode.GetValue("Group"), "the save game", delegate { LoadGroup(instanceNode); }))
                    {
                        unloadable.Add(instanceNode.CreateCopy());
                    }
                }
            }

            CareerMapDecals.SetMissingGroups();
        }

        public static void RemoveAllGroups() => StaticDatabase.allGroupCenters.Where(g => g.isInSavegame).ToList().ForEach(g => g.DeleteGroupCenter());

        public static void LoadGroup(ConfigNode cfgNode)
        {
            GroupCenter center = new GroupCenter();

            center.isInSavegame = true;

            center.ParseCFGNode(cfgNode);
            if (center.CelestialBody == null)
            {
                Log.UserError("LoadFromSave: no body for group " + center.Group + ", keeping it in the savegame");
                unloadable.Add(cfgNode.CreateCopy());
                return;
            }

            center.Spawn();
            // Spawn adds a number to a name that is taken
            string savedName = cfgNode.GetValue("Group");
            if (center.Group != savedName)
            {
                Log.UserWarning("LoadFromSave: a group from config files has the name " + savedName + ", the save game's is now " + center.Group);
                newNames[center.CelestialBody.name + "_" + savedName] = center.Group;
            }
        }


        /// <summary>
        /// Groups of the save game that got a number while loading, because a mod that was added since has a group with the
        /// same name: body and name in the save, and the new name
        /// </summary>
        private static readonly Dictionary<string, string> newNames = new Dictionary<string, string>();

        /// <summary>
        /// The name a group of the save game has now: its statics and map decals belong to it, and not to the mod's group
        /// </summary>
        internal static string CurrentName(CelestialBody body, string savedName)
        {
            return newNames.TryGetValue(body.name + "_" + savedName, out string newName) ? newName : savedName;
        }
    }
}
