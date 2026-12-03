// Shared map sampling for the temporary access and exposure materials.
// Uniform switches retain the map paths in builds without runtime-only variants.
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);

half3 DclSurfaceNormal(half3 normalWS,half4 tangentWS,float2 uv)
{
    normalWS=normalize(normalWS);
    if(_UseNormalMap>.5)
    {
        half3 tangent=normalize(tangentWS.xyz);
        half3 bitangent=cross(normalWS,tangent)*tangentWS.w;
        half3 normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv),_BumpScale);
        normalWS=normalize(TransformTangentToWorld(normalTS,half3x3(tangent,bitangent,normalWS)));
    }
    return normalWS;
}
void DclSurfaceParameters(float2 uv,out half metallic,out half smoothness,out half occlusion)
{
    metallic=_Metallic;smoothness=_Smoothness;occlusion=1;
    if(_UseMetallicGlossMap>.5)
    {
        half4 packed=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,uv);
        metallic=packed.r;smoothness=packed.a*_Smoothness;
    }
    if(_UseOcclusionMap>.5)
        occlusion=lerp(1,SAMPLE_TEXTURE2D(_OcclusionMap,sampler_OcclusionMap,uv).g,_OcclusionStrength);
}
