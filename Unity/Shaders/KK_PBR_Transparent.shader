// KK/PBR/Transparent: KK/PBR/Metallic for glass and other see-through materials (domes, windows, visors).
//  - opacity: _MainTex.a * _Color.a; reflections and highlights stay on the glass (premultiplied alpha), so clear glass
//    (low alpha) still shines
//  - _Cull: 2 back faces hidden (default), 0 both sides (seen from inside too, e.g. a dome)
// Drawn after the opaque geometry, without writing depth.
Shader "KK/PBR/Transparent"
{
	Properties
	{
		_MainTex("Color (RGB) Opacity (A)", 2D) = "white" {}
		_Color("Color tint and opacity", Color) = (1,1,1,0.3)
		[NoScaleOffset] _MetallicGlossMap("Metal (R) Smoothness (A)", 2D) = "white" {}
		_Metallic("Metal", Range(0,1)) = 0
		_Smoothness("Smoothness", Range(0,1)) = 0.9
		[NoScaleOffset] _BumpMap("Normal map", 2D) = "bump" {}
		_BumpScale("Normal strength", Float) = 1
		[NoScaleOffset] _EmissionMap("Emission (RGB)", 2D) = "white" {}
		[HDR] _EmissionColor("Emission color", Color) = (0,0,0,1)
		[Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
	}

	SubShader
	{
		Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
		LOD 300
		ZWrite Off
		Cull [_Cull]

		CGPROGRAM
		#pragma surface surf StandardKSP alpha:premul nofog
		#pragma target 3.0

		#include "LightingKSP.cginc"

		sampler2D _MainTex;
		sampler2D _MetallicGlossMap;
		sampler2D _BumpMap;
		sampler2D _EmissionMap;
		half _Metallic;
		half _Smoothness;
		half _BumpScale;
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
			o.Emission = tex2D(_EmissionMap, uv).rgb * _EmissionColor.rgb;
			float4 fog = UnderwaterFog(IN.worldPos, o.Albedo);
			o.Albedo = fog.rgb;
			o.Alpha = color.a * fog.a;
		}
		ENDCG
	}

	Fallback "Transparent/Diffuse"
}
