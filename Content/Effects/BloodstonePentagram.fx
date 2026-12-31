// ULTIMATE Imprinted Occult Blood Pentagram Shader (Bloodstone Anathema — Tier 7).
// Razor-sharp glowing 5-pointed inverted occult blood pentagram framed by double runic blood rings,
// pulsing arterial glow, dark coagulated backdrop, and smooth ember-dissolve burn-away fade.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uBurn01;      // 0 = freshly imprinted, 1 = burned away
float uRotation;    // Gentle rotation offset in radians
float uSeed;

float3 uVoidBlack;
float3 uVenousDark;
float3 uArterial;
float3 uWetSpec;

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

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float SegDist(float2 p, float2 a, float2 b)
{
    float2 pa = p - a;
    float2 ba = b - a;
    float h = saturate(dot(pa, ba) / max(0.0001, dot(ba, ba)));
    return length(pa - ba * h);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float burn = saturate(uBurn01);
    float2 p = Rotate2D(coords * 2.0 - 1.0, uRotation);
    float r = length(p);
    if (r >= 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, p.x);

    // 5 exact vertices of inverted occult pentagram on radius 0.72
    float2 v0 = float2( 0.0000,  0.7200);
    float2 v1 = float2(-0.6848,  0.2225);
    float2 v2 = float2(-0.4232, -0.5825);
    float2 v3 = float2( 0.4232, -0.5825);
    float2 v4 = float2( 0.6848,  0.2225);

    float dStar = SegDist(p, v0, v2);
    dStar = min(dStar, SegDist(p, v2, v4));
    dStar = min(dStar, SegDist(p, v4, v1));
    dStar = min(dStar, SegDist(p, v1, v3));
    dStar = min(dStar, SegDist(p, v3, v0));

    float n = Fbm3(p * 6.4 + float2(t * 0.45 + uSeed, -t * 0.55));
    float dissolve = smoothstep(burn * 1.15 - 0.18, burn * 1.15 + 0.12, n);
    if (dissolve <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float starCore = exp(-pow((dStar + (n - 0.5) * 0.012) / 0.022, 2.0));
    float starGlow = exp(-pow(dStar / 0.075, 2.0));
    float innerRing = exp(-pow((r - 0.74 + (n - 0.5) * 0.014) / 0.024, 2.0));
    float outerRing = exp(-pow((r - 0.88 + (n - 0.5) * 0.014) / 0.018, 2.0));
    float runeTicks = exp(-pow((r - 0.81) / 0.036, 2.0)) * smoothstep(0.35, 0.82, sin(ang * 20.0 + t * 2.4));
    float innerFill = (1.0 - smoothstep(0.68, 0.88, r)) * (0.20 + 0.25 * n);

    float linesAll = saturate(max(starCore, max(innerRing, max(outerRing, runeTicks * 0.85))));
    float pulse = 0.88 + 0.12 * sin(t * 8.5 + uSeed);

    float3 col = lerp(uVoidBlack, uVenousDark, saturate(innerFill * 1.45 + starGlow * 0.72));
    col += uArterial * (starGlow * 0.88 + linesAll * 1.20) * pulse;
    col += uWetSpec * (pow(linesAll, 2.2) * 1.05 * pulse);

    float edgeFade = 1.0 - smoothstep(0.90, 0.99, r);
    float alpha = saturate(max(innerFill * 0.52, max(starGlow * 0.72, linesAll * 0.98))) * edgeFade * dissolve * op;
    return float4(saturate(col) * alpha, alpha);
}

technique BloodstonePentagram
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
