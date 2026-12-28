// ULTIMATE Full Visceral Blood Fluid Shader (Sanguine Monolith Rework — Tier 6).
// Domain-warped living blood with dark suspended clots, deep venous depth, vivid arterial flows,
// and wet glossy specular highlights!
// uMode = 0: Top-of-screen dripping blood canopy (uFill = 0..1 blood fill)
// uMode = 1: Curved arterial Blood Shield (RMB hold; uImpact = hit ripple pulse)
// uMode = 2: Swirling Lethal-Rescue Blood Cocoon / Explosion Sphere (uFill = 0..1 progress)
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uMode;       // 0 = canopy, 1 = curved shield, 2 = cocoon/burst
float uFill;       // 0..1 blood fill / progress
float uImpact;     // 0..1 impact ripple / burst flash
float uFacing;     // +1 or -1 for shield orientation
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
    float fill = saturate(uFill);
    float imp = saturate(uImpact);

    // =========================================================================
    // MODE 0: TOP-OF-SCREEN DRIPPING LIVING BLOOD CANOPY
    // =========================================================================
    if (uMode < 0.5)
    {
        if (fill <= 0.004)
            return float4(0.0, 0.0, 0.0, 0.0);

        float u = coords.x;
        float v = coords.y;

        // Organic hanging drip waves & icicle-like viscous tendrils across top screen width
        float dripWave = Fbm3(float2(u * 10.5 + t * 0.22 + uSeed, u * 1.2 - t * 0.32));
        float dripFine = Noise2D(float2(u * 28.0 - t * 0.35, 3.7 + t * 0.55));
        float depth = fill * (0.40 + 0.44 * dripWave + 0.18 * dripFine);

        float edge = 1.0 - smoothstep(depth - 0.045, depth + 0.025, v);
        if (edge <= 0.002)
            return float4(0.0, 0.0, 0.0, 0.0);

        float2 q;
        q.x = Fbm3(float2(u * 8.0 + t * 0.30, v * 4.5 - t * 0.55)) - 0.5;
        q.y = Fbm3(float2(u * 8.0 + 4.1, v * 4.5 + 2.3 - t * 0.48)) - 0.5;
        float2 wUv = float2(u * 9.5, v * 5.5 - t * 0.65) + q * 1.85;

        float fluid = Fbm3(wUv);
        float fluidLit = Fbm3(wUv + float2(0.18, -0.22));
        float clots = smoothstep(0.56, 0.78, Fbm3(wUv * 1.38 + float2(9.1, 4.7)));
        float spec = pow(saturate((fluidLit - fluid) * 4.4), 2.35) * (1.0 - clots * 0.75);
        float meniscus = exp(-pow((v - depth) / 0.048, 2.0));

        float3 col = lerp(uVenousDark, uArterialRed, saturate(fluid * 1.22 + imp * 0.35));
        col = lerp(col, uClotBlack, clots * 0.86);
        col += uArterialRed * (meniscus * 0.48);
        col += uWetSpec * (spec * 0.90 + meniscus * 0.38);

        float alpha = saturate(edge * (0.86 + 0.14 * clots + 0.10 * meniscus)) * smoothstep(0.0, 0.06, fill) * op;
        return float4(saturate(col) * alpha, alpha);
    }

    // =========================================================================
    // MODE 1: CURVED VISCERAL BLOOD SHIELD (RMB HOLD)
    // =========================================================================
    if (uMode < 1.5)
    {
        float2 p = coords * 2.0 - 1.0;
        p.x *= (uFacing >= 0.0) ? 1.0 : -1.0;

        float r = length(p);
        if (r > 0.99 || r < 0.20)
            return float4(0.0, 0.0, 0.0, 0.0);

        float ang = atan2(p.y, p.x);
        float arcMask = 1.0 - smoothstep(0.84, 1.30, abs(ang));
        if (arcMask <= 0.002)
            return float4(0.0, 0.0, 0.0, 0.0);

        float2 q;
        q.x = Fbm3(p * 3.8 + float2(t * 0.85, -t * 1.05) + uSeed) - 0.5;
        q.y = Fbm3(p * 3.8 + float2(3.4, 6.2 - t * 0.95)) - 0.5;
        float2 wUv = p * 5.0 + q * 1.95 - float2(0.0, t * 1.45);

        float fluid = Fbm3(wUv);
        float fluidLit = Fbm3(wUv + float2(0.20, -0.22));
        float clots = smoothstep(0.55, 0.77, Fbm3(wUv * 1.42 + float2(7.3, 3.1)));
        float spec = pow(saturate((fluidLit - fluid) * 4.3), 2.3);

        // Impact ripple radiating across shield when a projectile hits!
        float ripple = sin(r * 26.0 - t * 18.0) * 0.5 + 0.5;
        float rippleGlow = imp * ripple * 0.75;

        float shell = exp(-pow((r - 0.72 + (fluid - 0.5) * 0.085) / (0.155 + 0.03 * imp), 2.0));
        float rim = exp(-pow((r - 0.83 + (fluid - 0.5) * 0.045) / 0.038, 2.0));

        float3 col = lerp(uVenousDark, uArterialRed, saturate(fluid * 1.28 + rim * 0.45 + rippleGlow));
        col = lerp(col, uClotBlack, clots * 0.82);
        col += uWetSpec * (spec * 0.86 + rim * (0.85 + 0.45 * imp) + rippleGlow * 0.65);

        float alpha = saturate((shell * 0.90 + rim * 0.98) * arcMask) * op;
        return float4(saturate(col) * alpha, alpha);
    }

    // =========================================================================
    // MODE 2: SWIRLING LETHAL-RESCUE BLOOD COCOON & EXPLOSION SPHERE
    // =========================================================================
    float2 uv = coords * 2.0 - 1.0;
    float rad = length(uv);
    if (rad > 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float theta = atan2(uv.y, uv.x);
    float swirl = theta + rad * 3.8 - t * 4.6;
    float2 sUv = float2(cos(swirl), sin(swirl)) * (rad * 4.6) + float2(uSeed, -t * 1.2);

    float fluid = Fbm3(sUv);
    float fluidLit = Fbm3(sUv + float2(0.18, -0.22));
    float clots = smoothstep(0.54, 0.76, Fbm3(sUv * 1.45 + float2(5.1, 8.7)));
    float spec = pow(saturate((fluidLit - fluid) * 4.5), 2.2);

    float sphereEdge = 1.0 - smoothstep(0.55 + fill * 0.25, 0.96, rad + (fluid - 0.5) * 0.18);
    float burstRing = exp(-pow((rad - lerp(0.28, 0.90, fill)) / 0.085, 2.0)) * imp;

    float3 col = lerp(uVenousDark, uArterialRed, saturate(fluid * 1.35 + burstRing * 0.6));
    col = lerp(col, uClotBlack, clots * 0.84);
    col += uWetSpec * (spec * 0.88 + burstRing * 1.25);

    float alpha = saturate(max(sphereEdge * 0.94, burstRing * 0.98)) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SanguineBloodFluid
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
