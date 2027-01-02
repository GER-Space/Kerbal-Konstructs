// KK/PBR/Metallic: a physically based shader for static models, Unity's Standard (metallic) lighting through KSP's
// lighting includes (stock reflection probe and ambient, the Deferred mod).
//  - color: _MainTex * _Color (rgb)
//  - metal and smoothness: _MetallicGlossMap (R metal, A smoothness) times _Metallic and _Smoothness. Without a map
//    (white) the two values alone: a flat material needs no textures
//  - normal: _BumpMap with _BumpScale
//  - light of its own: _EmissionMap * _EmissionColor (black: none); lit windows and lamps on the same mesh
//  - occlusion: _OcclusionMap (G), with _OcclusionStrength
// Models (.mu) name it directly ("KK/PBR/Metallic"): KK loads its shaders before KSP loads the models, and KSP's
// model reader finds them (KKShaders.FindShader).
Shader "KK/PBR/Metallic"
{
	Properties
	{
		_MainTex("Color (RGB)", 2D) = "white" {}
		_Color("Color tint", Color) = (1,1,1,1)
		[NoScaleOffset] _MetallicGlossMap("Metal (R) Smoothness (A)", 2D) = "white" {}
		_Metallic("Metal", Range(0,1)) = 0
		_Smoothness("Smoothness", Range(0,1)) = 0.5
		[NoScaleOffset] _BumpMap("Normal map", 2D) = "bump" {}
		_BumpScale("Normal strength", Float) = 1
		[NoScaleOffset] _OcclusionMap("Occlusion (G)", 2D) = "white" {}
		_OcclusionStrength("Occlusion strength", Range(0,1)) = 1
		[NoScaleOffset] _EmissionMap("Emission (RGB)", 2D) = "white" {}
		[HDR] _EmissionColor("Emission color", Color) = (0,0,0,1)
	}

	SubShader
	{
		Tags { "RenderType"="Opaque" }
		LOD 300

		// Deferred mod stencil values: 1 parts, 2 terrain, 3 local scenery (statics)
		Stencil
		{
			Ref 3
			Comp Always
			Pass Replace
		}

		CGPROGRAM
		#pragma surface surf StandardKSP fullforwardshadows addshadow nofog
		#pragma target 3.0

		#include "LightingKSP.cginc"

		sampler2D _MainTex;
		sampler2D _MetallicGlossMap;
		sampler2D _BumpMap;
		sampler2D _OcclusionMap;
		sampler2D _EmissionMap;
		half _Metallic;
		half _Smoothness;
		half _BumpScale;
		half _OcclusionStrength;
		half4 _EmissionColor;

		struct Input
		{
			float2 uv_MainTex;
			float3 worldPos;
		};

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			float2 uv = IN.uv_MainTex;
			half4 color = tex2D(_MainTex, uv) * _Color;
			half4 metalGloss = tex2D(_MetallicGlossMap, uv);
			o.Albedo = color.rgb;
			o.Metallic = metalGloss.r * _Metallic;
			o.Smoothness = metalGloss.a * _Smoothness;
			o.Normal = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
			o.Occlusion = lerp(1, tex2D(_OcclusionMap, uv).g, _OcclusionStrength);
			o.Emission = tex2D(_EmissionMap, uv).rgb * _EmissionColor.rgb;
			o.Albedo = UnderwaterFog(IN.worldPos, o.Albedo).rgb;
			o.Alpha = 1;
		}
		ENDCG
	}

	Fallback "Diffuse"
}
