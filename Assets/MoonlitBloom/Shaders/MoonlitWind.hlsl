#ifndef MOONLIT_WIND_INCLUDED
#define MOONLIT_WIND_INCLUDED
// xy: actual horizontal velocity. Motion: integrated phase, X/Z travel, travelled distance.
float4 _MoonlitWind;
float4 _MoonlitWindMotion;
float MoonlitWindSpeed() { return length(_MoonlitWind.xy); }
float2 MoonlitWindDirection()
{
    float speed = MoonlitWindSpeed();
    return speed > .0001 ? _MoonlitWind.xy / speed : float2(1,0);
}
float MoonlitWindStrength()
{
    float speed = MoonlitWindSpeed();
    // Match the original 8 m/s look while retaining a visible response through 20 m/s.
    return 1.5 * speed / (speed + 4.0);
}
#endif
