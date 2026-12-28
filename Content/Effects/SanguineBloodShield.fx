// ULTIMATE Curved Living Blood Shield Shader (Sanguine Monolith RMB — Tier 6).
// Zero uMode branching: tall arched arterial-blood barrier with suspended dark clots,
// pulsing capillary veins, wet ruby-white outer cutting rim, and dynamic block impact ripples.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uFill;       // 0..1 current blood reserve (boosts vein brightness & wall thickness)
float uImpact;     // 0..1 block impact flash & shockwave ripple!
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

float Fbm2(float2 p)
{
    float v = 0.64 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.36 * Noise2D(p);
    return v;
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
    float fill = saturate(uFill);
    float imp = saturate(uImpact);
    float2 p = coords * 2.0 - 1.0;

    // Parabolic arched tower-shield wall facing +X (quad itself is rotated to aimAngle!)
    float yNorm = p.y / 0.88;
    float vertMask = 1.0 - smoothstep(0.76, 1.02, abs(yNorm));
    if (vertMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float xWall = 0.36 - 0.52 * (yNorm * yNorm);
    float distX = p.x - xWall;

    // Domain-warped viscous blood streaming vertically along the arched barrier
    float2 q;
    q.x = Fbm2(p * 4.2 + float2(t * 0.70, -t * 1.10) + uSeed) - 0.5;
    q.y = Fbm2(p * 4.2 + float2(5.1, 2.3 - t * 0.90)) - 0.5;
    float2 wUv = p * 5.4 + q * 1.65 - float2(0.0, t * 1.65);

    float fluid = Fbm3(wUv);
    float fluidLit = Fbm2(wUv + float2(0.18, -0.22));
    float clots = smoothstep(0.44, 0.70, Fbm2(wUv * 1.45 + float2(7.3, 3.1)));
    float veins = pow(saturate(1.0 - abs(Fbm2(wUv * 1.30) * 2.0 - 1.0) * 3.8), 2.1);
    float spec = pow(saturate((fluidLit - fluid) * 4.6), 2.2) * (1.0 - clots * 0.65);

    // Block impact ripple sweeping vertically from center on projectile hit
    float ripple = sin(abs(p.y) * 24.0 - t * 22.0) * 0.5 + 0.5;
    float impGlow = imp * (0.55 + 0.65 * ripple);

    float jDx = distX + (fluid - 0.5) * 0.11;
    float wallThick = lerp(0.17 + 0.04 * fill + 0.03 * imp, 0.08, abs(yNorm));
    float wallBody = exp(-pow(jDx / wallThick, 2.0));
    float outerRim = exp(-pow((jDx - wallThick * 0.58) / 0.036, 2.0));
    float innerWisps = smoothstep(-0.48, -0.02, jDx) * (1.0 - smoothstep(-0.02, 0.08, jDx)) * smoothstep(0.32, 0.72, fluid) * 0.55;
    float darkOutline = exp(-pow((jDx - wallThick * 0.86) / 0.024, 2.0)) * 0.75;

    float3 col = lerp(uVenousDark, uArterialRed, saturate(fluid * 1.25 + veins * (0.72 + 0.28 * fill) + outerRim * 0.50 + impGlow));
    col = lerp(col, uClotBlack, clots * 0.92);
    col += uArterialRed * (veins * 0.58 + outerRim * 0.68);
    col += uWetSpec * (spec * 0.86 + outerRim * (0.98 + 0.45 * imp) + impGlow * 0.65);
    col = lerp(col, uClotBlack, darkOutline * 0.85);

    float alpha = saturate(max(wallBody * 0.94, max(outerRim * 0.98, max(innerWisps, darkOutline * 0.70))) * vertMask) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SanguineBloodShield
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
