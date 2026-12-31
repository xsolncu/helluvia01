// NEW Volumetric 2.5D/3D Medical Scanner Cone Shader for XS-03m Mini-Apollo Drone (Prism-Halo Chakram v92_8 — Tier 9).
// Projects a softly feathered emerald-mint diagnostic beam from the drone's optical eye onto the player,
// with dual traveling telemetry scan bars, fine horizontal scanlines, and a crisp optical lens flare!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uHealPulse01;
float uSeed;

float3 uTechDark;
float3 uSciGreen;
float3 uExoCyan;
float3 uPrismWhite;

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float pulse = saturate(uHealPulse01);

    float u = coords.x; // 0 = Apollo eye lens -> 1 = wide 2.5D scan cone over player
    float ay = abs((coords.y - 0.5) * 2.0);

    float halfCone = lerp(0.08, 0.90, u);
    float inCone = 1.0 - smoothstep(halfCone - 0.14, halfCone + 0.04, ay);
    if (inCone <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float dEdge = (ay - (halfCone - 0.04)) / 0.042;
    float coneEdge = exp(-(dEdge * dEdge)) * smoothstep(0.02, 0.14, u);

    // Dual traveling diagnostic scan bars sweeping from Apollo eye down onto the player!
    float dBar1 = (u - frac(t * 0.92 + uSeed * 0.13)) / 0.065;
    float scanBar1 = exp(-(dBar1 * dBar1)) * inCone;
    float dBar2 = (u - frac(t * 0.92 + 0.5 + uSeed * 0.13)) / 0.055;
    float scanBar2 = exp(-(dBar2 * dBar2)) * inCone * 0.68;

    float scanLines = (0.72 + 0.28 * sin(u * 58.0 - t * 24.0)) * inCone;
    float dLensU = u / 0.14;
    float dLensY = ay / 0.22;
    float lensFlare = exp(-(dLensU * dLensU)) * exp(-(dLensY * dLensY));

    float lenFade = smoothstep(0.0, 0.04, u) * (1.0 - smoothstep(0.84, 1.0, u));
    float pBoost = 1.0 + 0.42 * pulse;

    float3 col = uTechDark * 0.20;
    col += uSciGreen * (inCone * 0.46 * scanLines + coneEdge * 1.12 * pBoost + scanBar1 * 1.08 * pBoost + scanBar2 * 0.82);
    col += uExoCyan * (coneEdge * 0.48 + scanBar1 * 0.54 + lensFlare * 0.85);
    col += uPrismWhite * (lensFlare * (1.35 + 0.35 * pulse) + scanBar1 * (0.46 + 0.35 * pulse) + (coneEdge * coneEdge) * 0.45);

    float alpha = saturate(max(inCone * 0.34 * scanLines, max(coneEdge * 0.84, max(scanBar1 * 0.84, max(scanBar2 * 0.64, lensFlare * 0.94))))) * lenFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramApolloScan
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
