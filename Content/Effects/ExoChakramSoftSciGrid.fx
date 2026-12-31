// NEW Borderless Soft-Feathered Scientific Green Grid Backdrop Shader (Prism-Halo Chakram v92_7 — PostDrawTiles).
// Drawn STRICTLY BEHIND all entities, projectiles, portals, and laser effects:
// - ZERO hard border: Gaussian radial vignette + progressive edge line blurring so grid melts cleanly into space;
// - Pulsing radial telemetry wave & glowing intersection nodes;
// - Dynamic harmonic vibration / tremor (uTremor01) when Holo-Laser fires or Prism Array surges!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float2 uQuadSize;
float uCellPx;
float uTremor01;
float uPulse01;
float uAlertRed01;
float uSeed;

float3 uTechDark;
float3 uSciGreen;
float3 uExoCyan;
float3 uAlertRed;
float3 uPrismWhite;

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float trem = saturate(uTremor01);
    float pul = saturate(uPulse01);
    float redMode = saturate(uAlertRed01);

    float2 q = coords * 2.0 - 1.0;
    float r = length(q);
    if (r >= 0.992)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Smooth borderless Gaussian falloff — zero visible edge or box outline!
    float softEnv = exp(-(r * r * 2.65)) * (1.0 - smoothstep(0.64, 0.99, r));
    if (softEnv <= 0.003)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 qSize = max(float2(64.0, 64.0), uQuadSize);
    float cell = max(12.0, uCellPx);
    float2 pPx = (coords - 0.5) * qSize;

    // Harmonic tremor & micro-vibration across grid lines (strong during Holo-Laser!)
    float vibX = sin(pPx.y * 0.11 + t * 48.0 + uSeed) * 2.6 * trem + sin(t * 72.0 + uSeed * 2.1) * 1.2 * trem;
    float vibY = cos(pPx.x * 0.11 - t * 44.0 + uSeed) * 2.2 * trem + cos(t * 64.0 - uSeed * 1.7) * 0.9 * trem;
    float2 gCoord = (pPx + float2(vibX, vibY)) / cell;

    float dx = abs(frac(gCoord.x + 0.5) - 0.5);
    float dy = abs(frac(gCoord.y + 0.5) - 0.5);

    // Progressive edge softening: sharp near center, softly blurred toward the outer edges!
    float blurR = smoothstep(0.20, 0.88, r);
    float coreW = lerp(0.042, 0.118, blurR);
    float glowW = lerp(0.145, 0.285, blurR);

    float dLx = dx / coreW;
    float dLy = dy / coreW;
    float dGx = dx / glowW;
    float dGy = dy / glowW;

    float lineX = exp(-(dLx * dLx));
    float lineY = exp(-(dLy * dLy));
    float glowX = exp(-(dGx * dGx));
    float glowY = exp(-(dGy * dGy));

    // Delicate 2x sub-grid near center that vanishes smoothly before the edges
    float sdx = abs(frac(gCoord.x * 2.0 + 0.5) - 0.5) / 0.058;
    float sdy = abs(frac(gCoord.y * 2.0 + 0.5) - 0.5) / 0.058;
    float subGrid = max(exp(-(sdx * sdx)), exp(-(sdy * sdy))) * (1.0 - blurR) * 0.28;

    float majorLine = max(lineX, lineY);
    float majorGlow = max(glowX, glowY);
    float nodeCross = lineX * lineY;

    // Pulsing radial telemetry wave & expanding energy ripple across grid lines
    float pulseWave = 0.5 + 0.5 * sin(r * 10.5 - t * (5.2 + pul * 3.5) + uSeed);
    float dPR = (r - frac(t * (0.48 + pul * 0.22) + uSeed * 0.17) * 0.84) / 0.11;
    float pulseRing = exp(-(dPR * dPR)) * (0.42 + 0.58 * pul);
    float scan = 0.90 + 0.10 * sin(pPx.y * 0.55 - t * 18.0);

    float3 darkCol = lerp(uTechDark, float3(0.13, 0.015, 0.035), redMode);
    float3 priCol = lerp(uSciGreen, uAlertRed, redMode);
    float3 secCol = lerp(uExoCyan, float3(1.0, 0.44, 0.30), redMode);
    float3 hotCol = lerp(uPrismWhite, float3(1.0, 0.86, 0.88), redMode);

    float boost = 0.78 + 0.34 * pulseWave + 0.62 * pulseRing + 0.26 * trem;
    float3 col = darkCol * 0.36;
    col += priCol * (majorLine * 1.15 * boost + majorGlow * 0.42 + subGrid * 0.74 + pulseRing * 0.30);
    col += secCol * (nodeCross * 1.25 + pulseRing * 0.36 * majorLine);
    col += hotCol * (nodeCross * (0.70 + 0.54 * pulseRing) + majorLine * pulseRing * 0.46);

    float alpha = saturate(max(majorLine * 0.84 * boost, max(majorGlow * 0.32, max(subGrid * 0.54, pulseRing * 0.24))) + 0.09) * softEnv * scan * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramSoftSciGrid
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
