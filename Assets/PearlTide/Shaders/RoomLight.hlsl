#ifndef CORAL_BAY_ROOM_LIGHT
#define CORAL_BAY_ROOM_LIGHT
TEXTURE3D(_BayRoomLight);
SAMPLER(sampler_BayRoomLight);
float4 _BayRoomOrigin, _BayRoomScale;

half3 RoomIndirect(float3 world, half3 normal, half3 ambient)
{
    float3 probe = (world - _BayRoomOrigin.xyz) / max(.001, _BayRoomOrigin.w) + normal * 1.08 + .5;
    float3 uv = probe * _BayRoomScale.xyz;
    [branch] if (_BayRoomScale.w < .5 || any(uv <= 0) || any(uv >= 1)) return ambient;
    half4 field = SAMPLE_TEXTURE3D_LOD(_BayRoomLight,sampler_BayRoomLight,uv,0);
    float3 margin = min(uv,1-uv)/_BayRoomScale.xyz;
    half fade = saturate(min(margin.x,min(margin.y,margin.z))-.5);

    // Open spaces retain the scene ambient. Enclosure can only attenuate it.
    half access=smoothstep(.18h,.50h,field.a);
    half gray=dot(ambient,half3(.2126h,.7152h,.0722h));
    half3 indirect=lerp(gray.xxx,ambient,access)*lerp(.46h,1.0h,smoothstep(.08h,.50h,field.a));

    // Only placed lamps contribute additional light.
    half day=smoothstep(.025h,.16h,SampleSH(half3(0,1,0)).g);
    half3 lamps=field.rgb*lerp(1.0h,.22h,day*smoothstep(.14h,.54h,field.a));
    lamps*=lerp(.74h,1.0h,saturate(-normal.y));
    return lerp(ambient,indirect+lamps,fade);
}
#endif
