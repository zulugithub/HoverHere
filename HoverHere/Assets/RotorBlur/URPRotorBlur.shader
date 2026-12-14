Shader "HoverHere/URPRotorBlur"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        [Header(Reflections and Shading)]
        _SpecColor("Specular Color", Color) = (1, 1, 1, 1)
        _SpecIntensity("Specular Intensity", Range(0, 5000)) = 2500.0
        _SpecSharpness("Specular Sharpness", Range(1, 100000)) = 50000
        _Smoothness("Reflection Smoothness", Range(0.05, 2.0)) = 1.0
        _DiffuseStrength("Diffuse Strength", Range(0, 10)) = 5
        _AmbientStrength("Ambient Strength", Range(0, 1)) = 0.4
        _EnvReflectionIntensity("Environment Reflection", Range(0, 0.1)) = 0.00
       // _Alpha("External Rotor Alpha", Range(0, 0.1)) = 0.020
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #define MAX_ROTOR_INSTANCES 1023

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
                //half   instAlpha  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;

                half4  _SpecColor;
                half   _SpecIntensity;
                half   _SpecSharpness;
                half   _Smoothness;
                half   _DiffuseStrength;
                half   _AmbientStrength;
                half   _EnvReflectionIntensity;

               // float  _Alpha; 
              //  float  _InstanceAlphaArray[MAX_ROTOR_INSTANCES];
            CBUFFER_END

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

                return output;
            }

            half4 Frag(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 baseAlbedo = texSample.rgb * _BaseColor.rgb;

                float3 N = normalize(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // // > 0 means the surface normal is pointing toward the camera
                // half facing = saturate(dot(N, V));
                // Optional: completely discard fragments facing away from the camera
                if (dot(N, V) <= 0.0) discard;
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                half NdotL = saturate(dot(N, L));
                half3 diffuse = baseAlbedo * mainLight.color * (NdotL * mainLight.shadowAttenuation * _DiffuseStrength);
                half3 ambient = baseAlbedo * SampleSH(N) * _AmbientStrength;

                float3 H = normalize(L + V);
                half NdotH = saturate(dot(N, H));
                //float exponent = lerp(8.0, 500.0, saturate((_SpecSharpness - 0.05) / 1.95));
                float exponent = max(_SpecSharpness, 1.0);
                half specPower = pow(max(NdotH, 1e-4), exponent);
                half3 directSpec = _SpecColor.rgb * mainLight.color * mainLight.shadowAttenuation
                               * specPower * _SpecIntensity;

                float3 R = reflect(-V, N);
                half perceptualRoughness = 1.0h - saturate(_Smoothness);
                half3 environment = GlossyEnvironmentReflection(R, input.positionWS, perceptualRoughness, 1.0h);
                half3 environmentSpec = environment * _SpecColor.rgb * _EnvReflectionIntensity;

                half3 color = diffuse + ambient + directSpec + environmentSpec;
                //half alpha = saturate(texSample.a * _BaseColor.a * saturate(_Alpha));
                half alpha = saturate(texSample.a * _BaseColor.a);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}