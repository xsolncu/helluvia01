// ULTIMATE Incinerating Solar Flame Painterly Crescent Shader (Elysian Sunbreaker — Post-Providence Tier 7).
// Anisotropic brushed solar-fire ribbons, blazing crimson-orange outer rim flames, swept tangential
// fire whips, razor white-hot leading crest, and 4 gleaming 4-point solar flare stars!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uSeed;

float3 uDeepCrimson;
float3 uBlazingRed;
float3 uSolarOrange;
float3 uSolarGold;
float3 uWhiteCore;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float Noise2D(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float Fbm2(float2 p)
{
    float v = 0.62 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.04 + float2(13.7, 24.3);
    v += 0.38 * Noise2D(p);
    return v;
}

float Star4Glint(float2 p, float2 center, float sz, float rot)
{
    float2 d = p - center;
    float s, c;
    sincos(rot, s, c);
    float2 l = float2(d.x * c - d.y * s, d.x * s + d.y * c);
    float2 a = abs(l) / max(0.005, sz);
    float spX = exp(-a.y * 10.5) * exp(-a.x * 1.55);
    float spY = exp(-a.x * 10.5) * exp(-a.y * 1.55);
    float dia = exp(-(a.x + a.y) * 4.2);
    return saturate(max(max(spX, spY), dia));
}

float SweptFlare(float2 p, float2 basePt, float dirAng, float lengthVal, float widthVal, float nWarp)
{
    float2 d = p - basePt;
    float s, c;
    sincos(-dirAng, s, c);
    float lx = d.x * c - d.y * s;
    float ly = d.x * s + d.y * c + (nWarp - 0.5) * 0.045;
    if (lx < -0.04 || lx > lengthVal)
        return 0.0;
    float u = saturate(lx / max(0.01, lengthVal));
    float halfW = widthVal * pow(1.0 - u, 2.1) + 0.0015;
    return exp(-pow(ly / halfW, 2.0)) * smoothstep(-0.04, 0.14, u) * (1.0 - smoothstep(0.50, 1.0, u));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float2 p = coords * 2.0 - 1.0;

    float quadFade = 1.0 - smoothstep(0.84, 0.99, length(p));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 cPos = float2(p.x + 0.14, p.y);
    float r = length(cPos);
    float ang = atan2(cPos.y, cPos.x);
    float absAng = abs(ang);

    // Anisotropic swept solar flame ribbons
    float warpR = (Fbm2(float2(ang * 2.5 - t * 2.0 + uSeed, r * 4.8)) - 0.5) * 0.14;
    float rW = r + warpR;
    float st1 = Fbm2(float2(ang * 2.2 - t * 3.0 + uSeed, rW * 16.5));
    float st2 = Fbm2(float2(ang * 3.6 - t * 4.2 + 7.3 + uSeed, rW * 28.0));
    float brush = smoothstep(0.28, 0.78, st1 * 0.55 + st2 * 0.55);
    float ribbons = pow(saturate(sin(rW * 46.0 + st1 * 5.0 - t * 4.5) * 0.5 + 0.5), 2.1) * smoothstep(0.20, 0.76, st2);

    float angMain = smoothstep(1.64, 0.16, absAng);
    float angTail = smoothstep(2.22, 0.68, absAng);
    float inR = lerp(0.73, 0.34, pow(angMain, 0.85)) + (st1 - 0.5) * 0.14;
    float outR = lerp(0.74, 0.79, pow(angMain, 0.40)) + (st2 - 0.5) * 0.055;
    float bodyMain = smoothstep(inR - 0.04, inR + 0.08, rW) * (1.0 - smoothstep(outR - 0.03, outR + 0.025, rW)) * angTail;

    // Roaring outer & inner flame ribbons licking off the crescent rim!
    float outerFire = smoothstep(0.66, 0.75, rW) * (1.0 - smoothstep(0.84, 0.98, rW)) * smoothstep(2.22, 0.42, absAng);
    float innerFire = smoothstep(0.20, 0.42, rW) * (1.0 - smoothstep(0.66, 0.78, rW)) * smoothstep(2.16, 0.46, absAng);
    float shred = saturate(outerFire * (ribbons * 0.98 + brush * 0.62) + innerFire * ribbons * 0.84);

    // Swept tangential solar fire whips
    float flares = 0.0;
    flares = max(flares, SweptFlare(p, float2(-0.14 + 0.363, -0.633), -2.55, 0.60, 0.034, st1));
    flares = max(flares, SweptFlare(p, float2(-0.14 + 0.681, -0.337), -1.78, 0.54, 0.032, st1));
    flares = max(flares, SweptFlare(p, float2(-0.14 + 0.681,  0.337),  1.78, 0.54, 0.032, st1));
    flares = max(flares, SweptFlare(p, float2(-0.14 + 0.363,  0.633),  2.55, 0.60, 0.034, st1));

    float crestR = lerp(0.71, 0.735, pow(angMain, 0.40)) + (st1 - 0.5) * 0.025;
    float razorCrest = exp(-pow((rW - crestR) / lerp(0.010, 0.026, angMain), 2.0)) * smoothstep(1.66, 0.24, absAng);
    float outerHalo = exp(-pow((rW - 0.70) / 0.22, 2.0)) * smoothstep(2.12, 0.35, absAng) * (0.32 + 0.45 * st1);

    // 4 gleaming 4-point solar stars along the blazing crest!
    float stars = 0.0;
    float a0 = -1.02 + 0.06 * sin(t * 3.8 + uSeed);
    float a1 = -0.36 + 0.06 * sin(t * 3.8 + 2.1 + uSeed);
    float a2 =  0.34 + 0.06 * sin(t * 3.8 + 4.2 + uSeed);
    float a3 =  0.98 + 0.06 * sin(t * 3.8 + 6.3 + uSeed);
    float p0 = 0.80 + 0.20 * sin(t * 8.5 + uSeed);
    float p1 = 0.80 + 0.20 * sin(t * 8.5 + 2.4 + uSeed);
    float p2 = 0.80 + 0.20 * sin(t * 8.5 + 4.8 + uSeed);
    float p3 = 0.80 + 0.20 * sin(t * 8.5 + 7.2 + uSeed);

    stars = max(stars, Star4Glint(p, float2(-0.14 + cos(a0) * 0.73, sin(a0) * 0.73), 0.125 * p0, a0 * 0.25) * p0);
    stars = max(stars, Star4Glint(p, float2(-0.14 + cos(a1) * 0.735, sin(a1) * 0.735), 0.175 * p1, a1 * 0.25) * p1);
    stars = max(stars, Star4Glint(p, float2(-0.14 + cos(a2) * 0.735, sin(a2) * 0.735), 0.155 * p2, a2 * 0.25) * p2);
    stars = max(stars, Star4Glint(p, float2(-0.14 + cos(a3) * 0.73, sin(a3) * 0.73), 0.120 * p3, a3 * 0.25) * p3);

    // Pure blackbody solar fire color ramp (ZERO caramel!)
    float3 col = lerp(uDeepCrimson, uBlazingRed, saturate(brush * 0.95 + outerFire * 0.55));
    col = lerp(col, uSolarOrange, saturate(brush * 0.82 + flares * 0.90 + shred * 0.70));
    col = lerp(col, uSolarGold, saturate(ribbons * 0.85 + razorCrest * 0.70 + flares * 0.55));
    col += uBlazingRed * (outerHalo * 0.55 + shred * 0.42);
    col += uSolarOrange * (razorCrest * 0.85 + flares * 0.60);
    col += uWhiteCore * (razorCrest * razorCrest * 1.40 + stars * 1.65 + flares * flares * 0.55);

    float alpha = saturate(max(
        max(bodyMain * (0.62 + 0.34 * brush), shred * 0.90),
        max(flares * 0.86, max(outerHalo * 0.38, max(razorCrest * 0.98, stars * 0.99)))
    )) * quadFade * op;

    return float4(saturate(col) * alpha, alpha);
}

technique ElysianCrescent3D
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
