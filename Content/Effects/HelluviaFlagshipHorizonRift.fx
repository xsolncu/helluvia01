// NEW Horizontal/Angled Spatial Eclipse Rupture & Shock-Disc Shader (Helluvia Sovereign Blade v100_3 — Skill 2).
// Tears a pitch-black void fissure across the arena rimmed with razor ruby-scarlet lightning and
// launches an expanding 2.5D gravitational crimson shock-ring! Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress01;
float uSeed;

float3 uVoidBlack;
float3 uDeepCrimson;
float3 uPureScarlet;
float3 uRubyFlash;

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
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.04;
}

float Fbm2(float2 p)
{
    float v = 0.64 * Noise2D(p);
    p = RotOct(p) + float2(17.1, 31.7);
    v += 0.36 * Noise2D(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float prog = saturate(uProgress01);
    float invP = 1.0 - prog;
    float lifeFade = smoothstep(0.0, 0.12, prog) * (invP * (0.40 + 0.60 * invP));
    float op = saturate(uOpacity) * texA * lifeFade;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.992)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);

    float n1 = Fbm2(float2(p.x * 5.5 - t * 4.8 + uSeed, p.y * 4.5 + t * 1.6));
    float n2 = Fbm2(float2(p.x * 11.0 + t * 6.2 - uSeed, p.y * 9.0 + (n1 - 0.5) * 2.0));

    // Pitch-black central eclipse fissure tearing across the quad
    float yWarp = p.y + (n1 - 0.5) * 0.14;
    float ayW = abs(yWarp);
    float xEnv = 1.0 - smoothstep(0.62, 0.98, abs(p.x));

    float tearWidth = (0.14 * xEnv + 0.014) * (0.55 + 0.65 * invP);
    float dCore = ayW / max(0.012, tearWidth);
    float tearCore = exp(-(dCore * dCore)) * xEnv;

    float dRim = (ayW - tearWidth * 1.12) / 0.036;
    float tearRim = exp(-(dRim * dRim)) * xEnv;

    // Expanding 2.5D gravitational crimson shock-ring!
    float ringRad = lerp(0.22, 0.92, 1.0 - invP * invP);
    float dRing = (r - (ringRad + (n1 - 0.5) * 0.06)) / lerp(0.056, 0.034, prog);
    float shockRing = exp(-(dRing * dRing)) * (1.0 - smoothstep(0.84, 0.992, r));

    // Internal ruby-scarlet lightning snapping along the void fissure
    float dBolt = abs(n2 * 2.0 - 1.0) * 18.0;
    float bolt = exp(-(dBolt * dBolt)) * (tearCore + shockRing * 0.72);

    float3 col = lerp(uVoidBlack, uDeepCrimson, saturate(n1 * 0.85));
    col = lerp(col, uVoidBlack, saturate(tearCore * 0.95));
    col += uPureScarlet * (tearRim * 1.38 + shockRing * 1.08 + bolt * 1.18);
    col += uRubyFlash * ((tearRim * tearRim) * 1.15 + (bolt * bolt) * 0.88);

    float edgeFade = 1.0 - smoothstep(0.86, 0.992, r);
    float alpha = saturate(max(tearCore * 0.96, max(tearRim * 0.98, shockRing * 0.88))) * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipHorizonRift
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
