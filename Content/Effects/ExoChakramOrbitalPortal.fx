// NEW Horizontal 2.5D/3D Draedon Orbital Strike Sky Portal Shader (Prism-Halo Chakram v92_8 — Tier 9).
// Counter-rotating iris shutter blades, segmented collimator telemetry rings, 36 degree ticks,
// incandescent central plasma aperture, and smooth crimson-red overdrive via uAlertRed01!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uOpen01;
float uFireSurge01;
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
    float open = saturate(uOpen01);
    float surge = saturate(uFireSurge01);
    float redMode = saturate(uAlertRed01);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float a = atan2(p.y, p.x);
    float maxR = lerp(0.18, 0.92, open);

    // Concentric segmented collimator rings & outer calibration degree ticks
    float dOut = (r - maxR * 0.94) / 0.022;
    float ringOut = exp(-(dOut * dOut));

    float dSeg1 = (r - maxR * 0.78) / 0.018;
    float ringSeg1 = exp(-(dSeg1 * dSeg1)) * smoothstep(-0.18, 0.15, sin(a * 8.0 + t * (4.8 + surge * 4.0) + uSeed));

    float dSeg2 = (r - maxR * 0.61) / 0.016;
    float ringSeg2 = exp(-(dSeg2 * dSeg2)) * smoothstep(-0.12, 0.15, sin(a * 12.0 - t * (6.2 + surge * 4.5) - uSeed));

    float dTicks = (r - maxR * 0.86) / 0.036;
    float ticks = exp(-(dTicks * dTicks)) * smoothstep(0.74, 0.92, abs(cos(a * 18.0 + t * 2.2 + uSeed)));

    // Spiraling mechanical iris shutter blades opening around the plasma core
    float irisBand = smoothstep(maxR * 0.34, maxR * 0.88, r) * (1.0 - smoothstep(maxR * 0.90, maxR * 0.98, r));
    float iris = irisBand * smoothstep(-0.12, 0.36, sin(a * 6.0 - r * 7.5 + t * (4.5 + surge * 3.5) + uSeed));

    // Incandescent orbital plasma aperture core + inner focusing rim
    float coreRad = max(0.06, maxR * (0.38 + surge * 0.12));
    float dCore = r / coreRad;
    float core = exp(-(dCore * dCore));
    float dInRim = (r - coreRad) / 0.020;
    float innerRim = exp(-(dInRim * dInRim));

    float scan = 0.88 + 0.12 * sin(coords.y * 96.0 - t * 22.0);
    float edgeFade = 1.0 - smoothstep(0.86, 0.995, r);

    float3 darkCol = lerp(uTechDark, float3(0.14, 0.015, 0.035), redMode);
    float3 priCol = lerp(uSciGreen, uAlertRed, redMode);
    float3 secCol = lerp(uExoCyan, float3(1.0, 0.44, 0.30), redMode);
    float3 accCol = lerp(uExoGold, float3(1.0, 0.28, 0.42), redMode);
    float3 hotCol = lerp(uPrismWhite, float3(1.0, 0.88, 0.90), redMode);

    float3 col = darkCol * 0.45;
    col += priCol * (ringOut * 1.15 + ringSeg1 * 1.08 + iris * 0.56 + core * (0.94 + surge * 0.45) + ticks * 0.88);
    col += secCol * (ringSeg2 * 1.12 + innerRim * (1.28 + surge * 0.40) + core * 0.55);
    col += accCol * (ticks * 0.68 + (ringOut * ringOut) * 0.48);
    col += hotCol * ((core * core) * (1.35 + surge * 0.55) + innerRim * 0.78 + ringOut * 0.45);

    float alpha = saturate(max(core * 0.94, max(ringOut * 0.96, max(ringSeg1 * 0.88, max(ringSeg2 * 0.84, max(innerRim * 0.95, iris * 0.60)))))) * scan * open * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramOrbitalPortal
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
