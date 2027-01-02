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
            return shader != null ? shader : OwnShader(name);
        }

        /// <summary>KK's shader with that name, a stock shader for one that its bundle doesn't have, or null for other names</summary>
        internal static Shader OwnShader(string name)
        {
            Shader shader = KKGraphics.GetBundleShader(name);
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
    /// KSPCommunityFixes reads .mu files with its own reader (FastLoader), so its shader lookups are patched the same way:
    /// MuParser.ReadMaterial4 (up to 1.41) and ShaderHelpers.GetShader(string) (later versions).
    /// First of the transpilers, so a Shabby that patches the same call still gets the names KK doesn't know.
    /// (KSP Retooled has a model reader of its own: UnityFindShaderPatch.)
    /// </summary>
    [HarmonyPatch]
    internal static class PartReaderShaderPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            // PartReader is internal to KSP
            yield return AccessTools.Method(typeof(Part).Assembly.GetType("PartReader"), "ReadMaterial4");

            foreach (AssemblyLoader.LoadedAssembly loaded in AssemblyLoader.loadedAssemblies)
            {
                if (loaded.name != "KSPCommunityFixes")
                {
                    continue;
                }
                MethodBase method = loaded.assembly.GetType("KSPCommunityFixes.Library.MuParser")?.GetMethod("ReadMaterial4",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
                if (method != null)
                {
                    yield return method;
                }
                method = loaded.assembly.GetType("KSPCommunityFixes.Library.ShaderHelpers")?.GetMethod("GetShader",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(string) }, null);
                if (method != null)
                {
                    yield return method;
                }
                break;
            }
        }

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


    /// <summary>
    /// KSP Retooled (KSP 1.13 on Unity 6) loads the models with a reader of its own. In its Unity, Shader.Find is a
    /// managed method that asks ResourcesAPI.FindShaderByName, so there KK answers for its shaders whoever asks for them.
    /// KSP 1.12's Unity (2019.4) doesn't have that method (Shader.Find is native code, Harmony can't patch it) and doesn't
    /// need this patch: PartReaderShaderPatch.
    /// </summary>
    [HarmonyPatch]
    internal static class UnityFindShaderPatch
    {
        private static MethodBase TargetMethod() => typeof(Shader).Assembly.GetType("UnityEngine.ResourcesAPI")?.GetMethod("FindShaderByName",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(string) }, null);

        private static bool Prepare() => TargetMethod() != null;

        private static void Postfix(string __0, ref Shader __result)
        {
            if (__result == null)
            {
                __result = KKShaders.OwnShader(__0);
            }
        }
    }
}
