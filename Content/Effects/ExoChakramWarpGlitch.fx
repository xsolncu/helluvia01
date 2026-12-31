// FIXED High-Res RGB-Shifted Holographic Warp & Stop Burst Shader (Prism-Halo Chakram v92_1 — Tier 9).
// Sleek expanding chromatic shock rings + hexagonal tech burst + fine high-res glitch shimmer (ZERO chunky blocks!).
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress01;
float uSeed;

float3 uExoCyan;
float3 uExoEmerald;
float3 uExoGold;
float3 uPrismWhite;

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float prog = saturate(uProgress01);
    float invP = 1.0 - prog;
    float fade = invP * (0.65 + 0.35 * invP);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Smooth fine high-frequency hologram horizontal wave (ZERO blocky columns!)
    float fineTear = sin(coords.y * 165.0 + t * 54.0 + uSeed) * sin(coords.y * 43.0 - t * 36.0);
    float2 pGl = float2(p.x + fineTear * 0.042 * invP, p.y);

    float ringTarget = lerp(0.18, 0.86, 1.0 - invP * invP);
    float rgbOff = lerp(0.075, 0.012, prog);

    float rR = length(pGl - float2(rgbOff, 0.0));
    float rG = length(pGl);
    float rB = length(pGl + float2(rgbOff, 0.0));

    float dR = (rR - ringTarget) / 0.042;
    float dG = (rG - ringTarget) / 0.036;
    float dB = (rB - ringTarget) / 0.042;

    float ringR = exp(-(dR * dR));
    float ringG = exp(-(dG * dG));
    float ringB = exp(-(dB * dB));

    float a = atan2(pGl.y, pGl.x);
    float raySpan = max(0.12, ringTarget * 0.68);
    float rays = smoothstep(0.35, 0.85, sin(a * 6.0 + t * 7.5 + uSeed)) * exp(-((rG / raySpan) * (rG / raySpan)));

    float3 col = float3(ringR * 1.15, ringG * 1.05, ringB * 1.25);
    col += uExoCyan * (rays * 0.72);
    col += uExoEmerald * (ringG * 0.68);
    col += uExoGold * (ringR * 0.72);
    col += uPrismWhite * ((ringR * ringG * ringB) * 0.85 + rays * 0.42);

    float scan = 0.88 + 0.12 * sin(coords.y * 190.0 - t * 24.0);
    float edgeFade = 1.0 - smoothstep(0.84, 0.99, r);
    float alpha = saturate(max(max(ringR, max(ringG, ringB)), rays * 0.72)) * scan * fade * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramWarpGlitch
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
