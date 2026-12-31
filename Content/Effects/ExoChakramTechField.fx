// FIXED High-Res Exo-Prism Holographic Reticle & Smooth RGB Shift Shader (Prism-Halo Chakram v92_1 — Tier 9).
// Sleek anti-aliased concentric telemetry rings, smooth RGB chromatic split during stop/bounce (`uGlitch01`),
// and subtle fine hologram scanlines — ZERO chunky pixelation blocks!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uGlitch01;
float uHovered01;
float uSeed;

float3 uExoCyan;
float3 uExoEmerald;
float3 uExoGold;
float3 uPrismWhite;

float EvalTechRing(float2 p, float t, float seed)
{
    float r = length(p);
    float a = atan2(p.y, p.x);

    float dOut = (r - 0.80) / 0.024;
    float ringOut = exp(-(dOut * dOut));

    float dMid = (r - 0.60) / 0.018;
    float segMid = smoothstep(-0.20, 0.12, sin(a * 6.0 + t * 5.0 + seed));
    float ringMid = exp(-(dMid * dMid)) * segMid;

    float dIn = (r - 0.38) / 0.016;
    float segIn = smoothstep(-0.08, 0.18, sin(a * 12.0 - t * 6.0 - seed));
    float ringIn = exp(-(dIn * dIn)) * segIn;

    float dTick = (r - 0.70) / 0.044;
    float tickMask = smoothstep(0.68, 0.90, sin(a * 18.0 + t * 3.8 + seed));
    float ticks = exp(-(dTick * dTick)) * tickMask;

    float dCore = r / 0.24;
    float core = exp(-(dCore * dCore)) * 0.40;

    return saturate(max(max(ringOut, ringMid), max(ringIn, max(ticks, core))));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float gl = saturate(uGlitch01);
    float hov = saturate(uHovered01);

    float2 p = coords * 2.0 - 1.0;
    float rBase = length(p);
    if (rBase >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Smooth fine high-frequency hologram wave jitter during glitch burst (ZERO chunky blocks!)
    float2 pGl = p;
    if (gl > 0.005)
    {
        float fineWave = sin(coords.y * 140.0 + t * 48.0 + uSeed) * sin(coords.y * 37.0 - t * 32.0);
        pGl.x += fineWave * 0.045 * gl;
    }

    float rgbShift = 0.008 + 0.068 * gl + 0.012 * hov;
    float2 shiftVec = float2(rgbShift, rgbShift * 0.28);

    float vR = EvalTechRing(pGl - shiftVec, t, uSeed);
    float vG = EvalTechRing(pGl, t, uSeed);
    float vB = EvalTechRing(pGl + shiftVec, t, uSeed);

    float a = atan2(pGl.y, pGl.x);
    float scan = 0.88 + 0.12 * sin(coords.y * 180.0 - t * 20.0);
    float pr = 0.5 + 0.5 * sin(a * 3.0 - t * 4.5 + uSeed);

    float3 baseTech = lerp(uExoCyan, uExoEmerald, pr) * vG;
    float3 rgbSplit = float3(vR * 1.15, vG * 0.98, vB * 1.25);
    float3 col = lerp(baseTech, rgbSplit, saturate(0.22 + 0.78 * gl));
    col += uExoGold * (vR * (0.42 + 0.55 * hov));
    col += uPrismWhite * ((vR * vG * vB) * (0.62 + 0.58 * gl + 0.35 * hov));

    float edgeFade = 1.0 - smoothstep(0.84, 0.99, rBase);
    float alpha = saturate(max(vR, max(vG, vB))) * scan * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramTechField
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
