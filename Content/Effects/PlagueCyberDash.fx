// ULTIMATE Plaguebringer Cyber-Toxic Dash Corridor & Rocket Contrail Shader (Plaguevector Stinger).
// Glitch-sliced acceleration tunnel with forward velocity chevrons (>>>), hex-circuit traces,
// obsidian bio-hazard core, and incandescent neon plague-green energy rails.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uAge01;       // 0 = crisp cyber ignition, 1 = glitch-sliced dissolve
float uLengthPx;
float uSeed;

float3 uDarkObsidian;
float3 uPlagueGreen;
float3 uAcidCore;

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
    float age = saturate(uAge01);
    float u = coords.x;
    float vy = coords.y * 2.0 - 1.0;
    float av = abs(vy);

    float endEnv = smoothstep(0.0, 0.06, u) * smoothstep(1.0, 0.88, u);
    if (endEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Digital horizontal glitch-slice offset
    float bandId = floor(vy * 9.0 + uSeed);
    float sliceJitter = (Hash21(float2(bandId, floor(t * 24.0))) - 0.5) * (0.08 + 0.16 * age);
    float worldU = (u * max(110.0, uLengthPx)) / 54.0 + sliceJitter;

    // Forward velocity chevrons (>>>) rushing along the dash corridor!
    float chevPhase = frac(worldU * 0.85 - t * 6.8 - av * 0.95);
    float chevron = smoothstep(0.66, 0.82, chevPhase) * smoothstep(0.98, 0.86, chevPhase) * (1.0 - smoothstep(0.45, 0.90, av));

    // Bio-circuit traces + toxic plasma noise
    float n1 = Noise2D(float2(worldU * 1.4 - t * 5.2, vy * 4.5 + uSeed));
    float n2 = Noise2D(float2(worldU * 3.2 - t * 9.0, vy * 8.5 - uSeed));
    float rail = exp(-pow((av - (0.56 + 0.18 * age)) / 0.085, 2.0));
    float coreLaser = exp(-pow(vy / (0.11 + 0.06 * age), 2.0)) * (1.0 - age * 0.65);
    float darkBody = 1.0 - smoothstep(0.24, 0.92, av + (n1 - 0.5) * 0.32);

    // Digital block dissolve as age approaches 1
    float cell = Hash21(float2(floor(worldU * 3.5), floor(vy * 7.0)));
    float dissolve = smoothstep(age * 0.92 - 0.12, age * 0.92 + 0.18, cell * 0.65 + n2 * 0.55 + coreLaser * 0.5);

    float3 col = lerp(uDarkObsidian, uPlagueGreen, saturate(n1 * 0.72 + rail * 0.95 + chevron * 0.95));
    col += uPlagueGreen * (chevron * 0.90 + rail * 0.75);
    col += uAcidCore * (coreLaser * 1.35 + chevron * 0.55 + rail * 0.35);

    float alpha = saturate(max(darkBody * dissolve * 0.88, max(rail * 0.88, max(coreLaser * 0.96, chevron * 0.92)))) * endEnv * (1.0 - age * 0.35) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique PlagueCyberDash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
