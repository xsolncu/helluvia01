// Swirling Solar Dragonfire & Phoenix Sun Aura Shader (Auric Phoenix Lance v91 — Tier 9).
// Continuous Cartesian galaxy-flame swirl (ZERO atan2 seam!) for blade heat aura, Flarenado core & counter-charge!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCrimsonBias;
float uCoreGlow;
float uSeed;

float3 uCharVoid;
float3 uMoltenCrimson;
float3 uDragonFlame;
float3 uAuricGold;
float3 uSolarCore;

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

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06 + float2(15.3, 27.9);
    v += 0.30 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06 + float2(39.1, 12.7);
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
    float crim = saturate(uCrimsonBias);
    float coreBoost = saturate(uCoreGlow);
    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float sw = (1.0 - saturate(r)) * 3.6 - t * 2.8 + uSeed;
    float sSw, cSw;
    sincos(sw, sSw, cSw);
    float2 wp = float2(p.x * cSw - p.y * sSw, p.x * sSw + p.y * cSw);

    float n1 = Fbm3(wp * 3.0 + float2(t * 0.55 + uSeed, -t * 0.80));
    float n2 = Fbm3(wp * 5.6 + float2(n1 * 2.0 - t * 1.05, -n1 * 1.8 + uSeed));
    float radMask = 1.0 - smoothstep(0.16, 0.92 + (n1 - 0.5) * 0.28, r);
    float wisp = smoothstep(0.20, 0.78, n1 * 0.52 + n2 * 0.48) * radMask;

    float dCore = r / 0.24;
    float core = exp(-(dCore * dCore)) * coreBoost;

    float3 priHue = lerp(uAuricGold, uDragonFlame, crim);
    float3 secHue = lerp(uDragonFlame, uAuricGold, crim);

    float3 col = lerp(uCharVoid, uMoltenCrimson, saturate(0.42 + 0.84 * n1));
    col += priHue * (wisp * 1.18 + core * 0.82);
    col += secHue * ((wisp * wisp) * 0.86);
    col += uSolarCore * (core * 1.48 + (wisp * wisp * wisp) * 0.48);

    float edgeFade = 1.0 - smoothstep(0.78, 0.99, r);
    float alpha = saturate(max(wisp * 0.88, core * 0.96)) * edgeFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique YharonSolarAura
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
