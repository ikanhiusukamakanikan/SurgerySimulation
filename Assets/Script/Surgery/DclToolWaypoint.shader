Shader "Surgery/Tool Waypoint Billboard"
{
    Properties
    {
        [PerRendererData] _MainTex("Arrow",2D)="white" {}
        _BillboardCenter("World center",Vector)=(0,0,0,1)
        _BillboardSize("Size in metres",Vector)=(0.1,0.12,0,0)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay+1000" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane"}
        Pass
        {
            Name "Waypoint Overlay"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BillboardCenter;
                float4 _BillboardSize;
            CBUFFER_END
            struct Attributes {float4 position:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Varyings {float4 position:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                // Offset in eye space so the complete UI quad always faces the viewer.
                float3 centerVS=TransformWorldToView(_BillboardCenter.xyz);
                centerVS.xy+=(input.uv-0.5)*_BillboardSize.xy;
                output.position=mul(UNITY_MATRIX_P,float4(centerVS,1));
                output.uv=input.uv;
                output.color=input.color;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.uv)*input.color;
            }
            ENDHLSL
        }
    }
}
