using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// TEMPORARY diagnostics for the shadow stripes at Space Centers on other bodies: logs the lights, the shadow quality
    /// settings and the cameras 5 s after the Space Center or flight scene started, to compare both. Remove after use.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    internal class ShadowDiagnostics : MonoBehaviour
    {
        private void Start()
        {
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedScene == GameScenes.FLIGHT)
            {
                Invoke(nameof(Dump), 5f);
            }
        }

        private void Dump()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Shadow diagnostics, scene " + HighLogic.LoadedScene + ", body " + (FlightGlobals.currentMainBody != null ? FlightGlobals.currentMainBody.name : "none") +
                ", off-world Space Center " + OffworldSpaceCenter.Active);
            text.AppendLine("Quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ": shadows " + QualitySettings.shadows + ", resolution " + QualitySettings.shadowResolution +
                ", distance " + QualitySettings.shadowDistance + ", cascades " + QualitySettings.shadowCascades + ", 2split " + QualitySettings.shadowCascade2Split +
                ", 4split " + QualitySettings.shadowCascade4Split + ", projection " + QualitySettings.shadowProjection + ", near plane offset " + QualitySettings.shadowNearPlaneOffset);
            foreach (Light light in Resources.FindObjectsOfTypeAll<Light>())
            {
                if (light == null || !light.gameObject.scene.IsValid() || light.shadows == LightShadows.None)
                {
                    continue;
                }
                text.AppendLine("Light " + Path(light.transform) + ": " + light.type + ", active " + (light.isActiveAndEnabled) + ", shadows " + light.shadows + ", strength " + light.shadowStrength +
                    ", bias " + light.shadowBias + ", normal bias " + light.shadowNormalBias + ", near plane " + light.shadowNearPlane + ", resolution " + light.shadowResolution +
                    ", custom resolution " + light.shadowCustomResolution + ", culling mask " + light.cullingMask + ", intensity " + light.intensity + ", rotation " + light.transform.rotation.eulerAngles);
            }
            foreach (Camera camera in Camera.allCameras)
            {
                text.AppendLine("Camera " + Path(camera.transform) + ": depth " + camera.depth + ", near " + camera.nearClipPlane + ", far " + camera.farClipPlane +
                    ", culling mask " + camera.cullingMask + ", rendering path " + camera.actualRenderingPath + ", command buffers " + camera.commandBufferCount +
                    ", position " + camera.transform.position);
            }
            Sun sun = Sun.Instance;
            if (sun != null)
            {
                text.AppendLine("Sun: bias Space Center " + sun.shadowBiasSpaceCentre + ", flight " + sun.shadowBiasFlight + ", normal bias zero/mid/far " + sun.shadowNmlBiasZero + "/" +
                    sun.shadowNmlBiasMid + "/" + sun.shadowNmlBiasFar + " at " + sun.shadowNmlBiasMidDist + "/" + sun.shadowNmlBiasFarDist);
            }
            foreach (AssemblyLoader.LoadedAssembly assembly in AssemblyLoader.loadedAssemblies)
            {
                if (assembly.name.ToLower().Contains("scatterer") || assembly.name.ToLower().Contains("parallax") || assembly.name.ToLower().Contains("eve"))
                {
                    text.AppendLine("Mod loaded: " + assembly.name);
                }
            }
            Log.Normal(text.ToString());
        }

        private static string Path(Transform transform)
        {
            string path = transform.name;
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }
            return path;
        }
    }
}
