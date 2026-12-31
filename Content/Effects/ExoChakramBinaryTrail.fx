// UPGRADED Seamless Multi-Leg Green Checkered 010101101 Binary Trail (Prism-Halo Chakram v92_4 — Tier 9).
// Uses continuous uPhaseU + per-leg uTaperStart/End + uFadeStart/End so ricochet legs join cleanly
// with ZERO stretching, ZERO corner-cutting, and ZERO visual lag!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCellsU;       // exact cell count along this leg (lenPx / 15.0)
float uPhaseU;       // continuous cell offset along polyline (prevents stretching & lag!)
float uTaperStart;   // half-width at u=0 (0.28..0.92)
float uTaperEnd;     // half-width at u=1 (0.28..0.92)
float uFadeStart;    // opacity at u=0 (0..1)
float uFadeEnd;      // opacity at u=1 (0..1)
float uSeed;

float3 uTechDark;
float3 uSciGreen;
float3 uExoCyan;
float3 uPrismWhite;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float u = coords.x;
    float v = coords.y;

    float ay = abs((v - 0.5) * 2.0);
    float halfW = lerp(clamp(uTaperStart, 0.24, 0.94), clamp(uTaperEnd, 0.24, 0.94), u);
    float inStrip = 1.0 - smoothstep(halfW - 0.14, halfW + 0.04, ay);
    if (inStrip <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float dRail = (ay - (halfW - 0.06)) / 0.048;
    float rail = exp(-(dRail * dRail));

    // World-locked cell coordinates (uPhaseU + u * uCellsU): ZERO stretching or jumping on ricochet!
    float cols = max(1.0, uCellsU);
    float cu = uPhaseU + u * cols - t * 4.2 + uSeed;
    float cv = v * 3.0;
    float ix = floor(cu);
    float iy = floor(cv);
    float fx = frac(cu) - 0.5;
    float fy = frac(cv) - 0.5;

    float checker = frac((ix + iy) * 0.5) * 2.0;
    float cellBorder = max(smoothstep(0.42, 0.49, abs(fx)), smoothstep(0.42, 0.49, abs(fy)));

    // Rapid characterOffset-style bit flipping along the ribbon!
    float bit = step(0.48, Hash21(float2(ix, iy + floor(t * 9.0) * 0.17 + 7.3 + uSeed)));

    // Crisp SDF for glyph '0'
    float d0Out = max(abs(fx) - 0.24, abs(fy) - 0.32);
    float d0In  = max(abs(fx) - 0.12, abs(fy) - 0.20);
    float glyph0 = (1.0 - smoothstep(-0.02, 0.03, d0Out)) * smoothstep(-0.02, 0.03, d0In);

    // Crisp SDF for glyph '1'
    float bar1   = 1.0 - smoothstep(-0.02, 0.03, max(abs(fx) - 0.075, abs(fy) - 0.32));
    float base1  = 1.0 - smoothstep(-0.02, 0.03, max(abs(fx) - 0.18, abs(fy - 0.27) - 0.05));
    float serif1 = 1.0 - smoothstep(-0.02, 0.03, max(abs(fx + 0.09) - 0.09, abs(fy + 0.24) - 0.05));
    float glyph1 = max(bar1, max(base1, serif1));

    float glyph = lerp(glyph0, glyph1, bit) * inStrip * smoothstep(0.06, 0.20, halfW - ay);
    float legFade = lerp(saturate(uFadeStart), saturate(uFadeEnd), u);
    // Tiny soft endcap so consecutive segments blend cleanly without seams
    float capFade = smoothstep(0.0, 0.03, u) * (1.0 - smoothstep(0.97, 1.0, u));

    float3 col = lerp(uTechDark, uSciGreen * 0.48, checker) * inStrip;
    col += uSciGreen * (cellBorder * 0.60 * inStrip + glyph * 1.24 + rail * 1.18);
    col += uExoCyan * (glyph * 0.32 + rail * 0.48);
    col += uPrismWhite * (glyph * 0.72 + (rail * rail) * 0.72);

    float alpha = saturate(max(inStrip * (0.28 + 0.24 * checker + 0.38 * cellBorder), max(glyph * 0.96, rail * 0.94))) * legFade * capFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramBinaryTrail
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
