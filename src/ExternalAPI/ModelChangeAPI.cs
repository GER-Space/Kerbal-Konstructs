using KerbalKonstructs.Core;

namespace KerbalKonstructs
{
    /// <summary>
    /// Swapping the model of a placed static, e.g. one road or tunnel piece for another shape
    /// </summary>
    public static partial class API
    {
        /// <summary>
        /// Gives a static of the save game (placed in the career editor, or with PlaceStatic inSavegame: true) another
        /// model. It keeps its UUID, group, position and rotation; the settings that belong to the old model (grass
        /// and terrain textures, variant) go back to the new model's defaults. No OnStaticPlaced / OnStaticRemoved.
        /// Returns false for an unknown static or model, or a static that is kept in an instance config file.
        /// </summary>
        public static bool ChangeModel(string uuid, string modelName)
        {
            StaticInstance instance = getStaticInstanceByUUID(uuid);
            StaticModel model = StaticDatabase.GetModelByName(modelName);
            if (instance == null || model == null || !instance.isInSavegame)
            {
                return false;
            }
            if (instance.model == model)
            {
                return true;
            }
            if (instance.isSpawned)
            {
                instance.Despawn();
            }
            instance.model = model;
            instance.VariantName = string.Empty;
            instance.grassColor2Configs.Clear();
            // spawned now (KK despawns it again when it's out of range, keeping its settings), set up like a new
            // static: the terrain shader with the terrain color
            instance.TrySpawn();
            KKTerrain.SetupNewStatic(instance);
            return true;
        }
    }
}
