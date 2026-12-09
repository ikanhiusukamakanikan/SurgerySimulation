Shader "Surgery/DCL Ghost" 
{ 
    Properties 
    {
        // Added [HDR] so you can boost brightness directly in the color picker
        [HDR] _BaseColor("Tint", Color) = (0.05, 0.85, 0.85, 0.25)
        // Added a slider to easily control the bloom intensity
        _GlowIntensity("Glow Intensity", Range(1.0, 10.0)) = 2.5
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
            Blend SrcAlpha OneMinusSrcAlpha 
            ZWrite Off                      
            Cull Off                        
            
            HLSLPROGRAM 
            #pragma vertex Vert 
            #pragma fragment Frag 
            #pragma multi_compile_instancing 
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl" 
            
            CBUFFER_START(UnityPerMaterial) 
                half4 _BaseColor;
                half _GlowIntensity;
            CBUFFER_END 
            
            struct A 
            {
                float4 p : POSITION;
                float3 n : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            }; 
            
            struct V 
            {
                float4 p : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 n : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO 
            }; 
            
            V Vert(A a)
            {
                V v;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);
                
                v.world = TransformObjectToWorld(a.p.xyz);
                v.p = TransformWorldToHClip(v.world);
                v.n = TransformObjectToWorldNormal(a.n);
                return v;
            } 
            
            half4 Frag(V v) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
                
                half rim = pow(1 - abs(dot(normalize(v.n), GetWorldSpaceNormalizeViewDir(v.world))), 2);
                half stripe = step(0.5, frac((v.world.x + v.world.z) * 100));
                
                half alpha = _BaseColor.a * (0.45 + rim + stripe * 0.3);
                
                half3 finalColor = _BaseColor.rgb * _GlowIntensity;
                
                return half4(finalColor, alpha);
            } 
            ENDHLSL 
        } 
    } 
}
