using KerbalKonstructs.Core;
using KerbalKonstructs.UI2;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs
{
    /// <summary>
    /// Pictures of static models for other mods' windows (build lists): the same renders as KK's model list, with
    /// the look of the models' AdvancedTextures and GrassColor modules.
    /// </summary>
    public static partial class API
    {
        private static ModelPreviewRenderer stillRenderer;
        private static int stillRendererSize;
        private static readonly Dictionary<string, Texture2D> stills = new Dictionary<string, Texture2D>();

        /// <summary>
        /// A still picture of a static model (size × size pixels, seen from above at an angle like KK's model list),
        /// or null for an unknown model. Rendered the first time it's asked for, then kept: don't destroy it. The
        /// grass looks like the terrain at the group center new statics would spawn at, as when it was rendered.
        /// </summary>
        public static Texture2D GetModelPreview(string modelName, int size = 128)
        {
            StaticModel model = StaticDatabase.GetModelByName(modelName);
            if (model == null)
            {
                return null;
            }
            string key = modelName + "@" + size;
            // (the modules of a model config have no Unity object behind them: compare the references, see ModelPreviewModules)
            if (model.modules != null && model.modules.Any(module => !ReferenceEquals(module, null) && module.moduleClassname == "FlagDecal"))
            {
                // another game, another flag
                key += "@" + HighLogic.CurrentGame?.flagURL;
            }
            if (stills.TryGetValue(key, out Texture2D cached) && cached != null)
            {
                return cached;
            }
            if (stillRenderer == null || stillRendererSize != size)
            {
                if (stillRenderer != null)
                {
                    Object.Destroy(stillRenderer.gameObject);
                }
                stillRenderer = ModelPreviewRenderer.Create(1, size);
                stillRenderer.spinning = false;
                Object.DontDestroyOnLoad(stillRenderer.gameObject);
                stillRendererSize = size;
            }
            stillRenderer.SetModels(new List<StaticModel> { model });
            if (!stillRenderer.RenderStill(0, 30f))
            {
                return null;
            }
            RenderTexture source = stillRenderer.GetTexture(0);
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = source;
            Texture2D picture = new Texture2D(size, size, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            picture.Apply(false, true);
            RenderTexture.active = active;
            stillRenderer.SetModels(null);
            picture.name = "KKPreview_" + key;
            stills[key] = picture;
            return picture;
        }
    }
}
