// NEW Scientific Holographic Emerald-Green Draedon Portal Shader with Hologram Lag (Prism-Halo Chakram v92_1 — Tier 9).
// Smooth emerald-green swirling vortex core, razor anti-aliased telemetry arcs, fine hologram scanlines,
// and stepped hologram-lag horizontal shimmer (uLag01) — ZERO pixelation, ZERO uMode, ZERO pow()!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uOpen01;
float uLag01;         // 0..1 hologram lag shimmer intensity
float uSeed;

float3 uGreenDark;
float3 uGreenMid;
float3 uGreenBright;
float3 uSciCyan;
float3 uHoloWhite;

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
    float open = saturate(uOpen01);
    float lag = saturate(uLag01);

    // Stepped hologram-lag time quantization for authentic sci-fi hologram stutter!
    float tStep = floor(t * 14.0) * 0.071428;
    float tHolo = lerp(t, tStep, 0.45 * lag);

    float2 p = coords * 2.0 - 1.0;
    // Fine horizontal hologram sync-jitter wave
    float jitter = sin(coords.y * 120.0 + tStep * 42.0 + uSeed) * 0.022 * lag;
    p.x += jitter;

    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float a = atan2(p.y, p.x);
    float maxR = lerp(0.22, 0.92, open);

    // Smooth Cartesian emerald energy swirl (ZERO atan2 seam!)
    float sw = (1.0 - saturate(r)) * 3.2 - tHolo * 3.2 + uSeed;
    float sSw, cSw;
    sincos(sw, sSw, cSw);
    float2 wp = float2(p.x * cSw - p.y * sSw, p.x * sSw + p.y * cSw);
    float vn = Fbm3(wp * 3.4 + float2(tHolo * 0.6 + uSeed, -tHolo * 0.5));

    // Crisp anti-aliased scientific telemetry rings
    float dOut = (r - maxR * 0.88) / 0.022;
    float ringOut = exp(-(dOut * dOut));

    float dSeg1 = (r - maxR * 0.72) / 0.016;
    float ringSeg1 = exp(-(dSeg1 * dSeg1)) * smoothstep(-0.15, 0.15, sin(a * 6.0 + tHolo * 4.5 + uSeed));

    float dSeg2 = (r - maxR * 0.50) / 0.014;
    float ringSeg2 = exp(-(dSeg2 * dSeg2)) * smoothstep(-0.10, 0.15, sin(a * 12.0 - tHolo * 5.5 - uSeed));

    float vortex = smoothstep(0.18, 0.80, vn) * (1.0 - smoothstep(maxR * 0.14, maxR * 0.90, r));
    float dCore = r / max(0.05, maxR * 0.26);
    float coreG = exp(-(dCore * dCore));

    // Fine crisp hologram scanlines + subtle lag flicker
    float scan = 0.84 + 0.16 * sin(coords.y * 220.0 - t * 18.0);
    float flicker = 1.0 - 0.16 * lag * smoothstep(0.4, 0.9, sin(tStep * 31.0 + uSeed * 7.0));

    float3 col = lerp(uGreenDark, uGreenMid, saturate(vortex * 1.15));
    col += uGreenBright * (ringOut * 1.18 + ringSeg1 * 1.05 + vortex * 0.48);
    col += uSciCyan * (ringSeg2 * 1.05 + coreG * 0.55);
    col += uHoloWhite * (coreG * 1.25 + (ringOut * ringOut) * 0.72);

    float edgeFade = 1.0 - smoothstep(0.84, 0.99, r);
    float alpha = saturate(max(vortex * 0.76, max(ringOut * 0.96, max(ringSeg1 * 0.88, max(ringSeg2 * 0.82, coreG * 0.92))))) * scan * flicker * open * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramHoloPortal
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
