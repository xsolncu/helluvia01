// ULTIMATE 5-Element Celestial Arsenal Translucent Cone & Piercing Beam Shader (Sovereign's Pantheon — Tier 7).
// High-visibility translucent plasma interior with sharp glowing rail edges & shock chevrons (ZERO uMode).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress;      // 0..1 blast lifecycle
float uConeHalfAngle; // Half-angle in radians (0.14..0.66)
float uSeed;

float4 uDetailWeights; // x = Flame, y = Lightning, z = Stars, w = Crystals
float3 uDarkCol;
float3 uMidCol;
float3 uBrightCol;
float3 uCoreCol;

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
    float prog = saturate(uProgress);

    float2 p = float2((coords.x - 0.03) / 0.95, coords.y * 2.0 - 1.0);
    if (p.x < -0.02 || p.x > 1.02)
        return float4(0.0, 0.0, 0.0, 0.0);

    float rad = length(p);
    if (rad <= 0.001 || rad > 1.0)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, max(0.001, p.x));
    float normAng = abs(ang) / max(0.14, uConeHalfAngle);
    float sideMask = 1.0 - smoothstep(0.74, 1.04, normAng);
    if (sideMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float frontPos = lerp(0.32, 0.99, pow(prog, 0.46));
    float tailPos = lerp(0.0, 0.56, pow(prog, 1.38));
    float frontEnv = 1.0 - smoothstep(frontPos - 0.05, frontPos + 0.05, rad);
    float tailEnv = smoothstep(max(0.01, tailPos - 0.16), tailPos + 0.14, rad);
    float originEnv = smoothstep(0.01, 0.09, rad);
    float bodyEnv = sideMask * frontEnv * tailEnv * originEnv;

    float2 flowUv = float2(rad * 7.0 - t * 9.5 + uSeed, ang * 6.4);
    float n1 = Fbm3(flowUv);
    float n2 = Fbm3(flowUv * 1.6 + float2(n1 * 1.9, -n1 * 1.5));
    float veins = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0) * 3.0), 2.0);

    float cGrid = abs(frac(rad * 8.0 + ang * 4.5) - 0.5) + abs(frac(rad * 8.0 - ang * 4.5) - 0.5);
    float crys = smoothstep(0.78, 0.96, cGrid) * uDetailWeights.w;
    float star = step(0.86, Hash21(floor(flowUv * 4.5) + uSeed)) * uDetailWeights.z;

    float shock1 = exp(-pow((rad - (frontPos - 0.05)) / 0.070, 2.0)) * sideMask;
    float shock2 = exp(-pow((rad - (frontPos - 0.24)) / 0.055, 2.0)) * sideMask * 0.60;
    float edgeRail = exp(-pow((normAng - 0.90) / 0.090, 2.0)) * frontEnv * originEnv;
    float centerJet = exp(-pow(normAng / 0.16, 2.0)) * frontEnv * originEnv * 0.65;
    float dissolve = smoothstep(prog * 0.84 - 0.18, prog * 0.84 + 0.28, n1 * 0.72 + veins * 0.45 + shock1 * 0.60);

    float3 col = lerp(uDarkCol, uMidCol, saturate(n1 * 1.15 + shock2 * 0.45));
    col = lerp(col, uBrightCol, saturate(veins * 0.95 + edgeRail * 0.75 + shock1 * 0.65 + crys * 0.55));
    col += uBrightCol * (edgeRail * 0.82 + shock1 * 0.62 + centerJet * 0.42);
    col += uCoreCol * (shock1 * 1.15 + edgeRail * 0.50 + centerJet * 0.68 + star * 1.15 * bodyEnv);

    // Translucent interior body (0.48) with crisp rails & leading shockwave (0.84) for great visibility!
    float alpha = saturate(max(bodyEnv * dissolve * 0.48, max(edgeRail * 0.78, shock1 * 0.84))) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique CelestialArsenalCone
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
