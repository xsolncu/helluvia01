// ULTIMATE Shadow Blink Corridor & Slicing Darkness Rift Shader (Shadow Step — Tier 6 Occult).
// Thick double-warped Dementor darkness corridor split cleanly by a razor spectral-silver dagger incision
// whose smoke billows outward and disperses slowly over time.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uAge01;         // 0..1 dispersion age (0 = sharp blink slice, 1 = billowing apart into wisps)
float uLengthPx;      // World corridor length in px (scales smoke detail cleanly!)
float uSeed;

float3 uVoidBlack;    // Abyssal pitch-black void
float3 uSlateSmoke;   // Cold charcoal-slate smoke folds
float3 uAshMist;      // Pale ghostly ash curling edges
float3 uSilverRim;    // Blazing cold-silver dagger incision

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
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float age = saturate(uAge01);
    float u = coords.x;
    float vy = coords.y * 2.0 - 1.0;
    float av = abs(vy);

    float endEnv = smoothstep(0.0, 0.075, u) * smoothstep(1.0, 0.90, u);
    float edgeV = 1.0 - smoothstep(0.84, 0.99, av);
    if (endEnv * edgeV <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float signV = (vy >= 0.0) ? 1.0 : -1.0;
    float worldU = (u * max(120.0, uLengthPx)) / 58.0;
    float2 st = float2(worldU - t * 4.2 + uSeed, vy * 4.2 - signV * age * 1.55);

    float2 q;
    q.x = Fbm2(st * 0.90) - 0.5;
    q.y = Fbm2(st * 0.90 + float2(4.3, 2.7)) - 0.5;

    float2 wUv = st * 1.20 + q * lerp(2.10, 2.95, age);
    float smoke = Fbm3(wUv);
    float smokeLit = Fbm2(wUv + float2(0.22, -0.25));
    float fold = saturate((smokeLit - smoke) * 3.6 + 0.44);
    float curl = pow(saturate(1.0 - abs(smoke * 2.0 - 1.0)), 1.60);

    float widthEnv = 1.0 - smoothstep(0.18 + age * 0.24, 0.94, av + (smoke - 0.5) * 0.44);
    float erode = smoothstep(age * 0.64 - 0.12, age * 0.64 + 0.34, smoke * 0.78 + curl * 0.36);

    // Razor cold-silver dagger incision cutting straight through the darkness!
    float incision = exp(-pow((vy + q.y * 0.05) / (0.024 + 0.016 * age), 2.0)) * (1.0 - age * 0.78);
    float incisionGlow = exp(-pow((vy + q.y * 0.07) / 0.095, 2.0)) * (1.0 - age * 0.82);

    float3 col = lerp(uVoidBlack, uSlateSmoke, fold * 0.76);
    col = lerp(col, uAshMist, curl * fold * 0.52 + incisionGlow * 0.45);
    col += uSilverRim * (incision * 1.38);

    float alpha = saturate(max(widthEnv * erode * 0.94, incision * 0.98)) * endEnv * edgeV * (1.0 - age * 0.40) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique ShadowStepBlinkRift
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
