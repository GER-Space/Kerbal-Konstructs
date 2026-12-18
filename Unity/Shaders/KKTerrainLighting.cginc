// The lighting of KK's ground shaders (KK/Terrain, KK/Ground_Multi_NoUV): like the planet's PQS terrain shader,
// set by KK (KKTerrainShader.UpdateGlobals). Surface shaders use it with "#pragma surface surf KKTerrain ...
// exclude_path:prepass" (there is no legacy deferred variant), after LightingKSP.cginc.

#ifndef KK_TERRAIN_LIGHTING_INCLUDED
#define KK_TERRAIN_LIGHTING_INCLUDED

#include "UnityPBSLighting.cginc"

// global: 1 = Lambert diffuse like the PQS main, fast blend and optimised shaders (low and medium quality),
// 0 = Standard Specular like the zoom and texture array shaders (high and ultra)
float _KKLambertDiffuse;

// The low and medium PQS shaders light the terrain with plain Lambert: albedo * (light * N.L + ambient).
// Standard's Disney diffuse brightens grazing views by up to 2.5x when the sun is behind the camera (and darkens
// them against the sun), so there the KK ground looked lighter and flatter than the terrain around it. With
// Lambert the diffuse part is Lambert, the specular part (reflections, highlights) stays Standard's.
inline float4 LightingKKTerrain(SurfaceOutputStandardSpecular s, float3 worldViewDir, UnityGI gi)
{
	UNITY_BRANCH
	if (_KKLambertDiffuse < 0.5)
	{
		return LightingStandardSpecular(s, worldViewDir, gi);
	}
	float3 albedo = s.Albedo;
	s.Albedo = 0;
	float4 c = LightingStandardSpecular(s, worldViewDir, gi);
	float oneMinusReflectivity = 1 - SpecularStrength(s.Specular);
	float nl = saturate(dot(s.Normal, gi.light.dir));
	c.rgb += albedo * oneMinusReflectivity * (gi.light.color * nl + gi.indirect.diffuse);
	return c;
}

inline float4 LightingKKTerrain_Deferred(SurfaceOutputStandardSpecular s, float3 worldViewDir, UnityGI gi,
	out float4 outDiffuseOcclusion, out float4 outSpecSmoothness, out float4 outNormal)
{
	return LightingStandardSpecular_Deferred(s, worldViewDir, gi, outDiffuseOcclusion, outSpecSmoothness, outNormal);
}

inline void LightingKKTerrain_GI(inout SurfaceOutputStandardSpecular s, UnityGIInput gi_input, inout UnityGI gi)
{
	LightingStandardSpecularKSP_GI(s, gi_input, gi);
}

#endif
