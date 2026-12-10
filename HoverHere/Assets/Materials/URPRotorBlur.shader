Shader "HoverHere/URPRotorBlur"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 0.03137) // ~8/255

        _SpecColor("Specular Color", Color) = (0.2, 0.2, 0.2, 1)
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5

        // Procedural fallback blur controls (used if _UseInstanceAlphaArray == 0)
        _InstanceCount("Instance Count", Float) = 180
        _BladeCount("Blade Count", Float) = 2
        _RpmOffset("RPM Phase Offset", Float) = 0
        _AlphaAmplitude("Alpha Amplitude", Range(0, 1)) = 0.5
        _AlphaPower("Alpha Power", Range(0.1, 32)) = 4.0
        _CameraAngleAlpha("Camera Angle Alpha", Range(0, 1)) = 1.0
        _FadeDiskAlpha("Fade Disk Alpha", Range(0, 1)) = 1.0
        _BlurTransparency("Blur Transparency", Float) = 1.0
        _SampleOpacityScale("Sample Opacity Scale", Float) = 0.01

        [Toggle] _UseInstanceAlphaArray("Use Per-Instance Alpha Array", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull Mode", Float) = 2 // Back
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            // URP lighting & shadow variants
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _FORWARD_PLUS

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half   instAlpha  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // Max instances per batch (adjust if needed; keep constant buffers well within limits)
            #define MAX_ROTOR_INSTANCES 256

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _SpecColor;
                half   _Smoothness;

                float  _InstanceCount;
                float  _BladeCount;
                float  _RpmOffset;
                float  _AlphaAmplitude;
                float  _AlphaPower;
                float  _CameraAngleAlpha;
                float  _FadeDiskAlpha;
                float  _BlurTransparency;
                float  _SampleOpacityScale;
                float  _UseInstanceAlphaArray;
            CBUFFER_END

            // Uploaded via MaterialPropertyBlock.SetFloatArray("_InstanceAlphas", ...)
            float _InstanceAlphas[MAX_ROTOR_INSTANCES];

            half ComputeProceduralInstanceAlpha(uint instId)
            {
                float count = max(_InstanceCount, 1.0);
                float blades = max(_BladeCount, 1.0);
                float i = (float)instId;

                float wave = pow(abs(sin((i / count) * blades * PI + _RpmOffset)), _AlphaPower);
                float bladeMod = wave * _AlphaAmplitude + (1.0 - _AlphaAmplitude);

                float termAngle = (1.0 - _CameraAngleAlpha) * (10.0 / count);
                float termBlade = abs((2.0 / count)) * bladeMod;

                half alpha = (half)((termAngle + termBlade) * _SampleOpacityScale * _FadeDiskAlpha * _BlurTransparency);
                return saturate(alpha);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                uint instId = 0;
                #ifdef UNITY_INSTANCING_ENABLED
                    instId = unity_InstanceID;
                #endif

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                if (_UseInstanceAlphaArray > 0.5 && instId < MAX_ROTOR_INSTANCES)
                {
                    output.instAlpha = (half)_InstanceAlphas[instId];
                }
                else
                {
                    output.instAlpha = ComputeProceduralInstanceAlpha(instId);
                }

                return output;
            }

            half4 Frag(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = texSample.rgb * _BaseColor.rgb;
                half alpha = saturate(texSample.a * _BaseColor.a * input.instAlpha);

                if (alpha <= 0.0001h)
                    discard;

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                half NdotL = saturate(dot(normalWS, mainLight.direction));
                half3 radiance = mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation * NdotL);

                // Simple Blinn-Phong / specular highlight scaled by smoothness
                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfVec));
                half specPower = exp2(10.0h * _Smoothness + 1.0h);
                half3 specular = _SpecColor.rgb * pow(NdotH, specPower) * mainLight.color * mainLight.shadowAttenuation;

                // Ambient / GI contribution
                half3 ambient = SampleSH(normalWS) * albedo;

                half3 finalColor = ambient + albedo * radiance + specular;
                return half4(finalColor, alpha);
            }
            ENDHLSL
        }
    }
}