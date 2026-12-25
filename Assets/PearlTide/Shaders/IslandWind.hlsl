#ifndef CORAL_ISLAND_WIND_INCLUDED
#define CORAL_ISLAND_WIND_INCLUDED
// Global XY is the normalized world X/Z direction. Z/W scale strength and speed.
// Outside a loaded island each shader retains its authored preview values.
float4 _CoralIslandWind;
float4 CoralWind(float2 previewDirection)
{
    return dot(_CoralIslandWind.xy, _CoralIslandWind.xy) > 0.5
        ? _CoralIslandWind : float4(previewDirection, 1, 1);
}
#endif
