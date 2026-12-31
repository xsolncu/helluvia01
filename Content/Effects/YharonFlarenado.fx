// ULTIMATE Volumetric Roaring Solar Fire Tornado Shader (Auric Phoenix Lance v91_2 — Tier 9).
// Tall swaying S-curve vortex funnel with 3D cylindrical helical flame ribbons spiraling upward,
// billowing ragged solar flame tongues, incandescent core column, and rising golden cinders.
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uSeed;

float3 uCharVoid;
float3 uCrimson;
float3 uRedFire;
float3 uInfernoOrange;
float3 uSolarGold;
float3 uSunCrest;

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
    p = RotOct(p) + float2(15.3, 27.9);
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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float yUp = 1.0 - coords.y;

    // Organic whipping S-curve sway along height
    float sway = sin(yUp * 5.2 - t * 4.8 + uSeed) * (0.065 + 0.055 * yUp)
               + sin(yUp * 9.0 - t * 6.5 + uSeed * 1.7) * 0.024;
    float cx = (coords.x - 0.5) * 2.0 - sway;

    // Funnel profile: narrow whipping base flaring smoothly into a roaring vortex crown
    float baseW = lerp(0.13, 0.64, 0.42 * yUp + 0.58 * (yUp * yUp));
    float edgeN = Fbm2(float2(coords.x * 4.8 + t * 2.4 + uSeed, yUp * 6.4 - t * 5.4));
    float halfW = baseW * (0.84 + 0.38 * edgeN) + (edgeN - 0.5) * 0.08;

    float nx = cx / max(0.05, halfW);
    float absNx = abs(nx);
    if (absNx >= 1.05)
        return float4(0.0, 0.0, 0.0, 0.0);

    float cylMask = 1.0 - smoothstep(0.58, 1.04, absNx);
    float topFade = 1.0 - smoothstep(0.75 + (edgeN - 0.5) * 0.15, 0.99, yUp);
    float botFade = smoothstep(0.01, 0.12, yUp);
    float vertMask = topFade * botFade;
    if (cylMask * vertMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 3D cylindrical front depth (1 at center, 0 at silhouette edge) + helical rising flame coordinates!
    float cNx = clamp(nx, -0.99, 0.99);
    float cylZ = sqrt(max(0.0, 1.0 - cNx * cNx));
    float helixU = cNx * 2.4 - yUp * 4.8 - t * 4.4 + uSeed;
    float helixV = yUp * 5.6 - t * 5.8;

    float f1 = Fbm3(float2(helixU * 1.15, helixV * 1.15));
    float f2 = Fbm2(float2(helixU * 2.30 + f1 * 2.4, helixV * 2.30 - f1 * 1.8));
    float f3 = Noise2D(float2(helixU * 4.60 - f2 * 1.6, helixV * 4.40 + f1 * 1.9));

    // Rapidly spiraling diagonal flame ribbons wrapping around the funnel
    float b1 = 0.5 + 0.5 * sin((cNx * 2.6 + yUp * 11.5 - t * 9.5 + uSeed) + (f1 - 0.5) * 3.2);
    float b2 = 0.5 + 0.5 * sin((cNx * 1.8 + yUp * 17.0 - t * 12.2 - uSeed) + (f2 - 0.5) * 2.6);
    float ribbon = (b1 * b1) * 0.62 + (b2 * b2) * 0.38;

    float dCore = nx / 0.42;
    float coreCol = exp(-(dCore * dCore)) * (0.65 + 0.35 * f2);

    float heat = saturate(cylZ * 0.42 + ribbon * 0.48 + f2 * 0.34 + coreCol * 0.45 - 0.24) * (0.72 + 0.28 * (1.0 - yUp * 0.35));
    float cinders = smoothstep(0.76, 0.92, f3) * cylMask * vertMask;

    float3 col = lerp(uCharVoid, uCrimson, smoothstep(0.00, 0.24, heat));
    col = lerp(col, uRedFire, smoothstep(0.18, 0.44, heat));
    col = lerp(col, uInfernoOrange, smoothstep(0.38, 0.66, heat));
    col = lerp(col, uSolarGold, smoothstep(0.60, 0.84, heat));
    col = lerp(col, uSunCrest, smoothstep(0.80, 0.98, heat));
    col += uSunCrest * (cinders * 0.78);

    float wispDensity = smoothstep(0.14, 0.68, f1 * 0.42 + f2 * 0.58 + coreCol * 0.52);
    float sideFade = 1.0 - smoothstep(0.88, 0.99, abs((coords.x - 0.5) * 2.0));
    float alpha = saturate(cylMask * vertMask * lerp(0.55, 1.0, wispDensity) * (0.72 + 0.28 * ribbon)) * sideFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique YharonFlarenado
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
