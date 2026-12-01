Shader "Surgery/Blood Wet"
{
    Properties
    {
        _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Smoothness("Wet smoothness", Range(0, 1)) = 0.94
        _WetCoat("Wet surface coat", Range(0, 1)) = 0.6
        [Toggle] _SurfaceMark("Surface mark shape", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Toggle] _ZWrite("Depth write", Float) = 1
        _DepthOffset("Depth offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "BloodForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest LEqual
            Offset [_DepthOffset], [_DepthOffset]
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

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness, _WetCoat, _SurfaceMark, _Cull, _ZWrite, _DepthOffset;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color * _BaseColor;
                output.uv = input.uv;
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half coverage = 1;
                half3 normal = normalize(input.normalWS);
                if (_SurfaceMark > 0.5h)
                {
                    float2 p = input.uv * 2 - 1;
                    float angle = atan2(p.y, p.x);
                    float edge = 0.88 + 0.045 * sin(angle*7) + 0.025 * sin(angle*11+1.7);
                    // Opaque cutout avoids large transparent layers in the headset.
                    clip(edge*sqrt(saturate(input.color.a))-length(p));
                    coverage = saturate(1-length(p));
                    // A slight meniscus gives small wet highlights without extra surface geometry.
                    half3 tangent = normalize(cross(abs(normal.y) < 0.9h ? half3(0,1,0) : half3(1,0,0), normal));
                    half3 bitangent = cross(normal, tangent);
                    normal = normalize(normal+(tangent*p.x+bitangent*p.y)*(0.22h*pow(length(p),3)));
                }
                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS; lighting.positionCS = input.positionCS;
                lighting.normalWS = normal; lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS); lighting.bakedGI = SampleSH(normal);
                lighting.vertexLighting = VertexLighting(input.positionWS, normal);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS); lighting.shadowMask = half4(1,1,1,1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = input.color.rgb * lerp(1, 1-coverage*0.15h, _SurfaceMark);
                surface.smoothness = _Smoothness; surface.occlusion = 1;
                surface.normalTS = half3(0,0,1); surface.alpha = 1;
                surface.clearCoatMask = _WetCoat; surface.clearCoatSmoothness = 0.97h;
                half4 result = UniversalFragmentPBR(lighting, surface);
                result.rgb = MixFog(result.rgb, input.fog);
                return result;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
