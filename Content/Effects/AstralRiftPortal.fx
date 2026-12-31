// ULTIMATE Lunatic Cultist Astrolabe Dimensional Portal Shader (Eidolon Riftscythe — Tier 6).
// Deep cosmic eclipse void core with twinkling stars, rotating antique-gold astrolabe dial ring,
// counter-rotating astral cyan runic ticks, and swirling indigo-violet event horizon.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uOpen01;        // 0..1 portal open / collapse progress
float uIntensity;     // 0..1 glow boost
float uSeed;

float3 uVoidMidnight;
float3 uAstralViolet;
float3 uCyanConstell;
float3 uCultistGold;
float3 uStarlightRim;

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

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06 + float2(15.3, 27.9);
    v += 0.30 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06 + float2(39.1, 12.7);
    v += 0.16 * Noise2D(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float open = saturate(uOpen01);
    float op = saturate(uOpacity) * texA * smoothstep(0.0, 0.08, open);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float inten = saturate(uIntensity);
    float2 p = (coords * 2.0 - 1.0) / max(0.18, open);
    float r = length(p);
    if (r >= 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, p.x);
    float swirl = ang + (1.0 - r) * 3.5 - t * 3.1;
    float2 sUv = float2(cos(swirl), sin(swirl)) * (r * 4.6) + float2(uSeed, -t * 1.15);

    float neb = Fbm3(sUv);
    float voidCore = 1.0 - smoothstep(0.28, 0.66, r + (neb - 0.5) * 0.16);

    // Antique-gold segmented astrolabe ring + counter-rotating astral cyan runic ticks!
    float goldRing = exp(-pow((r - 0.64) / 0.032, 2.0)) * (0.55 + 0.45 * smoothstep(-0.1, 0.3, sin(ang * 8.0 + t * 3.5 + uSeed)));
    float runeRing = exp(-pow((r - 0.78) / 0.044, 2.0)) * smoothstep(0.42, 0.84, sin(ang * 16.0 - t * 4.4));
    float outerHalo = exp(-pow((r - 0.66) / 0.145, 2.0)) * (0.52 + 0.48 * neb);

    // Crisp pinpoint stars inside the dark eclipse core
    float2 sCell = floor(sUv * 5.2);
    float2 sLoc = frac(sUv * 5.2) - 0.5;
    float sRand = Hash21(sCell + uSeed);
    float stars = step(0.86, sRand) * exp(-dot(sLoc, sLoc) * 44.0) * voidCore;

    float3 col = lerp(uVoidMidnight, uAstralViolet, saturate(neb * 0.85 * voidCore + outerHalo * 0.85));
    col += uCyanConstell * (runeRing * (0.95 + 0.25 * inten) + outerHalo * 0.45);
    col += uCultistGold * (goldRing * (1.18 + 0.30 * inten));
    col += uStarlightRim * (stars * 1.35 + goldRing * 0.35 + runeRing * 0.25);

    float edgeFade = 1.0 - smoothstep(0.86, 0.99, r);
    float alpha = saturate(max(voidCore * 0.96, max(goldRing * 0.98, max(runeRing * 0.90, outerHalo * 0.78)))) * edgeFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique AstralRiftPortal
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
