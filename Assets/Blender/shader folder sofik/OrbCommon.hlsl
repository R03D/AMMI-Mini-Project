// Shared functions for the Breathing Orb shader (works in Built-in and URP)
#ifndef ORB_COMMON_INCLUDED
#define ORB_COMMON_INCLUDED

float3 OrbHash33(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yxx) * p.zyx);
}

float OrbHash13(float3 p3)
{
    p3 = frac(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return frac((p3.x + p3.y) * p3.z);
}

float OrbNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = OrbHash13(i);
    float n100 = OrbHash13(i + float3(1, 0, 0));
    float n010 = OrbHash13(i + float3(0, 1, 0));
    float n110 = OrbHash13(i + float3(1, 1, 0));
    float n001 = OrbHash13(i + float3(0, 0, 1));
    float n101 = OrbHash13(i + float3(1, 0, 1));
    float n011 = OrbHash13(i + float3(0, 1, 1));
    float n111 = OrbHash13(i + float3(1, 1, 1));
    return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
}

// Animated 3D Voronoi: returns (distance to nearest point, distance to 2nd nearest)
float2 OrbVoronoi(float3 p, float t)
{
    float3 ip = floor(p);
    float3 fp = frac(p);
    float d1 = 8.0;
    float d2 = 8.0;
    [unroll] for (int k = -1; k <= 1; k++)
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float3 g = float3(i, j, k);
        float3 h = OrbHash33(ip + g);
        float3 o = 0.5 + 0.45 * sin(t + 6.2831 * h);
        float3 r = g + o - fp;
        float d = dot(r, r);
        if (d < d1) { d2 = d1; d1 = d; }
        else if (d < d2) { d2 = d; }
    }
    return float2(sqrt(d1), sqrt(d2));
}

// pink-white -> violet -> blue -> indigo
float3 OrbRamp(float v)
{
    float3 c0 = float3(1.00, 0.75, 1.00);
    float3 c1 = float3(0.75, 0.25, 1.00);
    float3 c2 = float3(0.15, 0.30, 1.00);
    float3 c3 = float3(0.07, 0.07, 0.65);
    float3 c4 = float3(0.03, 0.02, 0.22);
    if (v < 0.05) return lerp(c0, c1, v / 0.05);
    if (v < 0.16) return lerp(c1, c2, (v - 0.05) / 0.11);
    if (v < 0.38) return lerp(c2, c3, (v - 0.16) / 0.22);
    return lerp(c3, c4, saturate((v - 0.38) / 0.27));
}

float3 OrbColor(float3 posOS, float3 normalWS, float3 viewDirWS,
                float time, float patternScale, float veinScale,
                float sparkleScale, float rimPower, float glow)
{
    float t = time;

    // position on the unit sphere, so it works on any sphere mesh/size
    float3 p = normalize(posOS) * patternScale;

    // swirl: warp the coordinates so the veins flow
    float3 w = p;
    w += 0.35 * sin(w.yzx * 1.7 + t * 0.9);
    w += 0.18 * sin(w.zxy * 3.1 - t * 1.3);

    // glowing veins
    float2 vor = OrbVoronoi(w, t);
    float edge = vor.y - vor.x;
    float3 col = OrbRamp(edge * veinScale);

    // cloudy brightness variation
    float cloud = OrbNoise(p * 1.6 + t * 0.25);
    col *= lerp(0.4, 1.4, cloud);

    // tiny white sparkles
    float2 sp = OrbVoronoi(normalize(posOS) * sparkleScale, t * 0.6);
    float spark = saturate(1.0 - sp.x / 0.045);
    col += float3(4.0, 3.6, 3.0) * spark * 0.6;

    // rim glow
    float3 n = normalize(normalWS);
    float3 v = normalize(viewDirWS);
    float fres = pow(1.0 - saturate(dot(n, v)), rimPower);
    col += float3(0.35, 0.30, 1.00) * fres;

    return col * glow;
}

#endif
