// ULTIMATE Incinerating Solar Flame Greataxe Slash Shader (Elysian Sunbreaker — Post-Providence Tier 7).
// Pure blackbody solar fire ramp (Deep Crimson -> Blazing Scarlet -> Molten Solar Orange -> Solar Gold -> White Plasma),
// roaring licking flame tongues erupting along the OUTER RIM of the sweep, and flying incandescent embers!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the axe swing
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.24..6.22)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.22..1.0)
float uSurge;         // 0..1 boosts solar heat & rim flare intensity
float uSeed;

float3 uDeepCrimson;  // Deep incandescent crimson-red outer heat
float3 uBlazingRed;   // Searing orange-red flame tongues
float3 uSolarOrange;  // Molten solar-orange plasma
float3 uSolarGold;    // Blazing solar yellow-gold heart
float3 uWhiteCore;    // Blinding white-yellow solar cutting edge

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

float2 RotOct(float2 p)
{
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06;
}

float Fbm2(float2 p)
{
    float v = 0.62 * Noise2D(p);
    p = RotOct(p) + float2(13.7, 24.3);
    v += 0.38 * Noise2D(p);
    return v;
}

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(39.1, 12.7);
    v += 0.16 * Noise2D(p);
    return v;
}

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float srg = saturate(uSurge);
    float2 p = coords * 2.0 - 1.0;

    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.015 || r <= 0.14)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.24, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.03 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.035, 0.075, arcFrac);
    float headPinch = smoothstep(-0.02, 0.16, arcFrac);
    float tailEnv = smoothstep(1.02, 0.42, safeFrac) * pow(saturate(1.0 - safeFrac * 0.52), 0.88);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // High-energy incinerating solar fire turbulence!
    float uStream = safeFrac * 5.6 + t * 3.4 + uSeed;
    float vRad = r * 8.2;
    float n1 = Fbm3(float2(uStream * 0.90, vRad * 0.78));
    float n2 = Fbm3(float2(uStream * 2.05 + n1 * 2.4, vRad * 1.65 - n1 * 1.8));
    float flameTongues = smoothstep(0.28, 0.78, n2);
    float hotVeins = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0) * 3.2), 2.1);

    // Roaring licking fire flares along the OUTER RIM (огонь по кромке шлейфа!)
    float rimLick = Fbm2(float2(uStream * 2.4, r * 14.0 - t * 5.2));
    float widthPinch = lerp(0.18, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.28, safeFrac));
    float innerR = lerp(0.88, 0.44, widthPinch) + (n1 - 0.5) * 0.20 + (n2 - 0.5) * 0.08;
    float outerR = 0.89 + (rimLick - 0.35) * 0.14;
    float band = smoothstep(innerR - 0.04, innerR + 0.06, r) * (1.0 - smoothstep(outerR - 0.04, outerR + 0.025, r));

    float rimFireBand = smoothstep(0.76, 0.86, r) * (1.0 - smoothstep(0.92 + (rimLick - 0.35) * 0.12, 0.995, r));
    float rimFire = rimFireBand * pow(saturate(rimLick * 1.35 + n2 * 0.45 - 0.25), 1.65) * smoothstep(1.0, 0.15, safeFrac);

    if (band <= 0.002 && rimFire <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float radNorm = saturate((r - innerR) / max(0.06, outerR - innerR));
    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * pow(saturate(1.0 - safeFrac), 0.98);
    float razorRim = exp(-pow((r - 0.865 + (n1 - 0.5) * 0.025) / lerp(0.010, 0.028, widthPinch), 2.0)) * edgeEnv;

    // Sparkling solar embers flung inside the wake
    float2 emberCell = floor(float2(uStream * 6.8, vRad * 6.8));
    float2 emberLoc = frac(float2(uStream * 6.8, vRad * 6.8)) - 0.5;
    float emberRand = Hash21(emberCell + uSeed);
    float embers = step(0.82, emberRand) * exp(-dot(emberLoc, emberLoc) * 38.0) * max(band, rimFireBand);

    // Pure blackbody solar fire color ramp: Deep Crimson -> Blazing Scarlet -> Solar Orange -> Solar Gold -> White Plasma!
    float heat = saturate(radNorm * 0.58 + flameTongues * 0.52 + hotVeins * (0.44 + 0.18 * srg) - safeFrac * 0.24);
    float3 col = lerp(uDeepCrimson, uBlazingRed, smoothstep(0.0, 0.35, heat));
    col = lerp(col, uSolarOrange, smoothstep(0.28, 0.65, heat));
    col = lerp(col, uSolarGold, smoothstep(0.58, 0.92, heat));

    col += uBlazingRed * (rimFire * 0.95);
    col += uSolarOrange * (rimFire * 0.85 + razorRim * 0.65);
    col += uWhiteCore * (razorRim * razorRim * (1.35 + 0.30 * srg) + hotVeins * hotVeins * 0.72 * band + embers * 1.35 + rimFire * rimFire * 0.65);

    float alpha = saturate(max(band * (0.58 + 0.36 * flameTongues), max(rimFire * 0.92, max(razorRim * 0.98, embers * 0.95)))) * arcEnv * op;
    return float4(saturate(col) * alpha, alpha);
}

technique ElysianGreataxeSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
