// ULTIMATE Swirling Lethal-Rescue Blood Cocoon & Burst Sphere (Sanguine Monolith — Tier 6).
// Zero uMode branching: dedicated isotropic swirling viscous blood cocoon + radial burst ring.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress;   // 0..1 cocoon buildup / burst expansion
float uBurst;      // 0 = swirling cocoon, 1 = explosive outward burst wave
float uSeed;

float3 uClotBlack;
float3 uVenousDark;
float3 uArterialRed;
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

float2 RotOct(float2 p)
{
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06;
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
    float prog = saturate(uProgress);
    float burst = saturate(uBurst);
    float2 uv = coords * 2.0 - 1.0;
    float rad = length(uv);
    if (rad > 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float theta = atan2(uv.y, uv.x);
    float swirl = theta + rad * 3.8 - t * 4.6;
    float2 sUv = float2(cos(swirl), sin(swirl)) * (rad * 4.6) + float2(uSeed, -t * 1.2);

    float fluid = Fbm3(sUv);
    float fluidLit = Fbm3(sUv + float2(0.18, -0.22));
    float clots = smoothstep(0.44, 0.70, Fbm3(sUv * 1.45 + float2(5.1, 8.7)));
    float spec = pow(saturate((fluidLit - fluid) * 4.5), 2.2);

    float sphereEdge = (1.0 - smoothstep(0.55 + prog * 0.25, 0.96, rad + (fluid - 0.5) * 0.18)) * (1.0 - burst * 0.55);
    float burstRing = exp(-pow((rad - lerp(0.24, 0.90, prog)) / 0.085, 2.0)) * burst;

    float3 col = lerp(uVenousDark, uArterialRed, saturate(fluid * 1.35 + burstRing * 0.65));
    col = lerp(col, uClotBlack, clots * 0.92);
    col += uWetSpec * (spec * 0.84 + burstRing * 1.05);

    float alpha = saturate(max(sphereEdge * 0.94, burstRing * 0.98)) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SanguineBloodCocoon
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
