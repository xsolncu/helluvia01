// NEW Twin Pilebunker Hydraulic Superlaser Beam Shader (Exo Pilebunker Gauntlets v94 — Tier 9 Skill 4).
// Volumetric emerald-cyan plasma column wrapped in counter-spiraling mint & golden flux helices,
// high-speed plasma turbulence, and an incandescent white-hot central beam core!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCharge01;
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

    float t = fmod(uTime, 240.0);
    float chg = saturate(uCharge01);

    float u = coords.x;
    float by = (coords.y - 0.5) * 2.0;
    float aby = abs(by);

    float n1 = Noise2D(float2(u * 11.0 - t * 18.0 + uSeed, coords.y * 5.5));
    float n2 = Noise2D(float2(u * 20.0 - t * 26.0 - uSeed, coords.y * 9.0 + n1 * 1.4));

    // Incandescent core + turbulent plasma sheath
    float dCore = aby / lerp(0.10, 0.16, chg);
    float core = exp(-(dCore * dCore));

    float dBody = aby / (0.48 + (n1 - 0.5) * 0.16);
    float body = exp(-(dBody * dBody));

    // Twin counter-spiraling emerald & golden hydraulic energy helices!
    float wavePhase = u * 26.0 - t * 22.0 + uSeed;
    float dH1 = (by - 0.36 * sin(wavePhase)) / 0.056;
    float dH2 = (by + 0.36 * sin(wavePhase + 0.7)) / 0.056;
    float helix1 = exp(-(dH1 * dH1));
    float helix2 = exp(-(dH2 * dH2));

    // Traveling supersonic energy pulses racing from gauntlet to cursor!
    float pulse = 0.78 + 0.28 * sin(u * 38.0 - t * 34.0 + uSeed);

    float endFade = smoothstep(0.0, 0.03, u) * (1.0 - smoothstep(0.92, 1.0, u));

    float3 col = uExoDark * 0.24;
    col += uExoMint * (body * (1.15 * pulse) + helix1 * 1.28 + n2 * 0.32 * body);
    col += uExoCyan * (body * 0.88 + helix2 * 1.24 + core * 0.82);
    col += uExoGold * (helix1 * 0.88 + helix2 * 0.62 + (body * body) * 0.35);
    col += uExoCore * (core * 1.52 + (helix1 * helix1) * 0.58 + (helix2 * helix2) * 0.45);

    float alpha = saturate(max(core * 0.99, max(body * 0.84, max(helix1 * 0.94, helix2 * 0.90)))) * endFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoGauntletTwinBeam
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
