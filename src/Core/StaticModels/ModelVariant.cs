using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    class ModelVariant
    {

        public string name = "Default";
        public string newMeshName = "";
        public string deactivateTransforms = "";
        // the blend mask of the grass meshes (GrassColor2, KKTerrain) in this variant, instead of the module's
        // DefaultBlendMaskTexture; blendMaskMesh: only of the mesh with this name (GrassMeshName), empty: of all
        public string blendMaskTexture = "";
        public string blendMaskMesh = "";
        //public string activateTransforms = "";


        internal StaticModel model;

        internal GameObject prefab;

        // private List<string> transforms2Activate = new List<string>();
        private List<string> transforms2Deactivate = new List<string>();

        internal List<TextureSet> textureSets = new List<TextureSet>();

        private string[] seperators = new string[] {",", ";" };

        private ConfigNode origVariantNode;


        internal ModelVariant(StaticModel baseModel, ConfigNode variantNode)
        {
            origVariantNode = variantNode;
            model = baseModel;

            variantNode.TryGetValue("name", ref name);

            variantNode.TryGetValue("newMeshName", ref newMeshName);
            variantNode.TryGetValue("deactivateTransforms", ref deactivateTransforms);
            variantNode.TryGetValue("blendMaskTexture", ref blendMaskTexture);
            variantNode.TryGetValue("blendMaskMesh", ref blendMaskMesh);
            //            variantNode.TryGetValue("activateTransforms", ref activateTransforms);

            //            transforms2Activate = actiateTransforms.Split(seperators, StringSplitOptions.RemoveEmptyEntries).ToList();
            String[] tmpList = deactivateTransforms.Split(seperators, StringSplitOptions.RemoveEmptyEntries);
            
            foreach (string value in tmpList)
            {
                transforms2Deactivate.Add(value.Trim());
            }


            model.hasVariants = true;

            foreach (ConfigNode tsNode in variantNode.GetNodes("TextureSet"))
            {
                //Log.Normal("found TextureSet:");
                if (!tsNode.HasValue("transforms"))
                {
                    continue;
                }
                TextureSet set = new TextureSet();
                tsNode.TryGetValue("color", ref set.newColor);
                tsNode.TryGetValue("texture", ref set.newTexture);
                set.targetTransforms = tsNode.GetValue("transforms").Split(seperators, StringSplitOptions.RemoveEmptyEntries).ToList();
                textureSets.Add(set);
            }
        }

        internal ConfigNode GetConfig()
        {
            return origVariantNode;
        }



        /// <summary>The variant of a static (without a name the first one, like SpawnVariant), or null</summary>
        private static ModelVariant Of(StaticInstance instance)
        {
            if (instance?.model == null || !instance.model.hasVariants)
            {
                return null;
            }
            if (String.IsNullOrEmpty(instance.VariantName))
            {
                return instance.model.variants.Values.FirstOrDefault();
            }
            ModelVariant variant;
            return instance.model.variants.TryGetValue(instance.VariantName, out variant) ? variant : null;
        }

        /// <summary>The blend mask this variant gives a grass mesh, or null</summary>
        private string BlendMaskFor(string meshName)
        {
            return !String.IsNullOrEmpty(blendMaskTexture) && (String.IsNullOrEmpty(blendMaskMesh) || blendMaskMesh == meshName) ? blendMaskTexture : null;
        }

        /// <summary>
        /// The blend mask the static's variant gives a grass mesh, or null: then the module's default counts. A mask that
        /// is saved with the static comes before both.
        /// </summary>
        internal static string GetBlendMask(StaticInstance instance, string meshName)
        {
            return Of(instance)?.BlendMaskFor(meshName);
        }

        /// <summary>
        /// Switches a static to another variant of its model: it's spawned again with the variant's mesh and textures.
        /// Its grass settings stay, except for the blend mask: a variant with a mask brings its own, one without goes
        /// back to the module's default, unless another mask was chosen by hand.
        /// </summary>
        internal static void Switch(StaticInstance instance, string variantName)
        {
            ModelVariant before = Of(instance);
            instance.VariantName = variantName;
            ModelVariant now = Of(instance);

            bool spawned = instance.isSpawned;
            if (spawned)
            {
                // writes the grass settings to grassColor2Configs, where the modules read them again
                instance.Despawn();
            }
            foreach (ConfigNode node in instance.grassColor2Configs)
            {
                string meshName = node.GetValue("GrassMeshName");
                string oldMask = before?.BlendMaskFor(meshName), newMask = now?.BlendMaskFor(meshName);
                if (newMask != null)
                {
                    node.SetValue("BlendMaskTexture", newMask, true);
                }
                else if (oldMask != null && node.GetValue("BlendMaskTexture") == oldMask)
                {
                    node.RemoveValue("BlendMaskTexture");
                }
            }
            if (spawned)
            {
                instance.TrySpawn();
            }
        }


        internal static GameObject SpawnVariant(StaticInstance instance)
        {
            if (instance.model.hasVariants)
            {
                if (!String.IsNullOrEmpty(instance.VariantName))
                {

                    if (instance.model.variants.ContainsKey(instance.VariantName))
                    {

                        ModelVariant variant = instance.model.variants[instance.VariantName];
                        if (String.IsNullOrEmpty(variant.newMeshName))
                        {
                            variant.newMeshName = instance.model.mesh;
                            variant.prefab = instance.model.prefab;
                        }
                        else
                        {
                            variant.prefab = GameDatabase.Instance.GetModelPrefab(instance.model.path + "/" + variant.newMeshName);
                            if (variant.prefab == null)
                            {
                                Log.UserError("Could not find " + instance.model.path + "/" + variant.newMeshName + ".mu! Did the modder forget to include it or did you actually install it?");
                                return SpawnDefault(instance);
                            }
                        }

                        return GameObject.Instantiate(variant.prefab);
                    }
                    else
                    {
                        Log.UserError("Cannot find variant: " + instance.VariantName + "on model " + instance.model.name + ", using the default model");
                        return SpawnDefault(instance);
                    }
                }
                else if (instance.model.variants.Count > 0)
                {
                    // Default is the first one
                    instance.VariantName = instance.model.variants.Keys.ToArray()[0];
                    return SpawnVariant(instance);
                }
                else
                {
                    return SpawnDefault(instance);
                }
            }
            else
            {
                return SpawnDefault(instance);
            }
        }

        private static GameObject SpawnDefault(StaticInstance instance)
        {
            if (instance.model.prefab == null)
            {
                Log.UserError("No prefab found for model: " + instance.model.name);
                return null;
            }
            return GameObject.Instantiate(instance.model.prefab);
        }

        internal static void ApplyVariant(StaticInstance instance)
        {
            if (!instance.model.hasVariants || String.IsNullOrEmpty(instance.VariantName))
            {
                return;
            }

            if (!(instance.model.variants.ContainsKey(instance.VariantName)))
            {
                Log.UserError("Cannot find variant: " + instance.VariantName + "on model " + instance.model.name);
                return;
            }

            ModelVariant variant = instance.model.variants[instance.VariantName];

            // apply Textures before altering them later
            foreach (AdvancedTextures advTexture in instance.gameObject.GetComponentsInChildren<AdvancedTextures>(true))
            {
                advTexture.Start();
            }


            variant.AlterTexture(instance.mesh);

            variant.DeactivateGameObjects(instance.mesh);

            if (instance == UI2.InstanceEditor.selectedInstance)
            {
                instance.gameObject.BroadcastMessage("StaticObjectUpdate");
            }

        }



        internal void DeactivateGameObjects(GameObject gameObject)
        {
            foreach (Transform transform in gameObject.GetComponentsInChildren<Transform>(true))
            {
                if (transforms2Deactivate.Contains(transform.name))
                {
                    transform.gameObject.SetActive(false);
                }
            }

        }

        internal void ActivateGameObjects(GameObject gameObject)
        {


        }

        internal void AlterTexture(GameObject gameObject)
        {
            //Log.Normal("called");

            foreach (TextureSet set in textureSets)
            {

                //Log.Normal("Apply TextureSet");
                foreach (MeshRenderer renderer in gameObject.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!set.targetTransforms.Contains("Any") && !set.targetTransforms.Contains(renderer.transform.name))
                    {
                        continue;
                    }

                    if (!String.IsNullOrEmpty(set.newTexture))
                    {
                        renderer.material.mainTexture = KKGraphics.GetTexture(set.newTexture);
                    }

                    if (!String.IsNullOrEmpty(set.newColor))
                    {
                        Color color = ConfigNode.ParseColor(set.newColor);

                        renderer.material.color = color;
                    }
                }
            }
        }


        internal class TextureSet
        {
            internal string newTexture = "";
            internal string newColor = "";
            internal List<string> targetTransforms = new List<string>();
        }

    }
}
