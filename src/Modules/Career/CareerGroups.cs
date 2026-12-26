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
        private static string groupCFGNodeName = "KKGroups";

        public static void SaveGroups(ConfigNode cfgNode)
        {
            if (cfgNode.HasNode(groupCFGNodeName)) cfgNode.RemoveNode(groupCFGNodeName);

            ConfigNode buildingNode = cfgNode.AddNode(groupCFGNodeName);

            StaticDatabase.allGroupCenters.Where(g => g.isInSavegame).ToList().ForEach(center =>
            {
                Debug.Log($"Saving group {center.Group} in savegame");
                ConfigNode instanceNode = buildingNode.AddNode("Group");

                center.WriteConfig(instanceNode);
            });
        }

        public static void LoadGroups(ConfigNode cfgNode)
        {
            newNames.Clear();
            RemoveAllGroups();

            if (cfgNode.HasNode(groupCFGNodeName))
            {
                ConfigNode groupNode = cfgNode.GetNode(groupCFGNodeName);

                foreach (ConfigNode instanceNode in groupNode.GetNodes()) LoadGroup(instanceNode);
            }

            CareerMapDecals.SetMissingGroups();
        }

        public static void RemoveAllGroups() => StaticDatabase.allGroupCenters.Where(g => g.isInSavegame).ToList().ForEach(g => g.DeleteGroupCenter());

        public static void LoadGroup(ConfigNode cfgNode)
        {
            GroupCenter center = new GroupCenter();

            center.isInSavegame = true;

            center.ParseCFGNode(cfgNode);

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
