// NEW Double Hydraulic Shockwave Ring Shader (Exo Pilebunker Gauntlets v94 — Tier 9).
// Supports BOTH outward kinetic shockwaves (uReverse01 = 0) AND reverse shockwaves slamming BACK into
// the player on every punch (uReverse01 = 1), with segmented Draedon pressure ticks & molten gold edges!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress01;  // 0..1 progress
float uReverse01;   // 0 = expand outward, 1 = reverse implosive shockwave into player!
float uOverdrive01; // 1 = golden-cyan overdrive
float uSeed;

float3 uExoDark;
float3 uExoMint;
float3 uExoCyan;
float3 uExoGold;
float3 uExoCore;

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float prog = saturate(uProgress01);
    float invP = 1.0 - prog;
    float fade = smoothstep(0.0, 0.10, prog) * (invP * (0.42 + 0.58 * invP));
    if (fade <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.994)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float a = atan2(p.y, p.x);
    float rev = saturate(uReverse01);
    float ov = saturate(uOverdrive01);

    float n1 = Noise2D(p * 5.2 + float2(t * 2.2 + uSeed, -t * 1.8));

    // Outward ease-out vs Reverse inward snap into the player!
    float rOutward = lerp(0.14, 0.88, 1.0 - invP * invP);
    float rInward  = lerp(0.88, 0.14, prog * prog);
    float mainR = lerp(rOutward, rInward, rev);
    float secR  = lerp(mainR - 0.14, mainR + 0.14, rev);

    float d1 = (r - (mainR + (n1 - 0.5) * 0.038)) / lerp(0.044, 0.026, prog);
    float w1 = exp(-(d1 * d1));

    float d2 = (r - (secR + (n1 - 0.5) * 0.030)) / 0.024;
    float w2 = exp(-(d2 * d2)) * 0.88;

    // 24 segmented Draedon hydraulic pressure gauge ticks between the twin rings!
    float midR = (mainR + secR) * 0.5;
    float dTickBand = (r - midR) / 0.075;
    float ticks = smoothstep(0.58, 0.92, abs(cos(a * 12.0 + t * (rev > 0.5 ? -5.0 : 4.2) + uSeed))) * exp(-(dTickBand * dTickBand)) * 0.80;

    float3 col = uExoDark * 0.24;
    col += uExoMint * (w1 * (1.28 + 0.25 * ov) + ticks * 0.92);
    col += uExoCyan * (w2 * 1.24 + w1 * 0.58);
    col += uExoGold * (ticks * (0.98 + 0.45 * ov) + (w1 * w1) * (0.76 + 0.35 * ov));
    col += uExoCore * ((w1 * w1 * w1) * 1.30 + (w2 * w2) * 0.86);

    float edgeFade = 1.0 - smoothstep(0.85, 0.994, r);
    float alpha = saturate(max(w1 * 0.96, max(w2 * 0.88, ticks * 0.74))) * fade * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoGauntletReverseRing
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
