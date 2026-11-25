struct ReefNormalVaryings
{
    float4 position : SV_POSITION;
    float3 normal : TEXCOORD0;
};

ReefNormalVaryings ReefNormalVertex(float3 world, float3 localNormal)
{
    ReefNormalVaryings o;
    o.position = TransformWorldToHClip(world);
    o.normal = TransformObjectToWorldNormal(localNormal);
    return o;
}

half4 ReefNormalFragment(ReefNormalVaryings i) : SV_Target
{
    float3 n = normalize(i.normal);
    #if defined(_GBUFFER_NORMALS_OCT)
        return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
    #else
        return half4(n,0);
    #endif
}
