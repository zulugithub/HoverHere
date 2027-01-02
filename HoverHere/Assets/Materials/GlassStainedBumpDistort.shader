Shader "Custom/GlassStainedBumpDistort"
{
	Properties
	{
		_BumpAmt("Distortion", Range(0, 128)) = 10
		_MainTex("Tint Color (RGB)", 2D) = "white" {}
		_BumpMap("Normal Map", 2D) = "bump" {}
	}

	SubShader
	{
		// Before all other transparents: the opaque texture does not contain them, drawn later this would erase them (rotor blur)
		Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "RenderType" = "Transparent" }
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha

		Pass
		{
			Name "Forward"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma vertex Vert
			#pragma fragment Frag
			#pragma multi_compile_instancing

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

			TEXTURE2D(_MainTex);
			SAMPLER(sampler_MainTex);
			TEXTURE2D(_BumpMap);
			SAMPLER(sampler_BumpMap);

			CBUFFER_START(UnityPerMaterial)
				float4 _MainTex_ST;
				float4 _BumpMap_ST;
				half _BumpAmt;
			CBUFFER_END

			struct Attributes
			{
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float2 uvMain : TEXCOORD0;
				float2 uvBump : TEXCOORD1;
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings Vert(Attributes input)
			{
				Varyings output;
				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
				output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
				output.uvMain = TRANSFORM_TEX(input.uv, _MainTex);
				output.uvBump = TRANSFORM_TEX(input.uv, _BumpMap);
				return output;
			}

			half4 Frag(Varyings input) : SV_Target
			{
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

				float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
				float t = _Time.y;

				float2 uv1 = input.uvBump + float2(t * 0.15, t * 0.5);
				float2 uv2 = input.uvBump * 1.7 + float2(-t * 0.1, t * 0.3);

				half2 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1)).xy;
				half2 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv2)).xy;

				half2 distortion = (n1 + n2) * 0.5;

				half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uvMain).a;
				float strength = _BumpAmt * alpha;

				screenUV += distortion * strength * _CameraOpaqueTexture_TexelSize.xy;

				// the mask fades the quad out, so its edges don't show the downsampled opaque texture
				return half4(SampleSceneColor(screenUV), alpha);
			}
			ENDHLSL
		}
	}
}
