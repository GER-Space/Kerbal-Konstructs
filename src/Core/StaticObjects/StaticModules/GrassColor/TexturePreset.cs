using System;
using System.Collections.Generic;
using System.Linq;

namespace KerbalKonstructs.Core
{

    enum TextureUsage
    {
        Unused,
        Texture,
        BlendMask
    }

    class TexturePreset
    {
        internal string texturePath = "";
        internal TextureUsage usage = TextureUsage.Unused;
    }


    /// <summary>
    /// The textures offered by the texture picker of the grass editors: the KK_TexturePreset config nodes,
    /// the textures found on the stock KSC models (additionalTextures, filled by SquadStatics) and the textures
    /// the models bring for their GrassColor2 / KKTerrain modules (so they can be picked again and used on other
    /// statics).
    /// (the window part of the old TextureSelector is now UI2.TexturePicker)
    /// </summary>
    static class TexturePresets
    {
        private static bool isInitialized = false;
        private static List<TexturePreset> textureList = new List<TexturePreset>();

        internal static List<TexturePreset> additionalTextures = new List<TexturePreset>();

        // the presets' normal maps (KK_TexturePreset NormalMap: the one KSP uses with the texture), by texture path; read
        // on their own (not with the picker list, which needs all models loaded)
        private static Dictionary<string, string> normalMaps = null;

        /// <summary>
        /// The normal map a texture preset names for the texture (e.g. BUILTIN:/normal_002_grass for
        /// BUILTIN:/diffuse_003_grass), or null
        /// </summary>
        internal static string NormalMapOf(string texturePath)
        {
            if (string.IsNullOrEmpty(texturePath))
            {
                return null;
            }
            if (normalMaps == null)
            {
                normalMaps = new Dictionary<string, string>();
                foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("KK_TexturePreset"))
                {
                    string texture = node.GetValue("TextureFile");
                    string normal = node.GetValue("NormalMap");
                    if (!string.IsNullOrEmpty(texture) && !string.IsNullOrEmpty(normal))
                    {
                        normalMaps[texture] = normal;
                    }
                }
            }
            string normalMap;
            return normalMaps.TryGetValue(texturePath, out normalMap) ? normalMap : null;
        }

        // the texture fields of the GrassColor2 / KKTerrain modules in the model configs, and their picker list
        private static readonly Dictionary<string, TextureUsage> moduleTextureFields = new Dictionary<string, TextureUsage>
        {
            { "DefaultNearGrassTexture", TextureUsage.Texture },
            { "DefaultFarGrassTexture", TextureUsage.Texture },
            { "DefaultTarmacTexture", TextureUsage.Texture },
            { "DefaultThirdTexture", TextureUsage.Texture },
            { "DefaultFourthTexture", TextureUsage.Texture },
            { "DefaultBlendMaskTexture", TextureUsage.BlendMask },
        };


        private static void Initialize()
        {
            if (isInitialized)
            {
                return;
            }
            isInitialized = true;
            textureList = new List<TexturePreset>(additionalTextures);
            foreach (ConfigNode colorNode in GameDatabase.Instance.GetConfigNodes("KK_TexturePreset"))
            {
                if (colorNode.HasValue("TextureFile") && colorNode.HasValue("Usage"))
                {
                    TexturePreset preset = new TexturePreset();
                    preset.texturePath = colorNode.GetValue("TextureFile");

                    if (!Enum.TryParse(colorNode.GetValue("Usage"), true, out preset.usage))
                    {
                        preset.usage = TextureUsage.Unused;
                    }

                    Add(preset.texturePath, preset.usage);
                }
            }
            AddModelTextures();
            textureList.Sort(delegate (TexturePreset first, TexturePreset second)
            {
                return first.texturePath.CompareTo(second.texturePath);
            });
        }


        /// <summary>
        /// Adds a texture to the picker list, once per usage
        /// </summary>
        private static void Add(string texturePath, TextureUsage usage)
        {
            if (string.IsNullOrEmpty(texturePath))
            {
                return;
            }
            if (textureList.Any(x => x.texturePath == texturePath && x.usage == usage))
            {
                return;
            }
            textureList.Add(new TexturePreset { texturePath = texturePath, usage = usage });
        }


        /// <summary>
        /// The textures the models set in their GrassColor2 / KKTerrain modules (e.g. their own tarmac texture) and the
        /// blend masks of their variants.
        /// Paths that aren't in the GameDatabase or (BUILTIN:/) among KSP's loaded textures are left out, with a warning
        /// naming the model (e.g. a typo like ksp_ for ksc_ in another mod's model config).
        /// </summary>
        private static void AddModelTextures()
        {
            foreach (StaticModel model in StaticDatabase.allStaticModels)
            {
                if (model.modules == null)
                {
                    continue;
                }
                foreach (StaticModule module in model.modules)
                {
                    // the module descriptions are created with new (not by Unity): == null would be true for them
                    if (ReferenceEquals(module, null) || (module.moduleClassname != "GrassColor2" && module.moduleClassname != "KKTerrain"))
                    {
                        continue;
                    }
                    foreach (KeyValuePair<string, TextureUsage> field in moduleTextureFields)
                    {
                        if (!module.moduleFields.TryGetValue(field.Key, out string texturePath))
                        {
                            continue;
                        }
                        AddModelTexture(model, field.Key, texturePath, field.Value);
                    }
                }
                foreach (ModelVariant variant in model.variants.Values)
                {
                    AddModelTexture(model, "variant " + variant.name + ", blendMaskTexture", variant.blendMaskTexture, TextureUsage.BlendMask);
                }
            }
        }

        private static void AddModelTexture(StaticModel model, string field, string texturePath, TextureUsage usage)
        {
            texturePath = texturePath.Trim().Replace("\\", "/");
            if (texturePath.Length == 0)
            {
                return;
            }
            bool builtin = texturePath.StartsWith("BUILTIN:");
            if ((builtin && KKGraphics.FindBuiltinTexture(texturePath.Replace("BUILTIN:/", "").Replace("BUILTIN:", "")) == null)
                || (!builtin && !GameDatabase.Instance.ExistsTexture(texturePath)))
            {
                Log.UserWarning("Model " + model.name + ": " + field + " " + texturePath + " not found");
                return;
            }
            Add(texturePath, usage);
        }


        /// <summary>
        /// The texture paths for one usage, sorted by path
        /// </summary>
        internal static List<string> GetTextures(TextureUsage usage)
        {
            Initialize();
            return textureList.Where(preset => preset.usage == usage).Select(preset => preset.texturePath).Distinct().ToList();
        }
    }
}
