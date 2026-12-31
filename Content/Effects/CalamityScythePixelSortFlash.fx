// NEW Full-Screen Two-Stage BLACK+RED -> RED+BLACK + Sharp Pixel-Sort Flash Shader (Calamity Twin Scythes v95 — Skill 3).
// Stage 0 (uInvert01 = 0): pitch-black canvas with sharp crimson-red pixel-sorted bands & diagonal slash rift!
// Stage 1 (uInvert01 = 1): vivid crimson-red canvas with stark pitch-black pixel-sorted streaks & obsidian slash rift!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uFlash01;      // 0..1 flash intensity
float uInvert01;     // 0 = BLACK+RED, 1 = RED+BLACK
float uPixelSort01;  // 0..1 sharp pixel-sort streak intensity
float uAspect;
float uSeed;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float fl = saturate(uFlash01) * texA;
    if (fl <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ps = saturate(uPixelSort01);
    float inv = saturate(uInvert01);
    float tStep = floor(fmod(uTime, 120.0) * 32.0);

    // Sharp vertical + diagonal pixel-sort columns (crisp high-frequency slices!)
    float colFine = floor(coords.x * 240.0);
    float colMed  = floor(coords.x * 78.0);
    float hFine = Hash21(float2(colFine, tStep + uSeed));
    float hMed  = Hash21(float2(colMed, tStep * 0.5 + uSeed + 13.7));
    float hLen  = Hash21(float2(colFine * 0.53, 7.1 + uSeed));

    // Pixel-sorted vertical streak masks starting from diagonal impact threshold
    float diagLine = (coords.x - 0.5) * 0.65 + (coords.y - 0.5);
    float dSlash = abs(diagLine) / (0.045 + 0.03 * fl);
    float slashBand = exp(-(dSlash * dSlash));

    float sortGate = step(0.42, hFine) * ps;
    float ySorted = frac(coords.y + (hLen - 0.35) * 0.38 * ps);
    float sortStreak = sortGate * smoothstep(0.08, 0.24, abs(ySorted - 0.5)) * (0.55 + 0.45 * step(0.50, hMed));

    // Secondary horizontal glitch pixel-sort bars
    float rowId = floor(coords.y * 135.0);
    float hRow = Hash21(float2(rowId, tStep + 29.3 + uSeed));
    float horizStreak = step(0.84, hRow) * ps * (0.65 + 0.35 * sin(coords.x * 18.0 + hRow * 24.0));

    float2 centered = (coords - 0.5) * 2.0;
    centered.x *= max(0.5, uAspect) * 0.58;
    float radMask = smoothstep(0.18, 1.35, length(centered));

    // Combine graphic silhouette mask: center slash + sharp pixel-sort ribbons!
    float accentMask = saturate(slashBand * 1.15 + sortStreak * 0.92 + horizStreak * 0.85);
    float hardMask = smoothstep(0.28, 0.62, accentMask);

    float3 starkBlack = float3(0.015, 0.002, 0.004);
    float3 starkRed   = float3(0.96, 0.05, 0.11);
    float3 hotAccent  = float3(1.00, 0.24, 0.22);

    // Stage 0 = BLACK background + RED pixel-sorted slash/streaks
    // Stage 1 = RED background + BLACK pixel-sorted slash/streaks!
    float3 bgCol = lerp(starkBlack, starkRed, inv);
    float3 fgCol = lerp(lerp(starkRed, hotAccent, slashBand * 0.65), starkBlack, inv);

    float3 finalRgb = lerp(bgCol, fgCol, hardMask);
    // Crisp high-contrast edge vignette
    finalRgb = lerp(finalRgb, starkBlack, radMask * 0.18 * (1.0 - inv));

    float outAlpha = saturate(fl * (0.78 + 0.18 * hardMask));
    return float4(saturate(finalRgb) * outAlpha, outAlpha);
}

technique CalamityScythePixelSortFlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
