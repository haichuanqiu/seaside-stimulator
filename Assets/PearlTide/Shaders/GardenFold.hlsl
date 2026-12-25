#ifndef PEARL_GARDEN_FOLD
#define PEARL_GARDEN_FOLD
// Keep the same eye for colour, depth and shadow cameras. Orthographic
// views encode their constant half-height as a negative projection scale.
float4 _PearlGardenEye;
float GardenFold(float4 bounds)
{
    float3 center=TransformObjectToWorld(bounds.xyz);
    float span=abs(bounds.w)*length(TransformObjectToWorldDir(float3(0,1,0),false));
    float zoom=_PearlGardenEye.w;
    float extent=zoom<0 ? -zoom : zoom*distance(center,_PearlGardenEye.xyz);
    float d=extent/max(span,.0001);
    return bounds.w>0 ? smoothstep(5.2,7.6,d) : smoothstep(2.0,4.4,d);
}
#endif
