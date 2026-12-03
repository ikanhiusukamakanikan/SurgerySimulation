Shader "Surgery/DCL Tissue Fade"
{
    Properties
    {
        _BaseMap("Surface",2D)="white"{}
        _BaseColor("Tint",Color)=(1,1,1,1)
        _Smoothness("Smoothness",Range(0,1))=.4
        _Metallic("Metallic",Range(0,1))=0
        _BumpMap("Normal",2D)="bump"{} _BumpScale("Normal scale",Float)=1
        _MetallicGlossMap("Metallic / Smoothness",2D)="white"{}
        _OcclusionMap("Occlusion",2D)="white"{} _OcclusionStrength("Occlusion strength",Range(0,1))=1
        [HideInInspector] _UseNormalMap("Use normal map",Float)=0
        [HideInInspector] _UseMetallicGlossMap("Use packed map",Float)=0
        [HideInInspector] _UseOcclusionMap("Use occlusion",Float)=0
        _DclTissueVisibility("Exposure visibility",Range(0,1))=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;half4 _BaseColor;half _Smoothness,_Metallic,_DclTissueVisibility;
            half _BumpScale,_OcclusionStrength,_UseNormalMap,_UseMetallicGlossMap,_UseOcclusionMap;
        CBUFFER_END
        #include "DclSurfaceMaps.hlsl"
        void FadeClip(float2 pixel)
        {
            const float thresholds[16]={.5,8.5,2.5,10.5,12.5,4.5,14.5,6.5,3.5,11.5,1.5,9.5,15.5,7.5,13.5,5.5};
            uint2 p=(uint2)pixel&3;clip(_DclTissueVisibility-thresholds[p.y*4+p.x]/16);
        }
        struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;float4 tangentOS:TANGENT;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct V{float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;float2 uv:TEXCOORD2;half3 vertexLight:TEXCOORD3;half4 tangentWS:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO};
        V Vert(A input)
        {V output;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);output.positionWS=TransformObjectToWorld(input.positionOS.xyz);output.positionCS=TransformWorldToHClip(output.positionWS);output.normalWS=TransformObjectToWorldNormal(input.normalOS);output.tangentWS=half4(TransformObjectToWorldDir(input.tangentOS.xyz),input.tangentOS.w*GetOddNegativeScale());output.uv=TRANSFORM_TEX(input.uv,_BaseMap);output.vertexLight=VertexLighting(output.positionWS,output.normalWS);return output;}
        half4 Depth(V input):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);FadeClip(input.positionCS.xy);return 0;}
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 Frag(V input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);FadeClip(input.positionCS.xy);
                SurfaceData surface=(SurfaceData)0;surface.albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb*_BaseColor.rgb;surface.alpha=1;surface.smoothness=_Smoothness;surface.metallic=_Metallic;surface.normalTS=half3(0,0,1);surface.occlusion=1;
                DclSurfaceParameters(input.uv,surface.metallic,surface.smoothness,surface.occlusion);
                InputData data=(InputData)0;data.positionWS=input.positionWS;data.normalWS=DclSurfaceNormal(input.normalWS,input.tangentWS,input.uv);data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.positionWS);data.shadowCoord=TransformWorldToShadowCoord(input.positionWS);data.bakedGI=max(SampleSH(data.normalWS),half3(.04,.04,.04));data.vertexLighting=input.vertexLight;data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);data.shadowMask=half4(1,1,1,1);
                return UniversalFragmentPBR(data,surface);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection,_LightPosition;
            V ShadowVert(A input)
            {
                V output=Vert(input);float3 lightDirection=_LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    lightDirection=normalize(_LightPosition-output.positionWS);
                #endif
                output.positionCS=TransformWorldToHClip(ApplyShadowBias(output.positionWS,output.normalWS,lightDirection));
                #if UNITY_REVERSED_Z
                    output.positionCS.z=min(output.positionCS.z,UNITY_NEAR_CLIP_VALUE);
                #else
                    output.positionCS.z=max(output.positionCS.z,UNITY_NEAR_CLIP_VALUE);
                #endif
                return output;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
