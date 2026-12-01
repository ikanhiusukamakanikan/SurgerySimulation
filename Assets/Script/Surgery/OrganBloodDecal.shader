Shader "Surgery/Organ Blood Splatter"
{
    Properties
    {
        [NoScaleOffset] _MaskTex("Grayscale splatter (white = blood)",2D)="white"{}
        _BaseColor("Blood tint and opacity",Color)=(0.23,0.004,0.009,0.88)
        _Smoothness("Wet stain smoothness",Range(0,1))=0.93
        _WetCoat("Wet surface coat",Range(0,1))=0.6
        _StainOpacity("Remaining blood staining",Range(0,1))=1
        _DclTissueVisibility("Anatomy exposure visibility",Range(0,1))=1
        _BlackLevel("Mask black threshold",Range(0,0.2))=0.035
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30" }
        Pass
        {
            Name "OrganBloodDecal"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1,-1
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #define _CLEARCOAT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MaskTex);SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness,_BlackLevel,_WetCoat,_StainOpacity,_DclTissueVisibility;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                float2 uv:TEXCOORD0;
                half4 color:COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half fog:TEXCOORD3;
                half4 color:COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position=GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS=position.positionCS;output.positionWS=position.positionWS;
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);output.uv=input.uv;output.color=input.color;
                output.fog=ComputeFogFactor(position.positionCS.z);return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // The supplied black/white image is read as a mask, irrespective of its PNG alpha.
                half mask=SAMPLE_TEXTURE2D(_MaskTex,sampler_MaskTex,input.uv).r;
                half coverage=saturate((mask-_BlackLevel)/max(0.001h,1-_BlackLevel));
                half alpha=coverage*input.color.a*_BaseColor.a*_StainOpacity*_DclTissueVisibility;clip(alpha-0.012h);
                half3 normal=normalize(input.normalWS);
                InputData lighting=(InputData)0;
                lighting.positionWS=input.positionWS;lighting.positionCS=input.positionCS;
                lighting.normalWS=normal;lighting.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord=TransformWorldToShadowCoord(input.positionWS);lighting.bakedGI=SampleSH(normal);
                lighting.vertexLighting=VertexLighting(input.positionWS,normal);
                lighting.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);lighting.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=_BaseColor.rgb*input.color.rgb;
                surface.smoothness=saturate(_Smoothness-0.1h*(1-coverage*input.color.a));surface.occlusion=1;
                surface.clearCoatMask=_WetCoat*coverage;surface.clearCoatSmoothness=0.97h;
                surface.normalTS=half3(0,0,1);surface.alpha=1;
                half4 result=UniversalFragmentPBR(lighting,surface);
                result.rgb=MixFog(result.rgb,input.fog);result.a=alpha;return result;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
