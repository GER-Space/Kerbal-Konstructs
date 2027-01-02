using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Inputs of the KK terrain shader (KK/Terrain, used by the KKTerrain module), which draws KK ground meshes like the
    /// stock PQS terrain underneath. KK/Terrain follows "Terrain/PQS/PQS Main Shader - Triplanar Zoom Rotation" (the
    /// terrain shader of the higher terrain qualities); for planets with another PQS shader the parameters below make it
    /// work like those (no zoom, no specular, brightness 1, their near tiling and texture strength).
    ///
    /// Globals of the current planet (UpdateGlobals; the rotation and sun every frame, the rest when the planet or its
    /// terrain material changes):
    ///  _KKWorldToPlanet / _KKPlanetToWorld  rotation between world space and the planet frame (the PQS transform)
    ///  _KKSunDirection   world direction from the sun to the planet (the direction the light travels)
    ///  _KKZoomFactor, _KKZoomBlendWidth, _KKZoomRotation   the zoom levels (_factor, _factorBlendWidth, _factorRotation)
    ///  _KKAlbedoBrightness, _KKSpecularColor, _KKSmoothnessScale, _KKLambertDiffuse   the lighting
    ///  _KKRawTriplanar   the triplanar weights (|normal| or |normal|^10 normalized)
    ///  _KKAerialEnabled, _KKGlobalDensity, _KKFogColorRamp, _KKFogRampV   the haze. KSP itself sets
    ///                    _heightDensityAtViewer and _floatingOriginOffset.
    ///  _KKSteepEnabled, _KKSteepTex, _KKSteepBumpMap, _KKSteepPower, _KKSteepTiling, _KKSteepBumpTiling,
    ///  _KKSteepTexStart, _KKSteepTexEnd   the steep texture
    ///
    /// Per renderer (SetTerrainProperties): the terrain color at the renderer (SampleTerrain, the PQS vertex color: once
    /// per renderer, not per frame) with the material's saturation, contrast and tint applied as the stock vertex shader
    /// does, two of the planet's low/mid/high layers chosen by the altitude value there, and the planet frame offsets of
    /// KK's third and fourth texture (a float position on a planet is too imprecise for texture coordinates: the offsets
    /// are computed here in double precision, reduced to their fractional part).
    ///
    /// With Scatterer installed the haze stays off: Scatterer replaces the stock terrain haze with its own atmosphere,
    /// which it also applies to the statics, so a stock-like haze on top of it would be doubled.
    /// </summary>
    internal static partial class KKTerrainShader
    {
        /// <summary>
        /// The PQS shaders scale their world coordinates by this before the tiling
        /// </summary>
        private const double pqsCoordinateScale = 0.00001;

        internal const string terrainShaderName = "KK/Terrain";
        internal const string oldGroundShaderName = "KK/Ground_Multi_NoUV";

        /// <summary>
        /// The shader of KKTerrain
        /// </summary>
        internal static Shader TerrainShader => KKGraphics.GetShader(terrainShaderName);

        /// <summary>
        /// The old ground shader of GrassColor2
        /// </summary>
        internal static Shader OldGroundShader => KKGraphics.GetShader(oldGroundShaderName);

        // globals
        private static readonly int worldToPlanetID = Shader.PropertyToID("_KKWorldToPlanet");
        private static readonly int planetToWorldID = Shader.PropertyToID("_KKPlanetToWorld");
        private static readonly int sunID = Shader.PropertyToID("_KKSunDirection");
        private static readonly int zoomFactorID = Shader.PropertyToID("_KKZoomFactor");
        private static readonly int zoomBlendWidthID = Shader.PropertyToID("_KKZoomBlendWidth");
        private static readonly int zoomRotationID = Shader.PropertyToID("_KKZoomRotation");
        private static readonly int albedoBrightnessID = Shader.PropertyToID("_KKAlbedoBrightness");
        private static readonly int lambertDiffuseID = Shader.PropertyToID("_KKLambertDiffuse");
        private static readonly int rawTriplanarID = Shader.PropertyToID("_KKRawTriplanar");
        private static readonly int specularColorID = Shader.PropertyToID("_KKSpecularColor");
        private static readonly int smoothnessScaleID = Shader.PropertyToID("_KKSmoothnessScale");
        private static readonly int groundSmoothnessID = Shader.PropertyToID("_KKGroundSmoothness");
        private static readonly int ownLayersID = Shader.PropertyToID("_KKOwnLayers");
        private static readonly int aerialEnabledID = Shader.PropertyToID("_KKAerialEnabled");
        private static readonly int densityID = Shader.PropertyToID("_KKGlobalDensity");
        private static readonly int rampID = Shader.PropertyToID("_KKFogColorRamp");
        private static readonly int rampVID = Shader.PropertyToID("_KKFogRampV");
        private static readonly int steepEnabledID = Shader.PropertyToID("_KKSteepEnabled");
        private static readonly int steepTexID = Shader.PropertyToID("_KKSteepTex");
        private static readonly int steepBumpID = Shader.PropertyToID("_KKSteepBumpMap");
        private static readonly int steepPowerID = Shader.PropertyToID("_KKSteepPower");
        private static readonly int steepTilingID = Shader.PropertyToID("_KKSteepTiling");
        private static readonly int steepBumpTilingID = Shader.PropertyToID("_KKSteepBumpTiling");
        private static readonly int steepStartID = Shader.PropertyToID("_KKSteepTexStart");
        private static readonly int steepEndID = Shader.PropertyToID("_KKSteepTexEnd");

        // per renderer
        private static readonly int terrainColorID = Shader.PropertyToID("_KKTerrainColor");
        private static readonly int anchorUpID = Shader.PropertyToID("_KKAnchorUp");
        private static readonly int textureStrengthID = Shader.PropertyToID("_KKTextureStrength");
        private static readonly int powerNearID = Shader.PropertyToID("_KKPowerNear");
        private static readonly int bumpAlphaGreenID = Shader.PropertyToID("_KKBumpAlphaGreen");
        private static readonly int powerFarID = Shader.PropertyToID("_KKPowerFar");
        private static readonly int groundTexStartID = Shader.PropertyToID("_KKGroundTexStart");
        private static readonly int groundTexEndID = Shader.PropertyToID("_KKGroundTexEnd");
        private static readonly int thirdOffsetID = Shader.PropertyToID("_KKThirdOffset");
        private static readonly int fourthOffsetID = Shader.PropertyToID("_KKFourthOffset");

        /// <summary>
        /// Shader properties of one of the two terrain layers (A, B) of KK/Terrain
        /// </summary>
        private class LayerSlot
        {
            internal readonly int tex, bump, weight, tilings;

            internal LayerSlot(string name)
            {
                string prefix = "_KKLayer" + name;
                tex = Shader.PropertyToID(prefix + "Tex");
                bump = Shader.PropertyToID(prefix + "Bump");
                weight = Shader.PropertyToID(prefix + "Weight");
                tilings = Shader.PropertyToID(prefix + "Tilings");
            }
        }
        private static readonly LayerSlot[] layerSlots = new LayerSlot[] { new LayerSlot("A"), new LayerSlot("B") };

        // the low / mid / high layer property names of the stock PQS terrain materials
        private static readonly string[] layerNames = new string[] { "low", "mid", "high" };

        // properties of the stock PQS terrain materials
        private static readonly int pqsFactorID = Shader.PropertyToID("_factor");
        private static readonly int pqsFactorBlendWidthID = Shader.PropertyToID("_factorBlendWidth");
        private static readonly int pqsFactorRotationID = Shader.PropertyToID("_factorRotation");
        private static readonly int pqsAlbedoBrightnessID = Shader.PropertyToID("_albedoBrightness");
        private static readonly int pqsSpecularColorID = Shader.PropertyToID("_specularColor");
        private static readonly int pqsSaturationID = Shader.PropertyToID("_saturation");
        private static readonly int pqsContrastID = Shader.PropertyToID("_contrast");
        private static readonly int pqsTintColorID = Shader.PropertyToID("_tintColor");
        private static readonly int pqsDensityID = Shader.PropertyToID("_globalDensity");
        private static readonly int pqsRampID = Shader.PropertyToID("_fogColorRamp");
        private static readonly int pqsSteepTexID = Shader.PropertyToID("_steepTex");
        private static readonly int pqsSteepBumpID = Shader.PropertyToID("_steepBumpMap");
        private static readonly int pqsSteepPowerID = Shader.PropertyToID("_steepPower");
        private static readonly int pqsSteepStartID = Shader.PropertyToID("_steepTexStart");
        private static readonly int pqsSteepEndID = Shader.PropertyToID("_steepTexEnd");
        private static readonly int pqsSteepNearTilingID = Shader.PropertyToID("_steepNearTiling");
        private static readonly int pqsSteepTilingID = Shader.PropertyToID("_steepTiling");
        private static readonly int pqsSteepBumpTilingID = Shader.PropertyToID("_steepBumpTiling");
        private static readonly int pqsPowerNearID = Shader.PropertyToID("_powerNear");
        private static readonly int pqsPowerFarID = Shader.PropertyToID("_powerFar");
        private static readonly int pqsGroundTexStartID = Shader.PropertyToID("_groundTexStart");
        private static readonly int pqsGroundTexEndID = Shader.PropertyToID("_groundTexEnd");
        private static readonly int pqsLowStartID = Shader.PropertyToID("_lowStart");
        private static readonly int pqsLowEndID = Shader.PropertyToID("_lowEnd");
        private static readonly int pqsHighStartID = Shader.PropertyToID("_highStart");
        private static readonly int pqsHighEndID = Shader.PropertyToID("_highEnd");
        // the texture array shaders of the highest terrain quality ("PQS Triplanar Zoom Rotation Texture Array")
        private static readonly int pqsAtlasTexID = Shader.PropertyToID("_AtlasTex");
        private static readonly int pqsAtlasNormalID = Shader.PropertyToID("_NormalTex");
        private static readonly int pqsAtlasTilingID = Shader.PropertyToID("_AtlasTiling");
        private static readonly int pqsColorLerpID = Shader.PropertyToID("_ColorLerpModifier");

        private static bool? scattererLoaded = null;

        /// <summary>
        /// True when Scatterer is installed (its assembly is named "scatterer")
        /// </summary>
        internal static bool ScattererLoaded
        {
            get
            {
                if (!scattererLoaded.HasValue)
                {
                    scattererLoaded = AssemblyLoader.loadedAssemblies.Any(a => string.Equals(a.name, "scatterer", StringComparison.OrdinalIgnoreCase));
                    if (scattererLoaded.Value)
                    {
                        Log.Normal("Scatterer found: no stock-like haze on the KK ground (Scatterer applies its own)");
                    }
                }
                return scattererLoaded.Value;
            }
        }

        private static CelestialBody lastBody = null;
        private static Material lastMaterial = null;


        /// <summary>
        /// True for the zoom rotation terrain shaders (the higher terrain qualities): they have the _factor zoom
        /// </summary>
        private static bool IsZoomShader(Material surfaceMaterial)
        {
            return surfaceMaterial != null && surfaceMaterial.HasProperty(pqsFactorID);
        }

        /// <summary>
        /// True: the PQS shader applies the material's saturation, contrast and tint to the vertex color
        /// </summary>
        private static bool AdjustsVertexColor(Material surfaceMaterial)
        {
            return surfaceMaterial != null && surfaceMaterial.HasProperty(pqsContrastID) && !surfaceMaterial.shader.name.EndsWith("Extras");
        }


        #region globals

        /// <summary>
        /// Called every frame (KerbalKonstructs.LateUpdate) in the scenes that show statics
        /// </summary>
        internal static void UpdateGlobals(CelestialBody body)
        {
            if (body == null || body.pqsController == null)
            {
                Shader.SetGlobalFloat(aerialEnabledID, 0f);
                Shader.SetGlobalFloat(steepEnabledID, 0f);
                lastBody = null;
                lastMaterial = null;
                return;
            }

            // the planet rotates in world space above the inverse rotation altitude: every frame
            Quaternion planetRotation = body.pqsController.transform.rotation;
            Shader.SetGlobalMatrix(worldToPlanetID, Matrix4x4.Rotate(Quaternion.Inverse(planetRotation)));
            Shader.SetGlobalMatrix(planetToWorldID, Matrix4x4.Rotate(planetRotation));

            CelestialBody sun = Planetarium.fetch != null ? Planetarium.fetch.Sun : null;
            if (sun != null)
            {
                // like KSP's _sunLightDirection (Sun.transform.forward), which the PQS shaders use to read the fog
                // color ramp: the direction the light travels, from the sun to the planet
                Shader.SetGlobalVector(sunID, ((Vector3)(body.position - sun.position)).normalized);
            }

            Material surfaceMaterial = body.pqsController.surfaceMaterial;
            if (body == lastBody && surfaceMaterial == lastMaterial)
            {
                return;
            }
            // a new body, or the terrain shader quality was changed
            lastBody = body;
            lastMaterial = surfaceMaterial;
            bool zoom = IsZoomShader(surfaceMaterial);

            // zoom levels and lighting
            Shader.SetGlobalFloat(zoomFactorID, zoom ? GetFloat(surfaceMaterial, pqsFactorID, 0f) : 0f);
            Shader.SetGlobalFloat(zoomBlendWidthID, GetFloat(surfaceMaterial, pqsFactorBlendWidthID, 0.1f));
            Shader.SetGlobalFloat(zoomRotationID, GetFloat(surfaceMaterial, pqsFactorRotationID, 0f) * Mathf.Deg2Rad);
            Shader.SetGlobalFloat(albedoBrightnessID, zoom ? GetFloat(surfaceMaterial, pqsAlbedoBrightnessID, 1f) : 1f);
            // the zoom and texture array shaders (high, ultra) light with Standard Specular, the others with Lambert
            Shader.SetGlobalFloat(lambertDiffuseID, zoom ? 0f : 1f);
            // the triplanar weights: PQS Main Shader and Optimised (low) take |normal| as it is (the weights add up to
            // more than 1, up to 1.73), the fast blend and zoom shaders |normal|^10 normalized
            string shaderName = surfaceMaterial != null ? surfaceMaterial.shader.name : "";
            Shader.SetGlobalFloat(rawTriplanarID, !zoom && !shaderName.Contains("Fast Blend") ? 1f : 0f);
            bool specular = zoom && surfaceMaterial.HasProperty(pqsSpecularColorID);
            Shader.SetGlobalColor(specularColorID, specular ? surfaceMaterial.GetColor(pqsSpecularColorID) : Color.black);
            Shader.SetGlobalFloat(smoothnessScaleID, specular ? 1f : 0f);
            // the old ground shader's smoothness: the terrain textures' average (their alpha)
            Shader.SetGlobalFloat(groundSmoothnessID, specular ? GroundSmoothness(body, surfaceMaterial) : 0f);

            // aerial perspective
            bool hasHaze = false;
            if (!ScattererLoaded && body.atmosphere && surfaceMaterial != null && surfaceMaterial.HasProperty(pqsRampID)
                && AerialKeywordOn(surfaceMaterial))
            {
                Texture ramp = surfaceMaterial.GetTexture(pqsRampID);
                float density = surfaceMaterial.HasProperty(pqsDensityID) ? surfaceMaterial.GetFloat(pqsDensityID) : Shader.GetGlobalFloat(pqsDensityID);
                if (ramp != null && density != 0f)
                {
                    Shader.SetGlobalTexture(rampID, ramp);
                    // as the PQS shaders use it: fog = 1 - exp(depth * density * heightDensityAtViewer)
                    Shader.SetGlobalFloat(densityID, density);
                    hasHaze = true;
                }
            }
            Shader.SetGlobalFloat(aerialEnabledID, hasHaze ? 1f : 0f);
            // the fog color ramp row: 0.75 in the Optimised shaders, 0.5 in the others
            Shader.SetGlobalFloat(rampVID, !zoom && shaderName.Contains("Optimised") ? 0.75f : 0.5f);

            // steep texture: the zoom rotation shaders map it by world position (like the layers) and don't fade it,
            // the others by the direction from the planet's center times the tiling (per meter: tiling / radius)
            bool hasSteep = false;
            if (surfaceMaterial != null && surfaceMaterial.HasProperty(pqsSteepTexID) && surfaceMaterial.GetTexture(pqsSteepTexID) != null)
            {
                Shader.SetGlobalTexture(steepTexID, surfaceMaterial.GetTexture(pqsSteepTexID));
                Shader.SetGlobalTexture(steepBumpID, GetBumpMap(surfaceMaterial, pqsSteepBumpID));
                Shader.SetGlobalFloat(steepPowerID, GetFloat(surfaceMaterial, pqsSteepPowerID, 1f));
                if (zoom)
                {
                    float steepTiling = GetFloat(surfaceMaterial, pqsSteepTilingID, 100000f);
                    Shader.SetGlobalFloat(steepTilingID, (float)(steepTiling * pqsCoordinateScale));
                    Shader.SetGlobalFloat(steepBumpTilingID, (float)(GetFloat(surfaceMaterial, pqsSteepBumpTilingID, steepTiling) * pqsCoordinateScale));
                    Shader.SetGlobalFloat(steepStartID, 1e9f);
                    Shader.SetGlobalFloat(steepEndID, 2e9f);
                }
                else
                {
                    float steepTiling = GetFloat(surfaceMaterial, pqsSteepNearTilingID, GetFloat(surfaceMaterial, pqsSteepTilingID, 1f));
                    Shader.SetGlobalFloat(steepTilingID, (float)(steepTiling / body.Radius));
                    Shader.SetGlobalFloat(steepBumpTilingID, (float)(steepTiling / body.Radius));
                    Shader.SetGlobalFloat(steepStartID, GetFloat(surfaceMaterial, pqsSteepStartID, 20000f));
                    Shader.SetGlobalFloat(steepEndID, GetFloat(surfaceMaterial, pqsSteepEndID, 30000f));
                }
                hasSteep = true;
            }
            Shader.SetGlobalFloat(steepEnabledID, hasSteep ? 1f : 0f);

            Log.Normal("KK terrain shader on " + body.name + " (" + (surfaceMaterial != null ? surfaceMaterial.shader.name : "no PQS material") +
                "): " + (zoom ? "zoom rotation" : "near tiling") + ", haze " + (hasHaze ? "on" : "off") + ", steep texture " + (hasSteep ? "on" : "off"));
        }

        #endregion


        #region per renderer

        /// <summary>
        /// The terrain color as the stock PQS vertex shaders adjust the PQS vertex color:
        /// contrast * (lerp(gray, color, saturation) - tint) + tint, with tint = _tintColor.rgb * _tintColor.a.
        /// All PQS main shaders do it (the zoom rotation ones, PQS Main Shader, Optimised, Fast Blend, read from their
        /// GLSL in KSP 1.12), except "PQS Main - Extras", which uses the vertex color as it is.
        /// </summary>
        internal static Color AdjustTerrainColor(CelestialBody body, Color color)
        {
            Material surfaceMaterial = (body != null && body.pqsController != null) ? body.pqsController.surfaceMaterial : null;
            if (!AdjustsVertexColor(surfaceMaterial))
            {
                return new Color(color.r, color.g, color.b, 1f);
            }
            float saturation = GetFloat(surfaceMaterial, pqsSaturationID, 1f);
            float contrast = GetFloat(surfaceMaterial, pqsContrastID, 1f);
            Color tintColor = surfaceMaterial.HasProperty(pqsTintColorID) ? surfaceMaterial.GetColor(pqsTintColorID) : Color.clear;
            Vector3 tint = new Vector3(tintColor.r, tintColor.g, tintColor.b) * tintColor.a;
            float gray = 0.299f * color.r + 0.587f * color.g + 0.114f * color.b;
            Vector3 c = new Vector3(gray, gray, gray) + saturation * (new Vector3(color.r, color.g, color.b) - new Vector3(gray, gray, gray));
            c = contrast * (c - tint) + tint;
            return new Color(c.x, c.y, c.z, 1f);
        }


        /// <summary>
        /// Sets the KK/Terrain properties of one renderer's material.
        /// position: planet frame position of the renderer's origin (TryGetPlanetFramePosition);
        /// terrainSample: the PQS vertex color there (SampleTerrain), its alpha chooses the low/mid/high layers;
        /// color: the color the terrain formula uses (the sample, or the color set in the grass editor), before the
        /// adjustment of the zoom rotation shader (AdjustTerrainColor)
        /// </summary>
        internal static void SetTerrainProperties(Material material, CelestialBody body, Vector3d position, Color terrainSample,
            Color color, float thirdTiling, float fourthTiling)
        {
            if (material == null || body == null || body.pqsController == null)
            {
                return;
            }
            double distance = position.magnitude;
            if (distance < 1d)
            {
                return;
            }
            Vector3d up = position / distance;
            material.SetVector(anchorUpID, new Vector4((float)up.x, (float)up.y, (float)up.z, 0f));
            material.SetColor(terrainColorID, AdjustTerrainColor(body, color));
            material.SetVector(thirdOffsetID, Offset(position, thirdTiling));
            material.SetVector(fourthOffsetID, Offset(position, fourthTiling));

            Material surfaceMaterial = body.pqsController.surfaceMaterial;
            if (surfaceMaterial == null)
            {
                return;
            }
            SetNearFar(material, surfaceMaterial);
            // the PQS main shaders read their normal maps' x from alpha and y from green, the texture array shaders like
            // Unity's UnpackNormal (x from red * alpha)
            material.SetFloat(bumpAlphaGreenID, surfaceMaterial.HasProperty(pqsAtlasTexID) ? 0f : 1f);
            if (surfaceMaterial.HasProperty(pqsAtlasTexID))
            {
                SetAtlasLayers(material, body, position, surfaceMaterial);
                return;
            }
            bool zoom = IsZoomShader(surfaceMaterial);
            // the zoom rotation shaders multiply the color by the textures; the others blend by their near / far power P
            // (SetNearFar): C + P * (C * tex - C), tex = P * (the layers' textures by their weights)
            material.SetFloat(textureStrengthID, 1f);

            float[] weights = HeightWeights(surfaceMaterial, terrainSample.a);

            // the two strongest layers (a third one only has weight where the low and high transitions overlap)
            int[] order = new int[] { 0, 1, 2 };
            Array.Sort(order, (a, b) => Math.Abs(weights[b]).CompareTo(Math.Abs(weights[a])));
            for (int slot = 0; slot < 2; slot++)
            {
                SetLayer(material, layerSlots[slot], surfaceMaterial, layerNames[order[slot]], weights[order[slot]], zoom);
            }
        }


        /// <summary>
        /// The low / mid / high layer weights by the altitude value of the vertex color (its alpha), as in the PQS shaders
        /// </summary>
        private static float[] HeightWeights(Material surfaceMaterial, float height)
        {
            float lowBlend = SmoothStep(GetFloat(surfaceMaterial, pqsLowStartID, 0f), GetFloat(surfaceMaterial, pqsLowEndID, 0.3f), height);
            float highBlend = SmoothStep(GetFloat(surfaceMaterial, pqsHighStartID, 0.8f), GetFloat(surfaceMaterial, pqsHighEndID, 1f), height);
            return new float[] { 1f - lowBlend, lowBlend - highBlend, highBlend };
        }

        /// <summary>
        /// The near / far blend of the non-zoom PQS shaders (PQS Main Shader, Fast Blend, Optimised; read from their GLSL):
        /// by the view depth from _groundTexStart to _groundTexEnd (smoothstep) the layers go from their near tilings,
        /// weighted by _powerNear, to their far ones (_lowMultiFactor, _lowBumpFarTiling, ...), weighted by _powerFar. The
        /// sum of both powers is also the strength of the textures. The zoom rotation and texture array shaders have only
        /// the near layers at power 1.
        /// </summary>
        private static void SetNearFar(Material material, Material surfaceMaterial)
        {
            if (IsZoomShader(surfaceMaterial) || surfaceMaterial.HasProperty(pqsAtlasTexID))
            {
                material.SetFloat(powerNearID, 1f);
                material.SetFloat(powerFarID, 0f);
                material.SetFloat(groundTexStartID, 1e9f);
                material.SetFloat(groundTexEndID, 2e9f);
                return;
            }
            float start = GetFloat(surfaceMaterial, pqsGroundTexStartID, 0f);
            float end = GetFloat(surfaceMaterial, pqsGroundTexEndID, 0f);
            material.SetFloat(powerNearID, GetFloat(surfaceMaterial, pqsPowerNearID, 0.5f));
            material.SetFloat(powerFarID, GetFloat(surfaceMaterial, pqsPowerFarID, 0.5f));
            material.SetFloat(groundTexStartID, start);
            // smoothstep needs an end beyond the start
            material.SetFloat(groundTexEndID, Math.Max(end, start + 0.001f));
        }


        /// <summary>
        /// The texture array shaders (highest terrain quality) have no low/mid/high textures: their layers are slices of
        /// _AtlasTex (normal maps: _NormalTex), chosen per terrain quad by PQSMod_TextureAtlas from the planet's texture atlas
        /// map at the vertices' latitude and longitude, with up to four strengths per vertex. The color is
        /// C + _ColorLerpModifier * (C * tex - C), tex = the slices by their strengths; the zoom levels and the tiling
        /// (_AtlasTiling) work like the zoom rotation shader's. The quads use the mod's materials (material1Blend to
        /// material4Blend, by the number of slices), which hold the texture arrays; the PQS surface material has none.
        /// KK/Terrain samples 2D textures: the two strongest slices at the renderer are copied into 2D textures (once per
        /// slice) and drawn as layer A and B.
        /// </summary>
        private static void SetAtlasLayers(Material material, CelestialBody body, Vector3d position, Material surfaceMaterial)
        {
            PQSMod_TextureAtlas atlasMod = AtlasMod(body);
            Material atlasMaterial = AtlasMaterial(atlasMod, surfaceMaterial);
            material.SetFloat(textureStrengthID, GetFloat(atlasMaterial, pqsColorLerpID, 1f));
            Texture2DArray atlas = atlasMaterial.GetTexture(pqsAtlasTexID) as Texture2DArray;
            List<KeyValuePair<int, float>> layers = AtlasLayers(AtlasStrengths(body, atlasMod, position, atlas != null ? atlas.depth : 0));
            for (int slot = 0; slot < layerSlots.Length; slot++)
            {
                SetAtlasSlot(material, layerSlots[slot], atlasMaterial, slot < layers.Count ? layers[slot].Key : -1, slot < layers.Count ? layers[slot].Value : 0f);
            }
        }


        /// <summary>
        /// One of KK/Terrain's layer slots drawn with a texture atlas slice (-1 or a slice that can't be copied: no layer)
        /// </summary>
        private static void SetAtlasSlot(Material material, LayerSlot layerSlot, Material atlasMaterial, int slice, float weight)
        {
            Texture2DArray atlas = atlasMaterial.GetTexture(pqsAtlasTexID) as Texture2DArray;
            Texture2DArray normals = atlasMaterial.HasProperty(pqsAtlasNormalID) ? atlasMaterial.GetTexture(pqsAtlasNormalID) as Texture2DArray : null;
            Texture texture = slice >= 0 ? AtlasSlice(atlas, slice, false) : null;
            if (texture == null)
            {
                material.SetFloat(layerSlot.weight, 0f);
                return;
            }
            float tiling = (float)(GetFloat(atlasMaterial, pqsAtlasTilingID, 100000f) * pqsCoordinateScale);
            Texture bump = normals != null && slice < normals.depth ? AtlasSlice(normals, slice, true) : null;
            material.SetTexture(layerSlot.tex, texture);
            material.SetTexture(layerSlot.bump, bump != null ? bump : FlatNormalMap);
            material.SetFloat(layerSlot.weight, weight);
            material.SetVector(layerSlot.tilings, new Vector4(tiling, tiling, 0f, 0f));
        }


        /// <summary>
        /// The material that holds the texture arrays: one of the texture atlas mod's blend materials (the quads use
        /// them), else the PQS surface material
        /// </summary>
        private static Material AtlasMaterial(PQSMod_TextureAtlas atlasMod, Material surfaceMaterial)
        {
            if (atlasMod != null)
            {
                foreach (Material blendMaterial in new Material[] { atlasMod.material4Blend, atlasMod.material1Blend, atlasMod.material2Blend, atlasMod.material3Blend })
                {
                    if (blendMaterial != null && blendMaterial.HasProperty(pqsAtlasTexID) && blendMaterial.GetTexture(pqsAtlasTexID) != null)
                    {
                        return blendMaterial;
                    }
                }
            }
            return surfaceMaterial;
        }


        private static readonly Dictionary<CelestialBody, PQSMod_TextureAtlas> atlasMods = new Dictionary<CelestialBody, PQSMod_TextureAtlas>();

        private static PQSMod_TextureAtlas AtlasMod(CelestialBody body)
        {
            PQSMod_TextureAtlas atlasMod;
            if (!atlasMods.TryGetValue(body, out atlasMod) || atlasMod == null)
            {
                atlasMod = body.pqsController.GetComponentsInChildren<PQSMod_TextureAtlas>(true).FirstOrDefault();
                atlasMods[body] = atlasMod;
            }
            return atlasMod;
        }

        /// <summary>
        /// The texture atlas slices at a planet frame position with their strengths (adding up to 1), from the planet's
        /// texture atlas map like PQSMod_TextureAtlas.OnQuadBuilt reads it: the map's indices are ten times the slice
        /// (OnQuadBuilt packs index / 10 into the vertices). Slice 0 when the planet has no texture atlas mod.
        /// </summary>
        private static Dictionary<int, float> AtlasStrengths(CelestialBody body, PQSMod_TextureAtlas atlasMod, Vector3d position, int sliceCount)
        {
            Dictionary<int, float> strengths = new Dictionary<int, float>();
            if (sliceCount < 1)
            {
                return strengths;
            }
            if (atlasMod != null && atlasMod.textureAtlasMap != null)
            {
                Vector3d world = body.pqsController.transform.TransformPoint((Vector3)position);
                CBTextureAtlasSO.CBTextureAtlasPoint point = atlasMod.textureAtlasMap.GetCBTextureAtlasPoint(body.GetLatitude(world) * Mathf.Deg2Rad, body.GetLongitude(world) * Mathf.Deg2Rad);
                if (point != null && point.TextureAtlasIndices != null && point.TextureAtlasStrengths != null)
                {
                    for (int i = 0; i < point.TextureAtlasIndices.Count && i < point.TextureAtlasStrengths.Count; i++)
                    {
                        int index = Mathf.FloorToInt(point.TextureAtlasIndices[i] / 10f);
                        if (index < 0 || index >= sliceCount || point.TextureAtlasStrengths[i] <= 0f)
                        {
                            continue;
                        }
                        float strength;
                        strengths.TryGetValue(index, out strength);
                        strengths[index] = strength + point.TextureAtlasStrengths[i];
                    }
                }
            }
            if (strengths.Count == 0)
            {
                strengths[0] = 1f;
                return strengths;
            }
            float total = strengths.Values.Sum();
            foreach (int index in strengths.Keys.ToList())
            {
                strengths[index] /= total;
            }
            return strengths;
        }

        /// <summary>
        /// The two strongest slices (slice index, strength), their strengths scaled to add up to 1
        /// </summary>
        private static List<KeyValuePair<int, float>> AtlasLayers(Dictionary<int, float> strengths)
        {
            List<KeyValuePair<int, float>> layers = strengths.OrderByDescending(pair => pair.Value).Take(2).ToList();
            float total = layers.Sum(pair => pair.Value);
            for (int i = 0; i < layers.Count && total > 0f; i++)
            {
                layers[i] = new KeyValuePair<int, float>(layers[i].Key, layers[i].Value / total);
            }
            return layers;
        }



        private static readonly Dictionary<string, Texture2D> atlasSlices = new Dictionary<string, Texture2D>();

        /// <summary>
        /// One slice of a texture array as a 2D texture with all its mip levels, copied on the GPU (once per slice)
        /// </summary>
        private static Texture2D AtlasSlice(Texture2DArray array, int slice, bool linear)
        {
            if (array == null || slice < 0 || slice >= array.depth || SystemInfo.copyTextureSupport == UnityEngine.Rendering.CopyTextureSupport.None)
            {
                return null;
            }
            string key = array.GetInstanceID() + "/" + slice;
            Texture2D texture;
            if (atlasSlices.TryGetValue(key, out texture) && texture != null)
            {
                return texture;
            }
            try
            {
                texture = new Texture2D(array.width, array.height, array.format, array.mipmapCount, linear);
                texture.name = array.name + "[" + slice + "]";
                texture.wrapMode = TextureWrapMode.Repeat;
                texture.filterMode = array.filterMode;
                texture.anisoLevel = array.anisoLevel;
                for (int mip = 0; mip < array.mipmapCount; mip++)
                {
                    Graphics.CopyTexture(array, slice, mip, texture, 0, mip);
                }
            }
            catch (Exception e)
            {
                Log.UserWarning("Texture atlas slice " + slice + " of " + array.name + " could not be copied: " + e.Message);
                texture = null;
            }
            atlasSlices[key] = texture;
            return texture;
        }


        private static void SetLayer(Material material, LayerSlot slot, Material surfaceMaterial, string layer, float weight, bool zoom)
        {
            Texture texture = GetTexture(surfaceMaterial, "_" + layer + "Tex");
            if (texture == null || Math.Abs(weight) < 0.0001f)
            {
                material.SetFloat(slot.weight, 0f);
                return;
            }
            // the tilings per meter of the world position: zoom rotation shaders _lowTiling / _lowBumpTiling, the others
            // their near tilings, each times the PQS coordinate scale
            double tiling = zoom ? GetFloat(surfaceMaterial, "_" + layer + "Tiling", 100000f)
                : GetFloat(surfaceMaterial, "_" + layer + "NearTiling", 1000f);
            double bumpTiling = zoom ? GetFloat(surfaceMaterial, "_" + layer + "BumpTiling", (float)tiling)
                : GetFloat(surfaceMaterial, "_" + layer + "BumpNearTiling", (float)tiling);
            // the far tilings of the non-zoom shaders (their near / far blend, SetNearFar)
            double farTiling = zoom ? 0d : GetFloat(surfaceMaterial, "_" + layer + "MultiFactor", (float)tiling);
            double farBumpTiling = zoom ? 0d : GetFloat(surfaceMaterial, "_" + layer + "BumpFarTiling", (float)farTiling);

            material.SetTexture(slot.tex, texture);
            material.SetTexture(slot.bump, GetBumpMap(surfaceMaterial, Shader.PropertyToID("_" + layer + "BumpMap")));
            material.SetFloat(slot.weight, weight);
            material.SetVector(slot.tilings, new Vector4((float)(tiling * pqsCoordinateScale), (float)(bumpTiling * pqsCoordinateScale),
                (float)(farTiling * pqsCoordinateScale), (float)(farBumpTiling * pqsCoordinateScale)));
        }

        #endregion


        #region terrain color

        private delegate void VertexBuildHeight(PQS.VertexBuildData data, bool overrideQuadBuildCheck);
        private delegate void VertexBuild(PQS.VertexBuildData data);

        private static readonly Dictionary<PQS, VertexBuildHeight> buildHeight = new Dictionary<PQS, VertexBuildHeight>();
        private static readonly Dictionary<PQS, VertexBuild> build = new Dictionary<PQS, VertexBuild>();

        /// <summary>
        /// The PQS vertex color at a planet frame position, like the PQS builds it for the terrain mesh (the stock terrain
        /// shaders use it as the terrain color, its alpha as altitude value for the low/mid/high textures). Runs the PQS mods
        /// once (PQS.Mod_OnVertexBuildHeight / Mod_OnVertexBuild, as Kopernicus' texture exporter does), without changing
        /// the terrain.
        /// </summary>
        internal static bool TrySampleTerrain(CelestialBody body, Vector3d position, out Color color)
        {
            color = Color.clear;
            PQS pqs = body != null ? body.pqsController : null;
            if (pqs == null || position.magnitude < 1d)
            {
                return false;
            }
            VertexBuildHeight onBuildHeight;
            VertexBuild onBuild;
            if (!GetBuildMethods(pqs, out onBuildHeight, out onBuild))
            {
                return false;
            }

            bool wasBuildingMaps = pqs.isBuildingMaps;
            bool wasFakeBuild = pqs.isFakeBuild;
            try
            {
                // our vertex must not end up in the terrain
                pqs.isBuildingMaps = true;
                pqs.isFakeBuild = true;

                PQS.VertexBuildData data = new PQS.VertexBuildData();
                data.directionFromCenter = position.normalized;
                data.vertHeight = pqs.radius;
                onBuildHeight(data, true);
                onBuild(data);
                color = data.vertColor;
                return true;
            }
            catch (Exception e)
            {
                Log.UserWarning("KK terrain: could not sample the terrain of " + body.name + ": " + e.Message);
                return false;
            }
            finally
            {
                pqs.isBuildingMaps = wasBuildingMaps;
                pqs.isFakeBuild = wasFakeBuild;
            }
        }


        private static bool GetBuildMethods(PQS pqs, out VertexBuildHeight onBuildHeight, out VertexBuild onBuild)
        {
            if (!buildHeight.TryGetValue(pqs, out onBuildHeight) || !build.TryGetValue(pqs, out onBuild))
            {
                onBuildHeight = null;
                onBuild = null;
                try
                {
                    MethodInfo heightMethod = typeof(PQS).GetMethod("Mod_OnVertexBuildHeight", BindingFlags.NonPublic | BindingFlags.Instance);
                    MethodInfo buildMethod = typeof(PQS).GetMethod("Mod_OnVertexBuild", BindingFlags.NonPublic | BindingFlags.Instance);
                    if (heightMethod != null && buildMethod != null)
                    {
                        onBuildHeight = (VertexBuildHeight)Delegate.CreateDelegate(typeof(VertexBuildHeight), pqs, heightMethod);
                        onBuild = (VertexBuild)Delegate.CreateDelegate(typeof(VertexBuild), pqs, buildMethod);
                    }
                }
                catch (Exception e)
                {
                    Log.UserWarning("KK terrain: PQS vertex build methods not found: " + e.Message);
                }
                buildHeight[pqs] = onBuildHeight;
                build[pqs] = onBuild;
            }
            return onBuildHeight != null && onBuild != null;
        }

        #endregion


        #region helpers

        /// <summary>
        /// The position of the transform's origin in the frame of the planet's PQS transform, in double precision.
        /// Walks up the parents: the rotations and scales only touch the small offsets below the top, the large position
        /// of the group center on the planet is added last.
        /// </summary>
        /// <summary>
        /// The average color the planet's PQS shader draws its terrain in at a position (planet frame), near the camera,
        /// before the brightness (_albedoBrightness) and the haze: like KK/Terrain, C + strength * P * (C * tex - C), tex =
        /// the terrain layers' average colors times their weights and P (the near power), C the adjusted terrain color.
        /// The layers, weights and powers come from SetTerrainProperties (every terrain quality). For the old ground
        /// shader's "Surface" grass color: the bare vertex color left out the terrain textures, which darken and tint it.
        /// </summary>
        internal static bool TryGetGroundColor(CelestialBody body, Vector3d position, out Color ground)
        {
            ground = Color.gray;
            Shader shader = TerrainShader;
            Color sample;
            if (shader == null || body == null || body.pqsController == null || !TrySampleTerrain(body, position, out sample))
            {
                return false;
            }
            Material material = new Material(shader);
            try
            {
                SetTerrainProperties(material, body, position, sample, sample, 1f, 1f);
                Color c = material.GetColor(terrainColorID);
                float strength = material.GetFloat(textureStrengthID);
                float power = material.GetFloat(powerNearID);
                Color texture = Color.black;
                float weights = 0f;
                foreach (LayerSlot slot in layerSlots)
                {
                    float weight = material.GetFloat(slot.weight);
                    Texture layer = material.GetTexture(slot.tex);
                    if (Math.Abs(weight) < 0.0001f || layer == null)
                    {
                        continue;
                    }
                    texture += AverageTextureColor(layer) * weight * power;
                    weights += weight;
                }
                if (weights < 0.0001f)
                {
                    // no layers: the terrain color alone
                    ground = new Color(c.r, c.g, c.b, 1f);
                    return true;
                }
                ground = new Color(
                    c.r + strength * power * (c.r * texture.r - c.r),
                    c.g + strength * power * (c.g * texture.g - c.g),
                    c.b + strength * power * (c.b * texture.b - c.b), 1f);
                return true;
            }
            catch (Exception e)
            {
                Log.Normal("Could not get the ground color of " + body.name + ": " + e.Message);
                return false;
            }
            finally
            {
                UnityEngine.Object.Destroy(material);
            }
        }


        /// <summary>
        /// A texture's average color (like GrassColorUtils.GetAverageColor: blitted to 64x64, linear)
        /// </summary>
        private static Color AverageTextureColor(Texture texture)
        {
            RenderTexture target = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Texture2D small = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                small.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                small.Apply();
                return GrassColorUtils.AverageColor(small.GetPixels());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(small);
            }
        }


        internal static bool TryGetPlanetFramePosition(Transform transform, Transform planet, out Vector3d position)
        {
            Vector3d result = Vector3d.zero;
            Transform current = transform;
            while (current != null && current != planet)
            {
                current = StepToParent(current, ref result);
            }
            position = result;
            return current == planet;
        }


        /// <summary>
        /// One step of the walk up: result (in current's local space) into its parent's space. A group's detached anchor
        /// (a root object, GroupCenter.anchor) continues at the group's PQSCity object, a child of the PQS transform: with
        /// the anchor's planet frame position in double, and the PQSCity object's rotation and scale (the anchor's).
        /// </summary>
        internal static Transform StepToParent(Transform current, ref Vector3d result)
        {
            if (current.parent == null && GroupCenter.TryGetDetachedAnchorGroup(current, out GroupCenter group))
            {
                Transform city = group.gameObject.transform;
                Vector3 anchorScaled = Vector3.Scale(city.localScale, (Vector3)result);
                result = (Vector3d)(city.localRotation * anchorScaled) + group.AnchorPlanetPosition();
                return city.parent;
            }
            Vector3 scaled = Vector3.Scale(current.localScale, (Vector3)result);
            result = (Vector3d)(current.localRotation * scaled) + (Vector3d)current.localPosition;
            return current.parent;
        }


        private static Vector4 Offset(Vector3d position, double tiling)
        {
            return new Vector4(Reduce(position.x * tiling), Reduce(position.y * tiling), Reduce(position.z * tiling), 0f);
        }

        private static float Reduce(double value)
        {
            return (float)(value - Math.Floor(value));
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = (edge1 == edge0) ? (x >= edge1 ? 1f : 0f) : Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float GetFloat(Material material, int id, float fallback)
        {
            return (material != null && material.HasProperty(id)) ? material.GetFloat(id) : fallback;
        }

        private static float GetFloat(Material material, string name, float fallback)
        {
            return (material != null && material.HasProperty(name)) ? material.GetFloat(name) : fallback;
        }

        private static readonly Dictionary<string, float> textureBrightness = new Dictionary<string, float>();

        /// <summary>
        /// The grass module's own texture instead of the planet's (KKTerrain.OwnTextures; after SetTerrainProperties and
        /// SetVertexTerrain, which set the planet's layers): layer A with weight 1 / (P * its average brightness), so the
        /// ground keeps the terrain color (C + strength * P * (C * tex * weight * P - C) averages to C) and the texture
        /// only adds its detail and hue. Mapped like the terrain, by the world position, not by the model, and with its
        /// normal map (KKNormalMaps). Its size is relative to the planet's ground texture there (the tilings just set,
        /// which fit the planet's zoom levels): size 2 is twice as large; farSize does the same for the far tiling of
        /// the low and medium terrain shaders (the high and ultra ones have none: their zoom levels grow the texture with
        /// the distance). own false (or no texture) leaves the planet's layers.
        /// </summary>
        internal static void SetOwnLayer(Material material, string textureName, Texture2D texture, float size, float farSize, bool own)
        {
            if (material == null)
            {
                return;
            }
            if (!own || texture == null || string.IsNullOrEmpty(textureName))
            {
                material.SetFloat(ownLayersID, 0f);
                return;
            }
            float brightness;
            if (!textureBrightness.TryGetValue(textureName, out brightness))
            {
                Color average = AverageTextureColor(texture);
                brightness = Mathf.Max(0.05f, 0.299f * average.r + 0.587f * average.g + 0.114f * average.b);
                textureBrightness[textureName] = brightness;
            }
            float power = Mathf.Max(0.05f, material.GetFloat(powerNearID));
            LayerSlot slotA = layerSlots[0];
            // the planet's tilings at the static: of the layer that is set (A is the strongest)
            Vector4 planetTilings = material.GetVector(slotA.tilings);
            if (material.GetFloat(slotA.weight) < 0.0001f || planetTilings.x <= 0f)
            {
                Vector4 tilingsB = material.GetVector(layerSlots[1].tilings);
                planetTilings = tilingsB.x > 0f ? tilingsB : new Vector4(1f, 1f, 0.1f, 0.1f);
            }
            size = Mathf.Max(0.01f, size);
            farSize = Mathf.Max(0.01f, farSize);
            Texture2D normalMap = KKNormalMaps.Get(textureName, texture);
            material.SetTexture(slotA.tex, texture);
            material.SetTexture(slotA.bump, normalMap != null ? (Texture)normalMap : FlatNormalMap);
            material.SetFloat(slotA.weight, 1f / (power * brightness));
            material.SetVector(slotA.tilings, new Vector4(planetTilings.x / size, planetTilings.y / size, planetTilings.z / farSize, planetTilings.w / farSize));
            material.SetFloat(layerSlots[1].weight, 0f);
            material.SetFloat(ownLayersID, 1f);
        }


        private static readonly Dictionary<Material, float> groundSmoothness = new Dictionary<Material, float>();

        /// <summary>
        /// The average smoothness of a planet's terrain textures (the alpha of the low / mid / high textures, or of all
        /// texture atlas slices), once per terrain material: the smoothness of the old ground shader's grass, whose own
        /// textures have none. Each texture is averaged at a small mip level (64 pixels).
        /// </summary>
        private static float GroundSmoothness(CelestialBody body, Material surfaceMaterial)
        {
            float smoothness;
            if (groundSmoothness.TryGetValue(surfaceMaterial, out smoothness))
            {
                return smoothness;
            }
            float sum = 0f;
            int count = 0;
            try
            {
                if (surfaceMaterial.HasProperty(pqsAtlasTexID))
                {
                    Material atlasMaterial = AtlasMaterial(AtlasMod(body), surfaceMaterial);
                    Texture2DArray atlas = atlasMaterial != null ? atlasMaterial.GetTexture(pqsAtlasTexID) as Texture2DArray : null;
                    for (int slice = 0; atlas != null && slice < atlas.depth; slice++)
                    {
                        Texture2D small = SmallSlice(atlas, slice);
                        if (small != null)
                        {
                            sum += AverageTextureColor(small).a;
                            count++;
                            UnityEngine.Object.Destroy(small);
                        }
                    }
                }
                else
                {
                    foreach (string layer in layerNames)
                    {
                        Texture texture = GetTexture(surfaceMaterial, "_" + layer + "Tex");
                        if (texture != null)
                        {
                            sum += AverageTextureColor(texture).a;
                            count++;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Normal("Could not get the terrain smoothness of " + body.name + ": " + e.Message);
            }
            smoothness = count > 0 ? Mathf.Clamp01(sum / count) : 0f;
            groundSmoothness[surfaceMaterial] = smoothness;
            Log.Normal("Terrain smoothness of " + body.name + ": " + smoothness.ToString("F3") + " (" + count + " textures)");
            return smoothness;
        }


        /// <summary>
        /// A small mip level (about 64 pixels) of a texture array slice, copied on the GPU; null if it can't be copied
        /// </summary>
        private static Texture2D SmallSlice(Texture2DArray array, int slice)
        {
            if (SystemInfo.copyTextureSupport == UnityEngine.Rendering.CopyTextureSupport.None)
            {
                return null;
            }
            int mip = 0;
            while (mip < array.mipmapCount - 1 && (array.width >> mip) > 64)
            {
                mip++;
            }
            int width = Math.Max(1, array.width >> mip);
            int height = Math.Max(1, array.height >> mip);
            Texture2D texture = new Texture2D(width, height, array.format, false, false);
            Graphics.CopyTexture(array, slice, mip, texture, 0, 0);
            return texture;
        }


        private static Texture GetTexture(Material material, string name)
        {
            return (material != null && material.HasProperty(name)) ? material.GetTexture(name) : null;
        }

        private static Texture GetBumpMap(Material material, int id)
        {
            Texture bump = (material != null && material.HasProperty(id)) ? material.GetTexture(id) : null;
            return bump != null ? bump : FlatNormalMap;
        }

        /// <summary>
        /// The PQS shaders have AERIAL_ON / AERIAL_OFF variants, chosen by the material's keywords
        /// </summary>
        private static bool AerialKeywordOn(Material material)
        {
            return material.IsKeywordEnabled("AERIAL_ON") || !material.IsKeywordEnabled("AERIAL_OFF");
        }

        private static Texture2D flatNormalMap = null;

        /// <summary>
        /// A flat normal map, for planets without a bump map
        /// </summary>
        private static Texture2D FlatNormalMap
        {
            get
            {
                if (flatNormalMap == null)
                {
                    flatNormalMap = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
                    flatNormalMap.name = "KKFlatNormalMap";
                    // flat for both ways of reading: x from r * a (UnpackNormal) or from a (the PQS main shaders), y from g
                    flatNormalMap.SetPixels32(new Color32[] { new Color32(255, 128, 255, 128) });
                    flatNormalMap.Apply(false, true);
                }
                return flatNormalMap;
            }
        }

        #endregion
    }
}
