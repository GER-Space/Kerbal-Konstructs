using KerbalKonstructs.Core;

namespace KerbalKonstructs
{
    /// <summary>
    /// The blend mask of a static's grass / terrain meshes (GrassColor2 and KKTerrain modules), for mods that draw
    /// different shapes on one model with masks, e.g. road pieces (straight, bend, crossing, ...).
    /// </summary>
    public static partial class API
    {
        /// <summary>
        /// Sets the blend mask of the static's grass meshes (only the one named meshName, or all of them for null)
        /// and redraws them. texture: a KK texture path ("Mod/Folder/Texture" in GameData, or "BUILTIN:/name").
        /// The new mask is saved with the static (savegame statics with the game, others when KK saves them).
        /// Returns false for an unknown static, or one without grass meshes.
        /// </summary>
        public static bool SetBlendMask(string uuid, string texture, string meshName = null)
        {
            StaticInstance instance = getStaticInstanceByUUID(uuid);
            if (instance == null || string.IsNullOrEmpty(texture))
            {
                return false;
            }
            bool found = false;
            if (instance.isSpawned && instance.mesh != null)
            {
                foreach (GrassColor2 grass in instance.mesh.GetComponents<GrassColor2>())
                {
                    if (meshName != null && grass.GrassMeshName != meshName)
                    {
                        continue;
                    }
                    grass.blendMaskTextureName = texture;
                    grass.ApplySettings();
                    // ApplySettings leaves the materials alone while the grass color is unset (the terrain shader with
                    // the terrain color): the mask goes onto them here
                    grass.blendMaskTexture = KKGraphics.GetTexture(texture);
                    foreach (UnityEngine.Material material in grass.grassMaterials)
                    {
                        if (material != null)
                        {
                            material.SetTexture("_BlendMaskTexture", grass.blendMaskTexture);
                        }
                    }
                    found = true;
                }
            }
            // not spawned (or spawned again later): the configs the modules read when they start
            foreach (ConfigNode node in instance.grassColor2Configs)
            {
                if (meshName != null && node.GetValue("GrassMeshName") != meshName)
                {
                    continue;
                }
                node.SetValue("BlendMaskTexture", texture, true);
                found = true;
            }
            return found;
        }

        /// <summary>
        /// The blend mask of the static's first grass mesh (or the one named meshName), or null if it has none
        /// </summary>
        public static string GetBlendMask(string uuid, string meshName = null)
        {
            StaticInstance instance = getStaticInstanceByUUID(uuid);
            if (instance == null)
            {
                return null;
            }
            if (instance.isSpawned && instance.mesh != null)
            {
                foreach (GrassColor2 grass in instance.mesh.GetComponents<GrassColor2>())
                {
                    if (meshName == null || grass.GrassMeshName == meshName)
                    {
                        return grass.blendMaskTextureName;
                    }
                }
            }
            foreach (ConfigNode node in instance.grassColor2Configs)
            {
                if (meshName == null || node.GetValue("GrassMeshName") == meshName)
                {
                    return node.GetValue("BlendMaskTexture");
                }
            }
            return null;
        }
    }
}
