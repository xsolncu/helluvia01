// UPGRADED Dense Curling Red Cigarette-Smoke & Abyssal Rift Fog Shader (Bell of the Brimstone Requiem v93_3 — Tier 9).
// Thicker, less transparent turbulent crimson smoke curls that seamlessly shroud chain anchors and erupt outward (~500px)!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress01;   // 0..1 lifetime (or ~0.25 for continuous dense anchor fog!)
float uSeed;

float3 uSmokeDark;
float3 uSmokeCrimson;
float3 uSmokeHot;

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float prog = saturate(uProgress01);
    float invP = 1.0 - prog;
    float lifeFade = smoothstep(0.0, 0.09, prog) * (invP * (0.42 + 0.58 * invP));
    if (lifeFade <= 0.003)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.992)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);

    float sw = (1.0 - saturate(r)) * 1.75 + prog * 1.25;
    float sSw, cSw;
    sincos(sw, sSw, cSw);
    float2 rp = float2(p.x * cSw - p.y * sSw, p.x * sSw + p.y * cSw);

    float q1 = Fbm2(rp * 2.8 + float2(t * 0.52 + uSeed, -t * 0.40));
    float q2 = Fbm2(rp * 2.8 + float2(-t * 0.36 + uSeed + 7.1, t * 0.46 + 4.3));

    float pull = lerp(1.48, 0.76, prog);
    float2 wp = rp * pull + (float2(q1, q2) - 0.5) * 1.42;
    float nCurl = Fbm2(wp * 3.4 + float2(-prog * 1.7 + uSeed * 0.5, prog * 1.2));

    float ridge = 1.0 - abs(nCurl * 2.0 - 1.0);
    float wisp = smoothstep(0.24, 0.92, ridge * ridge);
    float body = smoothstep(lerp(0.14, 0.38, prog), 0.74, nCurl);
    float coreThick = exp(-(r * r * 3.2)) * 0.55;

    float outerR = lerp(0.52, 0.98, 1.0 - invP * invP);
    float radFade = (1.0 - smoothstep(outerR * 0.32, outerR, r)) * (1.0 - smoothstep(0.74, 0.992, r));
    float density = saturate((body * 0.80 + wisp * 0.84 + coreThick) * radFade * lifeFade * 1.15) * op;
    if (density <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float3 col = lerp(uSmokeDark, uSmokeCrimson, saturate(body * 1.22 + coreThick * 0.6));
    col += uSmokeHot * (wisp * (0.62 + 0.36 * invP));

    return float4(saturate(col) * density, density);
}

technique BrimstoneCigaretteSmoke
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
