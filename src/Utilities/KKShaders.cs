using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using KerbalKonstructs.Core;
using UnityEngine;

namespace KerbalKonstructs
{
    /// <summary>
    /// KK's shaders (KK/PBR/Metallic, KK/PBR/Transparent, KK/Terrain, ...) for models (.mu): KK loads its shader bundle
    /// when KSP starts (KKHarmony), before KSP loads the models, and KSP's model reader looks shader names up here
    /// instead of with Shader.Find, which doesn't see shaders from asset bundles. Names that aren't KK's go on to
    /// Shabby (if installed, so its shaders still work in models) or Shader.Find.
    /// </summary>
    public static class KKShaders
    {
        private static Func<string, Shader> otherFind;
        private static bool otherFindLooked;

        /// <summary>The shader for a model material: KK's own, else another mod's (Shabby), else Unity's</summary>
        public static Shader FindShader(string name)
        {
            Shader shader = KKGraphics.GetBundleShader(name);
            if (shader != null)
            {
                return shader;
            }
            if (!otherFindLooked)
            {
                otherFindLooked = true;
                otherFind = ShabbyFind();
            }
            shader = otherFind != null ? otherFind(name) : Shader.Find(name);
            if (shader == null && name != null && name.StartsWith("KK/"))
            {
                // KK's bundle is missing or older than the model: a stock shader instead, so the model still loads
                // (a material without a shader makes KSP drop the whole model)
                string stand = name.Contains("Transparent") ? "KSP/Alpha/Translucent" : "KSP/Diffuse";
                if (missing.Add(name))
                {
                    Log.UserError("Shader " + name + " is not in KK's shader bundle (GameData/KerbalKonstructs/Shaders), models use " + stand + " instead");
                }
                shader = Shader.Find(stand);
            }
            return shader;
        }

        private static readonly HashSet<string> missing = new HashSet<string>();

        /// <summary>Shabby.Shabby.FindShader(string), if Shabby is installed</summary>
        private static Func<string, Shader> ShabbyFind()
        {
            foreach (AssemblyLoader.LoadedAssembly loaded in AssemblyLoader.loadedAssemblies)
            {
                if (loaded.name != "Shabby")
                {
                    continue;
                }
                MethodInfo method = loaded.assembly.GetType("Shabby.Shabby")?.GetMethod("FindShader", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(string) }, null);
                if (method != null && method.ReturnType == typeof(Shader))
                {
                    return (Func<string, Shader>)Delegate.CreateDelegate(typeof(Func<string, Shader>), method);
                }
            }
            return null;
        }
    }


    /// <summary>
    /// KSP's model reader (PartReader.ReadMaterial4, the materials of .mu files) finds shaders with KKShaders.FindShader.
    /// First of the transpilers, so a Shabby that patches the same call still gets the names KK doesn't know.
    /// </summary>
    [HarmonyPatch]
    internal static class PartReaderShaderPatch
    {
        // PartReader is internal to KSP
        private static MethodBase TargetMethod() => AccessTools.Method(typeof(Part).Assembly.GetType("PartReader"), "ReadMaterial4");

        [HarmonyPriority(Priority.First)]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo find = AccessTools.Method(typeof(Shader), nameof(Shader.Find), new[] { typeof(string) });
            MethodInfo ours = AccessTools.Method(typeof(KKShaders), nameof(KKShaders.FindShader));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(find))
                {
                    instruction.operand = ours;
                }
                yield return instruction;
            }
        }
    }
}
