// UPGRADED Greener Tactical Holographic Scan Matrix + Red Alert Lock-On (Prism-Halo Chakram v92_4 — Tier 9).
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uAlertGold01;
float uAlertRed01;
float uLag01;
float uSeed;

float3 uTechDark;
float3 uSciGreen;
float3 uExoCyan;
float3 uExoGold;
float3 uAlertRed;
float3 uPrismWhite;

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float alertG = saturate(uAlertGold01);
    float alertR = saturate(uAlertRed01);
    float lag = saturate(uLag01);

    float tStep = floor(t * 14.0) * 0.071428;
    float tHolo = lerp(t, tStep, 0.45 * lag);

    float2 p = coords * 2.0 - 1.0;
    p.x += sin(coords.y * 130.0 + tStep * 40.0 + uSeed) * 0.018 * lag;

    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float a = atan2(p.y, p.x);

    float octD = max(max(abs(p.x), abs(p.y)), (abs(p.x) + abs(p.y)) * 0.70710678);
    float octMask = 1.0 - smoothstep(0.84, 0.91, octD);
    float dOct = (octD - 0.85) / 0.018;
    float octRim = exp(-(dOct * dOct));

    float gx = abs(frac(p.x * 7.0 + 0.5) - 0.5) * 2.0;
    float gy = abs(frac(p.y * 7.0 + 0.5) - 0.5) * 2.0;
    float microGrid = max(smoothstep(0.88, 0.97, gx), smoothstep(0.88, 0.97, gy)) * octMask;

    float axX = exp(-((p.x / 0.010) * (p.x / 0.010)));
    float axY = exp(-((p.y / 0.010) * (p.y / 0.010)));
    float axisCross = max(axX, axY) * octMask * smoothstep(0.14, 0.22, r);

    float sweepD = frac((a - tHolo * 2.8 + uSeed) * 0.159154943);
    float radarWedge = smoothstep(0.0, 0.018, sweepD) * smoothstep(0.28, 0.02, sweepD) * (1.0 - smoothstep(0.76, 0.86, r));
    float dSweep = min(sweepD, 1.0 - sweepD) / 0.012;
    float radarLine = exp(-(dSweep * dSweep)) * (1.0 - smoothstep(0.80, 0.86, r));

    float dIn = (r - 0.54) / 0.014;
    float ringIn = exp(-(dIn * dIn)) * smoothstep(-0.15, 0.15, sin(a * 8.0 - tHolo * 4.0 + uSeed));
    float dCore = (r - 0.24) / 0.012;
    float ringCore = exp(-(dCore * dCore));

    float diagAng = abs(sin(a * 2.0));
    float dBrk = (r - 0.72) / 0.020;
    float brackets = exp(-(dBrk * dBrk)) * smoothstep(0.76, 0.88, diagAng);

    float3 primaryHue = lerp(lerp(uSciGreen, uExoGold, alertG), uAlertRed, alertR);
    float3 accentHue = lerp(lerp(uExoCyan, uSciGreen, alertG), float3(1.0, 0.45, 0.35), alertR);
    float3 brkHue = lerp(uExoGold, uAlertRed, alertR);
    float3 darkHue = lerp(uTechDark, float3(0.12, 0.01, 0.03), alertR);

    float3 col = darkHue * (0.28 * octMask);
    col += primaryHue * (microGrid * 0.55 + radarWedge * 0.46 + octRim * 1.20 + ringIn * 0.98);
    col += accentHue * (axisCross * 0.58 + radarLine * 1.25 + ringCore * 1.10);
    col += brkHue * (brackets * 1.32);
    col += uPrismWhite * ((octRim * octRim) * 0.65 + (brackets * brackets) * 0.68 + radarLine * 0.68);

    float scan = 0.88 + 0.12 * sin(coords.y * 200.0 - t * 22.0);
    float flicker = 1.0 - 0.14 * lag * smoothstep(0.45, 0.92, sin(tStep * 29.0 + uSeed * 5.0));
    float edgeFade = 1.0 - smoothstep(0.88, 0.99, octD);

    float baseA = octMask * (0.14 + 0.42 * microGrid + 0.36 * radarWedge);
    float alpha = saturate(max(baseA, max(octRim * 0.96, max(brackets * 0.98, max(ringIn * 0.90, radarLine * 0.95))))) * scan * flicker * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramSciGrid
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
