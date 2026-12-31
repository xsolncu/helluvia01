// Swirling Haunted Ectoplasm & Bloodrage Wraith Aura Shader (Poltergeist Severance v89 — Tier 8).
// Used for always-on blade mist on BOTH ends of the glaive, Phantom Twin aura, and Wraith Cyclone vortex!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uPhase01;       // 0.0 = Ectoplasm Cyan, 1.0 = Bloodrage Crimson
float uIntensity;
float uSeed;

float3 uAbyssDark;
float3 uDeepTeal;
float3 uDeepBlood;
float3 uSpectralCyan;
float3 uBloodCrimson;
float3 uGhostWhite;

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
    float phase = saturate(uPhase01);
    float inten = saturate(uIntensity);
    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Continuous Cartesian swirl (ZERO atan2 seam!)
    float sw = (1.0 - saturate(r)) * 3.0 - t * 2.2 + uSeed;
    float sSw, cSw;
    sincos(sw, sSw, cSw);
    float2 wp = float2(p.x * cSw - p.y * sSw, p.x * sSw + p.y * cSw);

    float n1 = Fbm3(wp * 2.9 + float2(t * 0.65 + uSeed, -t * 0.85));
    float n2 = Fbm3(wp * 5.2 + float2(n1 * 2.0 - t * 1.1, -n1 * 1.8 + uSeed));
    float radMask = 1.0 - smoothstep(0.18, 0.93 + (n1 - 0.5) * 0.30, r);
    float wisp = smoothstep(0.22, 0.78, n1 * 0.52 + n2 * 0.48) * radMask;

    float3 darkHue = lerp(uDeepTeal, uDeepBlood, phase);
    float3 priHue = lerp(uSpectralCyan, uBloodCrimson, phase);
    float3 secHue = lerp(uBloodCrimson, uSpectralCyan, phase);

    float3 col = lerp(uAbyssDark, darkHue, saturate(0.45 + 0.85 * n1));
    col = lerp(col, priHue, saturate(smoothstep(0.32, 0.74, n2) * 0.85));
    col += secHue * ((wisp * wisp) * (0.48 + 0.40 * inten));
    col += uGhostWhite * ((wisp * wisp * wisp) * (0.45 + 0.55 * inten));

    float edgeFade = 1.0 - smoothstep(0.78, 0.99, r);
    float alpha = saturate(wisp * (0.68 + 0.24 * inten)) * edgeFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique PoltergeistWraithAura
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
