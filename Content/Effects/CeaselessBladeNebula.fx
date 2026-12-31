// Compact Swirling Cosmic Blade Nebula Mist Shader (Ceaseless Maw V2 — Tier 8).
// Soft irregular swirling midnight-blue & velvety burgundy-wine nebula wisps with rose-magenta
// plasma glow and twinkling icy-cyan micro-stars hugging the scythe blade during swings & hits!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uIntensity;     // 0..1 boosts magenta swirl & star brilliance on hits/heavy swings
float uSeed;

float3 uAbyssBlack;
float3 uDeepBlue;
float3 uDeepWine;
float3 uBurgundyGlow;
float3 uHotMagenta;
float3 uStarCyan;
float3 uEventWhite;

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
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float inten = saturate(uIntensity);
    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, p.x);
    float sw = ang + r * 2.6 - t * 2.8 + uSeed;
    float sSw, cSw;
    sincos(sw, sSw, cSw);
    float2 wp = p + float2(cSw, sSw) * 0.14;

    float n1 = Fbm3(wp * 2.8 + float2(t * 0.9 + uSeed, -t * 0.7));
    float n2 = Fbm3(wp * 5.2 + float2(n1 * 2.0 - t * 1.4, -n1 * 1.8 + uSeed));

    float radMask = 1.0 - smoothstep(0.20, 0.94 + (n1 - 0.5) * 0.32, r);
    float wisp = smoothstep(0.24, 0.78, n1 * 0.52 + n2 * 0.48) * radMask;
    float burg = smoothstep(0.32, 0.70, n2 * 0.65 + (1.0 - n1) * 0.35);

    // Sparkling icy-cyan micro-stars suspended inside the blade nebula!
    float2 g = p * 5.2 + float2(t * 0.18 + uSeed, -t * 0.14);
    float2 cell = floor(g);
    float2 loc = frac(g) - 0.5;
    float hs = Hash21(cell + float2(3.7 + uSeed, 9.1));
    float st = step(0.72, hs) * exp(-dot(loc, loc) * 32.0) * radMask * (0.65 + 0.35 * sin(t * 9.0 + hs * 30.0));

    float3 colBlue = lerp(uAbyssBlack, uDeepBlue, saturate(0.45 + 0.85 * n1));
    float3 colBurg = lerp(uDeepWine, uBurgundyGlow, saturate(n2 * 1.15));
    float3 col = lerp(colBlue, colBurg, burg);
    col += uHotMagenta * ((wisp * wisp) * (0.58 + 0.52 * inten));
    col += uStarCyan * (st * 1.20);
    col += uEventWhite * (st * (1.30 + 0.45 * inten) + (wisp * wisp * wisp) * 0.35 * inten);

    float edgeFade = 1.0 - smoothstep(0.78, 0.99, r);
    float alpha = saturate(max(wisp * (0.64 + 0.18 * inten), st * 0.95)) * edgeFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique CeaselessBladeNebula
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
