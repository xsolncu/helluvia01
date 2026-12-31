// ULTIMATE Swirling Cosmic Storm Mist Cloud Shader (Astral Voltbreaker — Post-Storm Weaver Tier 8).
// Built on deep Nebula fog physics in Storm Weaver colors (midnight navy, deep cobalt, storm violet):
// crackling white-hot lightning bolts periodically arc through the swirling cloud and dramatically
// illuminate the surrounding storm mist from within!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uFlash01;       // 0..1 intensity of internal lightning bolt lighting up the cloud!
float uHover01;       // 0..1 highlights interactive target state when hovered by cursor!
float uSeed;

float3 uAbyssNavy;
float3 uDeepCobalt;
float3 uStormViolet;
float3 uElectricCyan;
float3 uWhiteBolt;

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

float2 RotOct(float2 p)
{
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06;
}

float Fbm2(float2 p)
{
    float v = 0.62 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.38 * Noise2D(p);
    return v;
}

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(39.1, 12.7);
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
    float flash = saturate(uFlash01);
    float hov = saturate(uHover01);
    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, p.x);
    float sw = ang + r * 2.2 - t * 1.2 + uSeed;
    float sSw, cSw;
    sincos(sw, sSw, cSw);
    float2 wp = p + float2(cSw, sSw) * 0.14;

    float cn1 = Fbm3(wp * 2.6 + float2(t * 0.38 + uSeed, -t * 0.30));
    float cn2 = Fbm3(wp * 4.8 + float2(cn1 * 2.1 - t * 0.48, -cn1 * 1.8 + uSeed));
    float radMask = 1.0 - smoothstep(0.18, 0.92 + (cn1 - 0.5) * 0.34, r);
    float cloud = smoothstep(0.20, 0.78, cn1 * 0.54 + cn2 * 0.46) * radMask;

    // Periodic white lightning bolt sweeping across the storm cloud & lighting up the fog from within!
    float tSnap = floor(t * 12.0) * 2.17 + uSeed;
    float bLine = abs(p.y - (cn1 - 0.5) * 0.68 - sin(p.x * 4.5 + t * 2.2 + uSeed) * 0.18);
    float bJagged = abs(Fbm2(p * 5.2 + float2(tSnap * 0.27, cn2 * 2.5)) * 2.0 - 1.0);

    float boltScale = bLine * 13.5 + bJagged * 6.2;
    float cloudBolt = exp(-(boltScale * boltScale)) * radMask * (0.28 + 0.72 * flash);
    float forkScale = bJagged * 22.0;
    float cloudFork = exp(-(forkScale * forkScale)) * cloud * (0.22 + 0.78 * flash);

    // Internal volumetric flash glow illuminating the mist around the lightning path!
    float glowScale = bLine * 2.5;
    float internalGlow = exp(-(glowScale * glowScale)) * cloud * (0.22 + 0.95 * flash + 0.35 * hov);

    // Subtle electric target ring when hovered by player cursor
    float hRingD = (r - 0.74) / 0.032;
    float hoverRing = exp(-(hRingD * hRingD)) * hov * (0.72 + 0.28 * sin(t * 10.0));

    float3 col = lerp(uAbyssNavy, uDeepCobalt, saturate(0.45 + 0.85 * cn1));
    col = lerp(col, uStormViolet, saturate(smoothstep(0.32, 0.74, cn2) * 0.92));
    col += uElectricCyan * (internalGlow * 1.45 + cloudFork * 1.05 + hoverRing * 1.25);
    col += uWhiteBolt * (cloudBolt * 2.15 + cloudFork * 1.48 + internalGlow * 0.55 + hoverRing * hoverRing * 1.20);

    float edgeFade = 1.0 - smoothstep(0.80, 0.99, r);
    float alpha = saturate(max(cloud * (0.68 + 0.26 * internalGlow), max(cloudBolt * 0.99, max(cloudFork * 0.92, hoverRing * 0.95)))) * edgeFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique StormMistCloud
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
