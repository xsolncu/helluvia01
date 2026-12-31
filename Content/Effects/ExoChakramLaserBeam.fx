// UPGRADED Greener Volumetric Draedon Tech Laser + Red Alert Mode (Prism-Halo Chakram v92_4 — Tier 9).
// Cylindrical 3D depth shading, dual spiraling plasma strands, subtle space refraction,
// vivid cyber-green default palette, and smooth crimson-red shift via uAlertRed01!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCharge01;
float uAlertRed01;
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
    float chg = saturate(uCharge01);
    float redMode = saturate(uAlertRed01);

    float rawDy = (coords.y - 0.5) * 2.0;
    float warpWave = sin(coords.x * 34.0 - t * 24.0 + uSeed) * cos(coords.x * 13.0 + t * 14.0);
    float dy = rawDy + warpWave * 0.022 * smoothstep(0.18, 0.85, abs(rawDy));
    float ay = abs(dy);
    if (ay >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float lenEnv = smoothstep(0.0, 0.032, coords.x) * (1.0 - smoothstep(0.92, 1.0, coords.x));
    if (lenEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float cylR = clamp(ay / max(0.12, 0.68 * chg), 0.0, 1.0);
    float cylDepth = sqrt(max(0.0, 1.0 - cylR * cylR));

    float dCore = ay / max(0.04, 0.14 * chg);
    float coreL = exp(-(dCore * dCore));
    float dMid = ay / max(0.08, 0.38 * chg);
    float midL = exp(-(dMid * dMid));
    float tubeMask = 1.0 - smoothstep(0.58 * chg, 0.82 * chg, ay);

    float hSin1 = sin(coords.x * 26.0 - t * 22.0 + uSeed) * 0.34 * chg;
    float hSin2 = sin(coords.x * 26.0 - t * 22.0 + 3.14159 + uSeed) * 0.34 * chg;
    float dHel1 = (dy - hSin1) / (0.048 * chg);
    float dHel2 = (dy - hSin2) / (0.048 * chg);
    float helix1 = exp(-(dHel1 * dHel1)) * (0.55 + 0.45 * cos(coords.x * 26.0 - t * 22.0 + uSeed));
    float helix2 = exp(-(dHel2 * dHel2)) * (0.55 + 0.45 * cos(coords.x * 26.0 - t * 22.0 + 3.14159 + uSeed));

    float dRail = (ay - 0.62 * chg) / 0.036;
    float railTop = exp(-(dRail * dRail));
    float dRailG = (ay - 0.68 * chg) / 0.030;
    float railGold = exp(-(dRailG * dRailG));

    float refractBand = smoothstep(0.56 * chg, 0.72 * chg, ay) * (1.0 - smoothstep(0.76 * chg, 0.98, ay));
    float refractRipple = (0.5 + 0.5 * sin(coords.x * 52.0 - t * 28.0 + ay * 18.0)) * refractBand;

    float lu = coords.x * 16.0 - t * 18.0 + uSeed;
    float chevD = abs(frac(lu + ay * 1.35) - 0.5) * 2.0;
    float chevL = smoothstep(0.82, 0.96, chevD) * tubeMask * smoothstep(0.14, 0.28, ay);
    float ringL = smoothstep(0.88, 0.98, abs(frac(lu * 0.5) - 0.5) * 2.0) * tubeMask;
    float waveL = 0.88 + 0.12 * sin(coords.x * 48.0 - t * 36.0);

    float3 priCol = lerp(uSciGreen, uAlertRed, redMode);
    float3 secCol = lerp(uExoCyan, float3(1.0, 0.42, 0.30), redMode);
    float3 railCol = lerp(uExoGold, float3(1.0, 0.25, 0.38), redMode);
    float3 darkCol = lerp(uTechDark, float3(0.12, 0.01, 0.03), redMode);
    float3 hotCol = lerp(uPrismWhite, float3(1.0, 0.86, 0.88), redMode);

    float3 col = darkCol * (0.32 * tubeMask);
    col += priCol * (midL * 1.04 * cylDepth + helix1 * 1.15 + chevL * 1.02 + railTop * 1.12 + refractRipple * 0.42);
    col += secCol * (midL * 0.56 * cylDepth + helix2 * 0.95 + ringL * 0.92 + railTop * 0.65 + refractRipple * 0.30);
    col += railCol * (railGold * 0.92 + chevL * 0.30 + (helix1 * helix2) * 0.82);
    col += hotCol * (coreL * 1.65 * waveL + (helix1 + helix2) * 0.45 + (railTop * railTop) * 0.55);

    float edgeFade = 1.0 - smoothstep(0.86, 0.995, ay);
    float alpha = saturate(max(coreL, max(midL * (0.68 + 0.28 * cylDepth), max(max(helix1, helix2) * 0.90, max(railTop * 0.96, max(railGold * 0.76, max((chevL + ringL) * 0.74, refractRipple * 0.34))))))) * lenEnv * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramLaserBeam
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
