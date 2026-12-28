// ULTIMATE Full-Screen Pressurized Blood Cone Lunge Shader (Sanguine Monolith — 60-80% Combo Finisher).
// Surging arterial blood torrent with coagulated dark clots, crimson shock-chevrons, and wet specular rails.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress;       // 0..1 strike progress
float uConeHalfAngle;  // Half-angle in radians (e.g. 0.54)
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

    float2 p = float2((coords.x - 0.03) / 0.95, coords.y * 2.0 - 1.0);
    if (p.x < -0.02 || p.x > 1.02)
        return float4(0.0, 0.0, 0.0, 0.0);

    float rad = length(p);
    if (rad <= 0.001 || rad > 1.0)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, max(0.001, p.x));
    float normAng = abs(ang) / max(0.20, uConeHalfAngle);
    float sideMask = 1.0 - smoothstep(0.74, 1.04, normAng);
    if (sideMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float frontPos = lerp(0.32, 0.99, pow(prog, 0.48));
    float tailPos = lerp(0.0, 0.56, pow(prog, 1.38));
    float frontEnv = 1.0 - smoothstep(frontPos - 0.05, frontPos + 0.05, rad);
    float tailEnv = smoothstep(max(0.01, tailPos - 0.16), tailPos + 0.14, rad);
    float originEnv = smoothstep(0.01, 0.09, rad);
    float bodyEnv = sideMask * frontEnv * tailEnv * originEnv;

    float2 flowUv = float2(rad * 6.8 - t * 8.8 + uSeed, ang * 6.0);
    float fluid = Fbm3(flowUv);
    float fluidLit = Fbm3(flowUv + float2(0.20, -0.22));
    float clots = smoothstep(0.44, 0.70, Fbm3(flowUv * 1.42 + float2(fluid * 1.8, -fluid * 1.4)));
    float spec = pow(saturate((fluidLit - fluid) * 4.5), 2.2) * (1.0 - clots * 0.72);

    float shockBand = exp(-pow((rad - (frontPos - 0.05)) / 0.075, 2.0)) * sideMask;
    float edgeRail = exp(-pow((normAng - 0.90) / 0.10, 2.0)) * frontEnv * originEnv;
    float centerJet = exp(-pow(normAng / 0.16, 2.0)) * frontEnv * originEnv * 0.65;
    float dissolve = smoothstep(prog * 0.84 - 0.18, prog * 0.84 + 0.28, fluid * 0.78 + clots * 0.35 + shockBand * 0.55);

    float3 col = lerp(uVenousDark, uArterialRed, saturate(fluid * 1.25 + shockBand * 0.55 + edgeRail * 0.65));
    col = lerp(col, uClotBlack, clots * 0.92);
    col += uArterialRed * (edgeRail * 0.85 + shockBand * 0.70);
    col += uWetSpec * (spec * 0.84 + shockBand * 0.88 + edgeRail * 0.48 + centerJet * 0.48);

    float alpha = saturate(max(bodyEnv * dissolve * 0.94, max(edgeRail * 0.92, shockBand * 0.98))) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SanguineBloodCone
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
