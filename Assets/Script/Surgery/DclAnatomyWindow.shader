Shader "Surgery/DCL Anatomy Window"
{
    Properties
    {
        _BaseMap("Surface",2D)="white"{} _BaseColor("Tint",Color)=(1,1,1,1)
        _BumpMap("Normal",2D)="bump"{} _BumpScale("Normal scale",Float)=1
        _MetallicGlossMap("Metallic / Smoothness",2D)="white"{}
        _OcclusionMap("Occlusion",2D)="white"{} _OcclusionStrength("Occlusion strength",Range(0,1))=1
        _Smoothness("Smoothness",Range(0,1))=.4 _Metallic("Metallic",Range(0,1))=0
        [HideInInspector] _UseNormalMap("Use normal map",Float)=0
        [HideInInspector] _UseMetallicGlossMap("Use packed map",Float)=0
        [HideInInspector] _UseOcclusionMap("Use occlusion",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma target 3.0
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;float4 _BaseMap_ST;half _Smoothness,_Metallic,_BumpScale,_OcclusionStrength;
                half _UseNormalMap,_UseMetallicGlossMap,_UseOcclusionMap;
            CBUFFER_END
            #include "DclSurfaceMaps.hlsl"
            float4x4 _DclWorldToLocal;float4 _DclWindow;
            struct A { float4 positionOS:POSITION;float3 normalOS:NORMAL;float4 tangentOS:TANGENT;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normal:TEXCOORD1;float2 uv:TEXCOORD2;half3 vertexLight:TEXCOORD3;half4 tangentWS:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A input)
            {
                V output;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS=TransformObjectToWorld(input.positionOS.xyz);output.positionCS=TransformWorldToHClip(output.positionWS);
                output.normal=TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS=half4(TransformObjectToWorldDir(input.tangentOS.xyz),input.tangentOS.w*GetOddNegativeScale());
                output.uv=TRANSFORM_TEX(input.uv,_BaseMap);output.vertexLight=VertexLighting(output.positionWS,output.normal);return output;
            }
            half4 Frag(V input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 p=mul(_DclWorldToLocal,float4(input.positionWS,1)).xyz;
                if(abs(p.x)<_DclWindow.x-0.0004&&abs(p.z)<_DclWindow.y-0.0004&&p.y>_DclWindow.z&&p.y<_DclWindow.w)clip(-1);
                half3 normal=DclSurfaceNormal(input.normal,input.tangentWS,input.uv);
                half3 color=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb*_BaseColor.rgb;
                SurfaceData surface=(SurfaceData)0;surface.albedo=color;surface.alpha=1;surface.smoothness=_Smoothness;surface.normalTS=half3(0,0,1);surface.occlusion=1;
                DclSurfaceParameters(input.uv,surface.metallic,surface.smoothness,surface.occlusion);
                InputData data=(InputData)0;data.positionWS=input.positionWS;data.normalWS=normal;data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.positionWS);data.shadowCoord=TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI=max(SampleSH(normal),half3(0.04,0.04,0.04));data.vertexLighting=input.vertexLight;data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);data.shadowMask=half4(1,1,1,1);
                return UniversalFragmentPBR(data,surface);
            }
            ENDHLSL
        }
    }
}
