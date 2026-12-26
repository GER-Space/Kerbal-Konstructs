using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;


namespace KerbalKonstructs.Core
{

    internal static class ConfigParser
    {

        internal static string exportTime;

        internal static void ParseModelConfig(StaticModel target, ConfigNode cfgNode)
        {
            if (!ConfigUtil.initialized)
            {
                ConfigUtil.InitTypes();
            }

            foreach (var field in ConfigUtil.modelFields.Values)
            {
                ConfigUtil.ReadCFGNode(target, field, cfgNode);
            }

            foreach (ConfigNode variNode in cfgNode.GetNodes("VARIANT"))
            {
                Log.Normal("found variant: " + variNode.GetValue("name"));
                ModelVariant variant = new ModelVariant(target, variNode);

                if (string.IsNullOrEmpty(variant.name))
                {
                    Log.UserError("model " + target.name + " has a variant without a name");
                    continue;
                }

                if (!target.variants.ContainsKey(variant.name))
                {
                    Log.Normal("added variant: " + variant.name);
                    target.variants.Add(variant.name, variant);
                }
                else
                {
                    Log.UserError("model " + target.name + " already has a vaiant with name: " + variant.name);
                }

            }

        }

        internal static void WriteModelConfig(StaticModel model, ConfigNode cfgNode)
        {
            // zero is left out only when it is the default: a missing value is read as the default
            StaticModel defaults = new StaticModel();

            foreach (var modelsetting in ConfigUtil.modelFields)
            {
                try
                {

                    if (modelsetting.Value.GetValue(model) == null)
                    {
                        continue;
                    }

                    if (modelsetting.Key == "mesh")
                    {
                        continue;
                    }

                    if (cfgNode.HasValue(modelsetting.Key))
                    {
                        cfgNode.RemoveValue(modelsetting.Key);
                    }

                    switch (modelsetting.Value.FieldType.ToString())
                    {
                        case "System.String":
                            if (string.IsNullOrEmpty((string)modelsetting.Value.GetValue(model)))
                            {
                                continue;
                            }
                            cfgNode.AddValue(modelsetting.Key, (string)modelsetting.Value.GetValue(model));
                            break;
                        case "System.Int32":
                            if ((int)modelsetting.Value.GetValue(model) == 0 && (int)modelsetting.Value.GetValue(defaults) == 0)
                            {
                                continue;
                            }
                            cfgNode.AddValue(modelsetting.Key, (int)modelsetting.Value.GetValue(model));
                            break;
                        case "System.Single":
                            if ((float)modelsetting.Value.GetValue(model) == 0 && (float)modelsetting.Value.GetValue(defaults) == 0)
                            {
                                continue;
                            }
                            cfgNode.AddValue(modelsetting.Key, (float)modelsetting.Value.GetValue(model));
                            break;
                        case "System.Double":
                            if ((double)modelsetting.Value.GetValue(model) == 0 && (double)modelsetting.Value.GetValue(defaults) == 0)
                            {
                                continue;
                            }
                            cfgNode.AddValue(modelsetting.Key, (double)modelsetting.Value.GetValue(model));
                            break;
                        case "System.Boolean":
                            cfgNode.AddValue(modelsetting.Key, (bool)modelsetting.Value.GetValue(model));
                            break;
                        case "UnityEngine.Vector3":
                            cfgNode.AddValue(modelsetting.Key, (Vector3)modelsetting.Value.GetValue(model));
                            break;
                        case "UnityEngine.Vector3d":
                            cfgNode.AddValue(modelsetting.Key, (Vector3d)modelsetting.Value.GetValue(model));
                            break;
                        case "CelestialBody":
                            cfgNode.AddValue(modelsetting.Key, ((CelestialBody)modelsetting.Value.GetValue(model)).name);
                            break;
                    }

                }
                catch
                {
                    Log.UserError("error in writing modelconfig: " + model.name + " key: " + modelsetting.Key);
                    throw;
                }
            }

            cfgNode.RemoveNodes("VARIANT");
            foreach (ModelVariant vaiant in model.variants.Values)
            {
                cfgNode.AddNode("VARIANT", vaiant.GetConfig());
            }
        }

        /// <summary>
        /// Reads the ConfigNode and sets the values into the instance
        /// </summary>
        /// <param name="target"></param>
        /// <param name="cfgNode"></param>
        internal static void ParseInstanceConfig(StaticInstance target, ConfigNode cfgNode)
        {
            if (!ConfigUtil.initialized)
            {
                ConfigUtil.InitTypes();
            }

            foreach (var field in ConfigUtil.instanceFields.Values)
            {
                ConfigUtil.ReadCFGNode(target, field, cfgNode);
            }
        }

        /// <summary>
        /// Writes out all the data of the instance To a ConfigNode (+ the Facilities)
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="cfgNode"></param>
        internal static void WriteInstanceConfig(StaticInstance instance, ConfigNode cfgNode)
        {

            foreach (var instanceSetting in ConfigUtil.instanceFields)
            {
                if (instanceSetting.Value.GetValue(instance) == null)
                {
                    continue;
                }
                if (instanceSetting.Key == "FacilityType")
                {
                    continue;
                }

                // No Longer save Legacy Values
                if (instanceSetting.Key == "RadialPosition" || instanceSetting.Key == "RadiusOffset" || instanceSetting.Key == "RotationAngle" || instanceSetting.Key == "RefLatitude" || instanceSetting.Key == "RefLongitude" || instanceSetting.Key == "IsRelativeToTerrain")
                {
                    continue;
                }

                ConfigUtil.Write2CfgNode(instance, instanceSetting.Value, cfgNode);

            }

            if (instance.hasFacilities)
            {
                for (int i = 0; i < instance.myFacilities.Count; i++)
                {

                    ConfigNode facNode = cfgNode.AddNode("Facility");
                    instance.myFacilities[i].WriteConfig(facNode);
                }
            }

            if (instance.hasLauchSites)
            {
                ConfigNode lsNode = cfgNode.AddNode("LaunchSite");
                LaunchSiteParser.WriteConfig(instance.launchSite, lsNode);
            }

            // save unsaved grassSettings before we write everything to the instance node
            if (instance.isSpawned)
            {
                GrassColor2[] grassArray = instance.mesh.GetComponents<GrassColor2>();
                if (grassArray.Length > 0)
                {
                    instance.grassColor2Configs.Clear();
                    foreach (GrassColor2 grassColor in grassArray)
                    {
                        instance.grassColor2Configs.Add(grassColor.GiveConfig());
                    }
                }
            }
            foreach (ConfigNode grassNode in instance.grassColor2Configs)
            {
                cfgNode.AddNode("GrassColor2", grassNode);
            }

        }


        /// <summary>
        /// Parser for MapDecalInstance Objects
        /// </summary>
        /// <param name="target"></param>
        /// <param name="cfgNode"></param>
        internal static void ParseMapDecalConfig(MapDecalInstance target, ConfigNode cfgNode)
        {
            if (!ConfigUtil.initialized)
            {
                ConfigUtil.InitTypes();
            }

            foreach (var field in ConfigUtil.mapDecalFields.Values)
            {
                ConfigUtil.ReadCFGNode(target, field, cfgNode);
            }
        }

        /// <summary>
        /// Parser for MapDecalInstance Objects
        /// </summary>
        /// <param name="target"></param>
        /// <param name="cfgNode"></param>
        internal static void ParseDecalsMapConfig(MapDecalsMap target, ConfigNode cfgNode)
        {
            if (!ConfigUtil.initialized)
            {
                ConfigUtil.InitTypes();
            }

            foreach (var field in ConfigUtil.mapDecalsMapFields.Values)
            {
                ConfigUtil.ReadCFGNode(target, field, cfgNode);
            }
        }

        /// <summary>
        /// Writer for MapDecalObjects
        /// </summary>
        /// <param name="mapDecalInstance"></param>
        /// <param name="cfgNode"></param>
        internal static void WriteMapDecalConfig(MapDecalInstance mapDecalInstance, ConfigNode cfgNode)
        {

            foreach (var mapDecalSetting in ConfigUtil.mapDecalFields)
            {
                if (mapDecalSetting.Value.GetValue(mapDecalInstance) != null)
                {
                    ConfigUtil.Write2CfgNode(mapDecalInstance, mapDecalSetting.Value, cfgNode);
                }
            }
        }

        /// <summary>
        /// Loads all KK_MAPDecals and places them on the planets
        /// </summary>
        internal static void LoadAllMapDecals()
        {
            UrlDir.UrlConfig[] configs = GameDatabase.Instance.GetConfigs("KK_MapDecal");

            foreach (UrlDir.UrlConfig conf in configs)
            {
                //create new Instance and Register in Database
                MapDecalInstance newMapDecalInstance = new MapDecalInstance();
                // set the configpath for saving
                newMapDecalInstance.configPath = conf.url.Substring(0, conf.url.LastIndexOf('/')) + ".cfg";
                // Load Settings into instance
                if (!ConfigUtil.LoadGuarded("Map decal", conf.url, delegate { ParseMapDecalConfig(newMapDecalInstance, conf.config); }))
                {
                    RemoveFailedDecal(newMapDecalInstance);
                }
            }

            HashSet<CelestialBody> bodies2Update = new HashSet<CelestialBody>();

            // remove all instances where no planet was assigned
            foreach (MapDecalInstance instance in DecalsDatabase.allMapDecalInstances)
            {
                if (instance.CelestialBody == null || instance.CelestialBody.pqsController == null)
                {
                    Log.UserWarning("Map decal " + instance.Name + " in " + instance.configPath + " not loaded: " + (instance.CelestialBody == null ? "its body isn't installed" : "no terrain on " + instance.CelestialBody.name));
                    RemoveFailedDecal(instance);
                    continue;
                }
                else
                {
                    //Log.Normal("Loaded MapDecal instance " + instance.Name);
                    if (!bodies2Update.Contains(instance.CelestialBody))
                    {
                        bodies2Update.Add(instance.CelestialBody);
                    }


                    if (!ConfigUtil.LoadGuarded("Map decal " + instance.Name, instance.configPath, delegate
                    {
                        MapDecalUtils.PlaceDecal(instance, false);
                        MapDecalUtils.SetGroupIfMissing(instance);
                    }))
                    {
                        RemoveFailedDecal(instance);
                    }
                }

            }
            // Rebuild spheres on all plants with new MapDecals
            foreach (CelestialBody body in bodies2Update)
            {
                MapDecalUtils.RebuildSphere(body);
            }
        }

        /// <summary>
        /// Writes out a mapdecal config
        /// </summary>
        /// <param name="instance"></param>
        internal static void SaveMapDecalInstance(MapDecalInstance instance)
        {
            if (instance.isInSavegame) return;

            if (instance.configPath == null)
            {
                string dir = ConfigUtil.NewInstanceDir(instance.Group);
                instance.configPath = dir + "/KK_MapDecal_" + instance.Name + ".cfg";
                if (System.IO.File.Exists(KSPUtil.ApplicationRootPath + "GameData/" + instance.configPath))
                {
                    instance.configPath = dir + "/KK_MapDecal_" + instance.Name + "_" + Guid.NewGuid() + ".cfg";
                }
            }

            // all decals of the file: a config may hold several
            List<ConfigNode> decalNodes = new List<ConfigNode>();
            foreach (MapDecalInstance decal in DecalsDatabase.allMapDecalInstances)
            {
                if (decal == instance || (!decal.isInSavegame && decal.configPath == instance.configPath))
                {
                    ConfigNode instanceNode = new ConfigNode("KK_MapDecal");
                    WriteMapDecalConfig(decal, instanceNode);
                    decalNodes.Add(instanceNode);
                }
            }

            WriteConfigFile(instance.configPath, KeepOfDecalNode, decalNodes);
        }


        // (a decal on a body that isn't installed wasn't loaded)
        private static ConfigNode KeepOfDecalNode(ConfigNode node)
        {
            return (IsNodeType(node, "KK_MapDecal") && ConfigUtil.IsBodyInstalled(node.GetValue("CelestialBody"))) ? null : node;
        }


        /// <summary>
        /// Writes out all map decal configs (not those in the savegame), and rewrites or removes the files of deleted decals
        /// </summary>
        internal static void SaveAllMapDecals()
        {
            HashSet<string> processed = new HashSet<string>();
            foreach (MapDecalInstance decal in DecalsDatabase.allMapDecalInstances)
            {
                if (decal.isInSavegame || (decal.configPath != null && processed.Contains(decal.configPath)))
                {
                    continue;
                }
                SaveMapDecalInstance(decal);
                processed.Add(decal.configPath);
            }
            foreach (MapDecalInstance deleted in DecalsDatabase.deletedMapDecals)
            {
                if (deleted.isInSavegame || string.IsNullOrEmpty(deleted.configPath) || processed.Contains(deleted.configPath))
                {
                    continue;
                }
                // no decal left in that file
                WriteConfigFile(deleted.configPath, KeepOfDecalNode, new ConfigNode[0]);
                processed.Add(deleted.configPath);
            }
            DecalsDatabase.deletedMapDecals.Clear();
        }



        /// <summary>
        /// Takes a deleted decal out of its config file now (after MapDecalUtils.DeleteDecal): the file is written again
        /// with the decals left in it, or removed when none is left. Save-game decals are saved with the game.
        /// </summary>
        internal static void RemoveMapDecalFromFile(MapDecalInstance deleted)
        {
            if (deleted == null || deleted.isInSavegame || string.IsNullOrEmpty(deleted.configPath))
            {
                return;
            }
            MapDecalInstance remaining = DecalsDatabase.allMapDecalInstances.FirstOrDefault(d => !d.isInSavegame && d.configPath == deleted.configPath);
            if (remaining != null)
            {
                // writes every decal of that file
                SaveMapDecalInstance(remaining);
            }
            else
            {
                WriteConfigFile(deleted.configPath, KeepOfDecalNode, new ConfigNode[0]);
            }
            DecalsDatabase.deletedMapDecals.Remove(deleted);
        }


        internal static void LoadAllMapDecalMaps()
        {
            foreach (UrlDir.UrlConfig conf in GameDatabase.Instance.GetConfigs("KK_DecalsMap"))
            {
                ConfigUtil.LoadGuarded("Decal map", conf.url, delegate { LoadMapDecalMap(conf); });
            }
        }


        // takes a decal out of the game that couldn't be loaded; its config stays in the file
        private static void RemoveFailedDecal(MapDecalInstance decal)
        {
            decal.gameObject.transform.parent = null;
            decal.mapDecal.transform.parent = null;
            decal.gameObject.DestroyGameObject();
            DecalsDatabase.DeleteMapDecalInstance(decal);
        }


        private static void LoadMapDecalMap(UrlDir.UrlConfig conf)
        {
            //create new Instance and Register in Database
            MapDecalsMap newMapDecalInstance = ScriptableObject.CreateInstance<MapDecalsMap>();
            // Load Settings into instance
            ParseDecalsMapConfig(newMapDecalInstance, conf.config);

            newMapDecalInstance.path = Path.GetDirectoryName(Path.GetDirectoryName(conf.url)).Replace('\\', '/');
            newMapDecalInstance.mapTexture = KKGraphics.GetTexture(newMapDecalInstance.path + "/" + newMapDecalInstance.Image, false);

            if (newMapDecalInstance.mapTexture == null)
            {
                Log.UserError("Image File " + newMapDecalInstance.path + "/" + newMapDecalInstance.Image + " could not be loaded");
                return;
            }

            if (newMapDecalInstance.UseAsHeighMap)
            {
                newMapDecalInstance.CreateMap(MapSO.MapDepth.Greyscale, newMapDecalInstance.mapTexture);
                newMapDecalInstance.isHeightMap = true;
            }
            else
            {
                newMapDecalInstance.CreateMap(MapSO.MapDepth.RGBA, newMapDecalInstance.mapTexture);
            }
            //Log.Normal("DecalsMap " + newMapDecalInstance.Name + " imported: " + (newMapDecalInstance.isHeightMap? "as HeighMap" : "as ColorMap"));

            newMapDecalInstance.map = newMapDecalInstance as MapSO;
            DecalsDatabase.RegisterMap(newMapDecalInstance);
        }


        /// <summary>
        /// Writes a config file under GameData. What KK doesn't write itself stays in it (other models, groups or
        /// decals, ModuleManager patches, nodes of other mods). Without anything left in it, the file is removed.
        /// </summary>
        /// <param name="keep">what stays of a node of the old file: the node, a part of it, or null</param>
        private static void WriteConfigFile(string configPath, Func<ConfigNode, ConfigNode> keep, IEnumerable<ConfigNode> newNodes)
        {
            string file = KSPUtil.ApplicationRootPath + "GameData/" + configPath;
            ConfigNode masterNode = new ConfigNode("");
            if (File.Exists(file))
            {
                // (without translating the #autoLOC tags)
                ConfigNode oldNode = ConfigNode.Load(file, true);
                if (oldNode != null)
                {
                    foreach (ConfigNode node in oldNode.GetNodes())
                    {
                        ConfigNode kept = keep(node);
                        if (kept != null)
                        {
                            masterNode.AddNode(kept);
                        }
                    }
                }
            }
            foreach (ConfigNode node in newNodes)
            {
                masterNode.AddNode(node);
            }

            if (masterNode.CountNodes == 0)
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
                return;
            }
            masterNode.Save(file, "Generated by Kerbal Konstructs");
        }


        // is it a node of this type? (also with a :NEEDS[...] of ModuleManager; a patch, @STATIC..., is not)
        private static bool IsNodeType(ConfigNode node, string type)
        {
            return node.name == type || node.name.StartsWith(type + ":", StringComparison.Ordinal);
        }


        // STATIC with a pointername: statics of a model that is defined somewhere else
        private static bool IsPointerNode(ConfigNode node)
        {
            string pointer = node.GetValue("pointername");
            return IsNodeType(node, "STATIC") && !string.IsNullOrEmpty(pointer) && !pointer.Equals("none", StringComparison.CurrentCultureIgnoreCase);
        }


        // the name LoadModels gives the model of a STATIC node
        private static string ModelNameOfNode(ConfigNode node, string configPath)
        {
            string name = node.GetValue("name");
            if (string.IsNullOrEmpty(name))
            {
                string title = node.GetValue("title");
                name = string.IsNullOrEmpty(title) ? "" : System.Text.RegularExpressions.Regex.Replace(title, @"\s+", "");
            }
            return string.IsNullOrEmpty(name) ? configPath : name;
        }


        /// <summary>
        /// Writes the definition of a model (with the statics in it) to its config file
        /// </summary>
        internal static void SaveModelNode(StaticModel model, ConfigNode modelConfig)
        {
            WriteConfigFile(model.configPath,
                node => (IsNodeType(node, "STATIC") && !IsPointerNode(node) && ModelNameOfNode(node, model.configPath) == model.name) ? null : node,
                new ConfigNode[] { modelConfig });
        }


        /// <summary>
        /// Writes all groups of a config file
        /// </summary>
        internal static void SaveGroupCenterFile(string configPath)
        {
            List<ConfigNode> groupNodes = new List<ConfigNode>();
            foreach (GroupCenter center in StaticDatabase.allGroupCenters.Where(g => g.configPath == configPath && !g.isInSavegame && !g.isBuiltIn))
            {
                ConfigNode groupNode = new ConfigNode("KK_GroupCenter");
                center.WriteConfig(groupNode);
                groupNodes.Add(groupNode);
            }
            // (a group on a body that isn't installed wasn't loaded)
            WriteConfigFile(configPath, node => (IsNodeType(node, "KK_GroupCenter") && ConfigUtil.IsBodyInstalled(node.GetValue("CelestialBody"))) ? null : node, groupNodes);
        }


        /// <summary>
        /// Writes all statics of a config file, one node for each model
        /// </summary>
        /// <param name="pathname"></param>
        internal static void SaveInstanceByCfg(string pathname)
        {

            if (string.IsNullOrEmpty(pathname))
            {
                Log.UserWarning("Trying to save a static insance with null configpath. ");
                return;
            }

            Log.Debug("Saving File: " + pathname);
            StaticInstance[] allInstances = StaticDatabase.allStaticInstances.Where(instance => instance.configPath == pathname && !instance.isInSavegame).ToArray();

            // statics in the file of their model stay with its definition
            foreach (StaticModel model in allInstances.Where(instance => instance.model.configPath == pathname).Select(instance => instance.model).Distinct().ToArray())
            {
                KerbalKonstructs.instance.SaveModelConfig(model);
            }

            List<ConfigNode> staticNodes = new List<ConfigNode>();
            foreach (IGrouping<string, StaticInstance> modelInstances in allInstances.Where(instance => instance.model.configPath != pathname).GroupBy(instance => instance.model.name))
            {
                ConfigNode staticNode = new ConfigNode("STATIC");
                staticNode.AddValue("pointername", modelInstances.Key);
                foreach (StaticInstance instance in modelInstances)
                {
                    ConfigNode inst = new ConfigNode("Instances");
                    ConfigParser.WriteInstanceConfig(instance, inst);
                    staticNode.AddNode(inst);
                }
                staticNodes.Add(staticNode);
            }

            WriteConfigFile(pathname, KeepOfStaticNode, staticNodes);
        }


        /// <summary>
        /// The statics in config files that couldn't be loaded because of an error (see StaticKey)
        /// </summary>
        internal static readonly HashSet<string> failedStatics = new HashSet<string>();

        /// <summary>
        /// The UUID of a static's Instances node, or its content if it has none
        /// </summary>
        internal static string StaticKey(ConfigNode instanceNode)
        {
            string uuid = instanceNode.GetValue("UUID");
            return string.IsNullOrEmpty(uuid) ? instanceNode.ToString() : uuid;
        }

        /// <summary>
        /// Is this static (its Instances node) in the file, but not in the game? Its body isn't installed, or it had an error
        /// </summary>
        internal static bool IsNotLoaded(ConfigNode instanceNode)
        {
            return !ConfigUtil.IsBodyInstalled(instanceNode.GetValue("CelestialBody")) || failedStatics.Contains(StaticKey(instanceNode));
        }


        // statics that aren't loaded stay in the file: their model or body isn't installed, or they had an error
        private static ConfigNode KeepOfStaticNode(ConfigNode node)
        {
            if (!IsPointerNode(node) || !StaticDatabase.HasModel(node.GetValue("pointername")))
            {
                return node;
            }
            ConfigNode kept = new ConfigNode(node.name);
            kept.AddValue("pointername", node.GetValue("pointername"));
            foreach (ConfigNode inst in node.GetNodes("Instances"))
            {
                if (IsNotLoaded(inst))
                {
                    kept.AddNode(inst);
                }
            }
            return (kept.CountNodes == 0) ? null : kept;
        }

        /// <summary>
        /// Loads all Group Centers from the Files
        /// </summary>
        internal static void LoadAllGroupCenter()
        {

            foreach (UrlDir.UrlConfig conf in GameDatabase.Instance.GetConfigs("KK_GroupCenter"))
            {
                ConfigUtil.LoadGuarded("Group " + conf.config.GetValue("Group"), conf.url, delegate
                {
                    GroupCenter center = new GroupCenter();
                    center.ParseCFGNode(conf.config);
                    center.configPath = conf.url.Substring(0, conf.url.LastIndexOf('/')) + ".cfg";
                    center.configUrl = conf;

                    center.Spawn();
                });
            }
        }

        internal static void ExportAll()
        {
            exportTime = "Export_" + DateTime.Now.ToString("yyyy-MM-dd_HHmm-ss" + "/");
            ExportAllGroups();
            ExportPQSMapDecals();
            CreateZips();
        }



        internal static void ExportAllGroups()
        {
            string basePath = KSPUtil.ApplicationRootPath + "GameData/KerbalKonstructs/ExportedInstances/" + exportTime;
            HashSet<string> parsedModels = new HashSet<string>();

            foreach (GroupCenter group in StaticDatabase.allGroupCenters)
            {
                if (group.isInSavegame) continue;

                parsedModels.Clear();

                if (!System.IO.Directory.Exists(basePath))
                {
                    System.IO.Directory.CreateDirectory(basePath);
                }

                if (!System.IO.Directory.Exists(basePath + group.Group))
                {
                    System.IO.Directory.CreateDirectory(basePath + group.Group);
                }

                if (!group.isBuiltIn)
                {
                    ConfigNode masterNode = new ConfigNode("");
                    ConfigNode childNode = new ConfigNode("KK_GroupCenter");
                    group.WriteConfig(childNode);
                    masterNode.AddNode(childNode);
                    masterNode.Save(basePath + group.Group + "/" + group.Group + "_center.cfg", "Generated by Kerbal Konstructs");
                }
                foreach (StaticInstance instance in group.childInstances)
                {
                    if (instance.isInSavegame) continue;

                    if (parsedModels.Contains(instance.model.name))
                    {
                        continue;
                    }
                    parsedModels.Add(instance.model.name);
                    StaticInstance[] allInstances = group.childInstances.Where(inst => inst.model.name == instance.model.name).ToArray();

                    ConfigNode instanceConfig = null;
                    ConfigNode staticNode = new ConfigNode("STATIC");

                    instanceConfig = new ConfigNode("STATIC");
                    instanceConfig.AddValue("pointername", instance.model.name);
                    staticNode.AddNode(instanceConfig);
                    foreach (StaticInstance modelInstance in allInstances)
                    {
                        ConfigNode inst = new ConfigNode("Instances");
                        ConfigParser.WriteInstanceConfig(modelInstance, inst);
                        instanceConfig.nodes.Add(inst);
                    }
                    staticNode.Save(basePath + group.Group + "/" + instance.model.name + ".cfg", "Generated by Kerbal Konstructs");

                }
            }
        }

        internal static void ExportPQSMapDecals()
        {
            string basePath = KSPUtil.ApplicationRootPath + "GameData/KerbalKonstructs/ExportedInstances/" + exportTime;

            foreach (MapDecalInstance mapDecalInstance in DecalsDatabase.allMapDecalInstances)
            {
                if (mapDecalInstance.isInSavegame) continue;

                if (!System.IO.Directory.Exists(basePath + mapDecalInstance.Group))
                {
                    System.IO.Directory.CreateDirectory(basePath + mapDecalInstance.Group);
                }

                ConfigNode masterNode = new ConfigNode("");
                ConfigNode instanceNode = new ConfigNode("KK_MapDecal");

                WriteMapDecalConfig(mapDecalInstance, instanceNode);

                masterNode.AddNode(instanceNode);

                masterNode.Save(basePath + mapDecalInstance.Group + "/" + mapDecalInstance.Name + "_PQSDecal.cfg", "Generated by Kerbal Konstructs");

            }
        }


        internal static void CreateZips()
        {

            string basePath = KSPUtil.ApplicationRootPath + "GameData/KerbalKonstructs/ExportedInstances/" + exportTime;
            string allFileName = "AllExports" + DateTime.Now.ToString("_yyyy-MMdd-HHmm-ss") + ".zip";


            ZipFile.CreateFromDirectory(basePath, KSPUtil.ApplicationRootPath + "GameData/KerbalKonstructs/ExportedInstances/" + allFileName, System.IO.Compression.CompressionLevel.Fastest, false);

            foreach (string dirname in Directory.GetDirectories(basePath))
            {

                string groupFilename = dirname + ".zip";

                if (File.Exists(groupFilename))
                {
                    File.Delete(groupFilename);
                }

                ZipFile.CreateFromDirectory(dirname, groupFilename, System.IO.Compression.CompressionLevel.Fastest, true);
                Directory.Delete(dirname, true);
            }
        }

    }
}
