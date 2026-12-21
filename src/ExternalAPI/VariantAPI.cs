using KerbalKonstructs.Core;
using System.Collections.Generic;
using System.Linq;

namespace KerbalKonstructs
{
    /// <summary>
    /// The model variant of a placed static (VARIANT nodes of its model), e.g. the shapes of a tunnel piece
    /// </summary>
    public static partial class API
    {
        /// <summary>The names of a model's variants (empty for a model without variants)</summary>
        public static List<string> GetVariants(string modelName)
        {
            StaticModel model = StaticDatabase.GetModelByName(modelName);
            return model != null && model.hasVariants ? model.variants.Keys.ToList() : new List<string>();
        }

        /// <summary>The variant of a static, or null for an unknown static or one without variants</summary>
        public static string GetVariant(string uuid)
        {
            StaticInstance instance = getStaticInstanceByUUID(uuid);
            if (instance?.model == null || !instance.model.hasVariants)
            {
                return null;
            }
            return string.IsNullOrEmpty(instance.VariantName) ? instance.model.variants.Keys.FirstOrDefault() : instance.VariantName;
        }

        /// <summary>
        /// Switches a static to another variant of its model and respawns it, as KK's variant selector does. Its
        /// other settings stay (the grass settings are kept over the respawn). Returns false for an unknown static or
        /// variant.
        /// </summary>
        public static bool SetVariant(string uuid, string variantName)
        {
            StaticInstance instance = getStaticInstanceByUUID(uuid);
            if (instance?.model == null || !instance.model.hasVariants || variantName == null || !instance.model.variants.ContainsKey(variantName))
            {
                return false;
            }
            if (instance.VariantName == variantName)
            {
                return true;
            }
            instance.VariantName = variantName;
            if (instance.isSpawned)
            {
                instance.Despawn();
                instance.TrySpawn();
            }
            return true;
        }
    }
}
