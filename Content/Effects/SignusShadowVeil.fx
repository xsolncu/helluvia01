// Swirling Signus Cosmic Lantern & Shadow Cloak Aura Shader (Eclipse of the Envoy v90 — Tier 8).
// Continuous Cartesian swirl (ZERO atan2 seam!) with obsidian-amethyst shroud, crimson-magenta flames & glowing star core.
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCoreGlow;      // 0.0 = Subtle Shadow Cloak Mist, 1.0 = Blazing Cosmic Lantern Core
float uSeed;

float3 uObsidianVoid;
float3 uAmethystDark;
float3 uSignusCrimson;
float3 uSignusMagenta;
float3 uRoseCore;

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
    float coreBoost = saturate(uCoreGlow);
    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float sw = (1.0 - saturate(r)) * 3.4 - t * 2.4 + uSeed;
    float sSw, cSw;
    sincos(sw, sSw, cSw);
    float2 wp = float2(p.x * cSw - p.y * sSw, p.x * sSw + p.y * cSw);

    float n1 = Fbm3(wp * 3.0 + float2(t * 0.52 + uSeed, -t * 0.72));
    float n2 = Fbm3(wp * 5.6 + float2(n1 * 2.0 - t * 0.95, -n1 * 1.8 + uSeed));
    float radMask = 1.0 - smoothstep(0.16, 0.92 + (n1 - 0.5) * 0.28, r);
    float wisp = smoothstep(0.20, 0.78, n1 * 0.52 + n2 * 0.48) * radMask;

    float dCore = r / 0.24;
    float core = exp(-(dCore * dCore)) * coreBoost;

    float3 col = lerp(uObsidianVoid, uAmethystDark, saturate(0.40 + 0.85 * n1));
    col += uSignusCrimson * (wisp * 1.15 + core * 0.78);
    col += uSignusMagenta * ((wisp * wisp) * 0.88);
    col += uRoseCore * (core * 1.45 + (wisp * wisp * wisp) * 0.45);

    float edgeFade = 1.0 - smoothstep(0.78, 0.99, r);
    float alpha = saturate(max(wisp * 0.88, core * 0.96)) * edgeFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SignusShadowVeil
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
