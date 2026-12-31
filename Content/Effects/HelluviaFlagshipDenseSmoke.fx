// NEW Flagship Dense Predominantly Pitch-Black & Deep Scarlet Smoke Shader (Helluvia Sovereign Blade v100 — Tier 10).
// Thicker and darker than CalamityScythe smoke: massive pitch-black void core wrapped in tattered,
// velocity-stretched deep crimson & ruby-scarlet smoke curls (ZERO repetitive circular look!).
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress01;
float uFlowDirX;
float uFlowDirY;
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

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(17.1, 31.7);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(43.3, 11.9);
    v += 0.16 * Noise2D(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float disp = saturate(uProgress01);
    float invP = 1.0 - disp;
    float op = saturate(uOpacity) * texA * smoothstep(0.0, 0.08, disp) * (invP * (0.46 + 0.54 * invP));
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.992)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float2 flow = float2(uFlowDirX, uFlowDirY);
    float flowLen = length(flow);
    float2 dir = (flowLen > 0.01) ? (flow / flowLen) : float2(0.0, -1.0);

    float2 adv = p * (2.4 + 0.62 * disp) - float2(uFlowDirX * t * 1.8, (uFlowDirY + 0.55) * t * 1.8) + float2(uSeed, -uSeed * 0.73);

    float2 q;
    q.x = Fbm2(adv * 0.95 + float2(0.0, t * 0.55)) - 0.5;
    q.y = Fbm2(adv * 0.95 + float2(6.4, 2.1 - t * 0.48)) - 0.5;

    float2 wUv = adv * 1.20 + q * lerp(2.25, 3.05, disp);
    float smoke = Fbm3(wUv);
    float smokeLit = Fbm2(wUv + float2(0.25, -0.30));

    float fold = saturate((smokeLit - smoke) * 3.8 + 0.40);
    float ridge = saturate(1.0 - abs(smoke * 2.0 - 1.0));
    float curlRidge = ridge * ridge;

    float along = dot(p, dir);
    float across = dot(p, float2(-dir.y, dir.x));
    float wakeStretch = lerp(1.0, (along < 0.0) ? 0.58 : 1.24, saturate(flowLen + 0.55));
    float wakeR = length(float2(along * wakeStretch, across * 1.12));

    // Denser, heavier pitch-black void core + rich tattered crimson curls!
    float radialFalloff = 1.0 - smoothstep(0.18, 0.96, wakeR + (smoke - 0.5) * 0.46);
    float erode = disp * 0.58;
    float wispMask = smoothstep(0.14 + erode, 0.70 + erode * 0.48, smoke * 0.72 + curlRidge * 0.45) * radialFalloff;
    float voidCore = smoothstep(0.72 - disp * 0.24, 0.14, wakeR + (smoke - 0.5) * 0.28) * (1.0 - disp * 0.62);

    // Predominantly pitch-black with deep scarlet-crimson highlights!
    float3 col = lerp(uVoidBlack, uDeepCrimson, fold * 0.65 * (1.0 - voidCore * 0.92));
    col = lerp(col, uPureScarlet, curlRidge * fold * 0.78 * (1.0 - voidCore * 0.86));
    col += uRubyFlash * (curlRidge * curlRidge * fold * (0.86 + 0.22 * invP) * (1.0 - voidCore * 0.90));

    float edgeFade = 1.0 - smoothstep(0.84, 0.992, r);
    float alpha = saturate(max(voidCore * 0.99, wispMask * 0.96)) * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipDenseSmoke
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
