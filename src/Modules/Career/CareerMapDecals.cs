using KerbalKonstructs.Core;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.Modules.Career
{
    public class CareerMapDecals
    {
        internal const string decalCFGNodeName = "KKMapDecals";

        // decals of the save game on a body that isn't installed: they stay in the save
        private static readonly List<ConfigNode> unloadable = new List<ConfigNode>();

        /// <summary>What was kept, for BrokenSaveEntries: the name of each decal</summary>
        internal static IEnumerable<string> UnloadableNames => unloadable.Select(node => node.GetValue("Name") ?? "?");

        internal static void DeleteUnloadable()
        {
            unloadable.Clear();
        }


        public static void SaveDecals(ConfigNode cfgNode)
        {
            // See ConfigParser.SaveMapDecalInstance
            WriteDecals(cfgNode);
        }

        internal static void WriteDecals(ConfigNode cfgNode)
        {
            if (cfgNode.HasNode(decalCFGNodeName)) cfgNode.RemoveNode(decalCFGNodeName);

            ConfigNode decalNode = cfgNode.AddNode(decalCFGNodeName);

            DecalsDatabase.allMapDecalInstances.Where(d => d.isInSavegame).ToList().ForEach(decal =>
            {
                ConfigNode instanceNode = decalNode.AddNode("MapDecalInstance");
                ConfigParser.WriteMapDecalConfig(decal, instanceNode);
            });
            foreach (ConfigNode node in unloadable)
            {
                decalNode.AddNode(node.CreateCopy());
            }
        }

        // the save game's decals were placed before its first scene loaded (PreloadDecals): its OnLoad skips them
        private static bool preloaded = false;

        /// <summary>
        /// Places the decals of a save game that is being loaded, before its first scene starts the terrain
        /// (onGameSceneLoadRequested): KSP's start of the sphere collects them (PSystemSetup.SetPQSActive), no rebuild
        /// is needed. KKScenario's OnLoad comes only after that start.
        /// </summary>
        internal static void PreloadDecals(Game game)
        {
            preloaded = false;
            if (game == null || game.scenarios == null)
            {
                return;
            }
            foreach (ProtoScenarioModule scenario in game.scenarios)
            {
                if (scenario != null && scenario.moduleName == "KerbalKonstructsSettings")
                {
                    ConfigNode node = scenario.GetData();
                    if (node != null)
                    {
                        LoadDecals(node);
                        preloaded = true;
                    }
                    return;
                }
            }
        }


        /// <summary>
        /// Loads the save game's decals in OnLoad, unless they were placed before the scene loaded (PreloadDecals)
        /// </summary>
        public static void LoadDecalsOnce(ConfigNode cfgNode)
        {
            if (preloaded)
            {
                preloaded = false;
                return;
            }
            LoadDecals(cfgNode);
        }


        public static void LoadDecals(ConfigNode cfgNode)
        {
            HashSet<CelestialBody> changedBodies = RemoveDecals();
            unloadable.Clear();

            if (cfgNode.HasNode(decalCFGNodeName))
            {
                ConfigNode decalNode = cfgNode.GetNode(decalCFGNodeName);
                foreach (ConfigNode instanceNode in decalNode.GetNodes())
                {
                    ConfigUtil.LoadGuarded("Map decal " + instanceNode.GetValue("Name"), "the save game", delegate
                    {
                        MapDecalInstance decal = LoadDecal(instanceNode);
                        if (decal != null)
                        {
                            changedBodies.Add(decal.CelestialBody);
                        }
                        else
                        {
                            unloadable.Add(instanceNode.CreateCopy());
                        }
                    });
                }
            }

            // once per body: rebuilds only a running sphere in the flight or Space Center scene (see MapDecalUtils.RebuildSphere)
            foreach (CelestialBody body in changedBodies)
            {
                MapDecalUtils.RebuildSphere(body);
            }
        }


        public static void RemoveAllDecals()
        {
            foreach (CelestialBody body in RemoveDecals())
            {
                MapDecalUtils.RebuildSphere(body);
            }
        }


        /// <summary>
        /// Removes the save game's decals; returns the bodies they were on
        /// </summary>
        private static HashSet<CelestialBody> RemoveDecals()
        {
            HashSet<CelestialBody> changedBodies = new HashSet<CelestialBody>();
            foreach (MapDecalInstance decal in DecalsDatabase.allMapDecalInstances.Where(d => d.isInSavegame).ToList())
            {
                if (decal.CelestialBody != null)
                {
                    changedBodies.Add(decal.CelestialBody);
                }
                MapDecalUtils.DeleteDecal(decal, false);
            }
            return changedBodies;
        }


        /// <summary>
        /// Creates and places one decal of the save game (without rebuilding the terrain); null if its body is unknown
        /// </summary>
        public static MapDecalInstance LoadDecal(ConfigNode cfgNode)
        {
            MapDecalInstance newMapDecalInstance = new MapDecalInstance();
            newMapDecalInstance.isInSavegame = true;

            ConfigParser.ParseMapDecalConfig(newMapDecalInstance, cfgNode);

            if (newMapDecalInstance.CelestialBody == null)
            {
                Log.UserWarning("LoadFromSave: no body " + cfgNode.GetValue("CelestialBody") + " for map decal " + newMapDecalInstance.Name + ", keeping it in the savegame");
                MapDecalUtils.DeleteDecal(newMapDecalInstance, false);
                return null;
            }
            MapDecalUtils.PlaceDecal(newMapDecalInstance, false);
            // its group may be one of the save game, which are loaded after the decals: checked then (SetMissingGroups)
            return newMapDecalInstance;
        }


        /// <summary>
        /// After the save game's groups were loaded: its decals whose group doesn't exist, or isn't one of the save game,
        /// get the closest one of the save game
        /// </summary>
        internal static void SetMissingGroups()
        {
            foreach (MapDecalInstance decal in DecalsDatabase.allMapDecalInstances.Where(d => d.isInSavegame))
            {
                decal.Group = CareerGroups.CurrentName(decal.CelestialBody, decal.Group);
                MapDecalUtils.SetGroupIfMissing(decal);
            }
        }
    }
}
