// ULTIMATE Post-Profaned Guardians Curved Directional Paladin Aegis Ward (Profaned Sanctum Aegis — Tier 7).
// Sleek forward-facing curved golden energy shield arc projected cleanly in front of the physical shield,
// with diamond holy filigree, running runes, speed-reactive bastion glow (70% -> 40%), stress cracks at low stamina,
// and a localized white-gold impact shock-ripple right where an incoming attack hits!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uStaminaFrac;   // 0..1 remaining guard stamina
float uBlockEff01;    // 0 = moving fast (40% DR), 1 = standing bastion (70% DR)
float uCounterReady;  // 0..1 counter-attack window flash
float uImpactProg;    // 0..1 impact ripple expansion (0 = idle)
float2 uImpactPos;    // Normalized [-1..1] impact offset on shield face

float3 uBasaltChar;
float3 uAmberFlame;
float3 uSanctumGold;
float3 uHolyCore;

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

float Fbm2(float2 p)
{
    float v = 0.62 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.04 + float2(13.7, 24.3);
    v += 0.38 * Noise2D(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float stam = saturate(uStaminaFrac);
    float eff = saturate(uBlockEff01);
    float cntr = saturate(uCounterReady);
    float impP = saturate(uImpactProg);

    // Forward-facing (+X) curved energy ward centered behind the shield
    float2 p = coords * 2.0 - 1.0;
    float2 c = float2(p.x + 0.72, p.y);
    float r = length(c);
    float ang = atan2(c.y, c.x);

    float angMask = 1.0 - smoothstep(0.56, 0.76, abs(ang));
    if (angMask <= 0.002 || r < 0.88 || r > 1.56)
        return float4(0.0, 0.0, 0.0, 0.0);

    float arcBand = exp(-pow((r - 1.24) / 0.145, 2.0));
    float arcOuterEdge = exp(-pow((r - 1.32) / lerp(0.024, 0.036, eff), 2.0));
    float arcInnerEdge = exp(-pow((r - 1.15) / 0.024, 2.0)) * 0.65;

    float n = Fbm2(p * 5.2 + float2(t * 0.60, -t * 0.70));

    // Fine crystalline diamond filigree + running paladin runes along the arc
    float lat = abs(frac(r * 6.0 + ang * 5.0) - 0.5) + abs(frac(r * 6.0 - ang * 5.0) - 0.5);
    float filigree = smoothstep(0.76, 0.95, lat) * arcBand * angMask;
    float runes = exp(-pow((r - 1.24) / 0.055, 2.0)) * smoothstep(0.45, 0.85, sin(ang * 22.0 + t * 3.0)) * angMask;

    // Stress cracks glow hotter when stamina is low (<45%)
    float lowStam = saturate((0.45 - stam) / 0.45);
    float stressCracks = pow(saturate(1.0 - abs(n * 2.0 - 1.0) * 5.0), 2.2) * arcBand * angMask * lowStam;

    // Localized impact shock-ripple right on the ward surface!
    float impActive = step(0.01, impP) * (1.0 - impP);
    float2 impTarget = float2(0.54, clamp(uImpactPos.y * 0.55, -0.55, 0.55));
    float impDist = length(p - impTarget);
    float rippleR = lerp(0.04, 0.58, impP);
    float impRipple = exp(-pow((impDist - rippleR) / 0.045, 2.0)) * arcBand * angMask * impActive;
    float impFlash = exp(-impDist * 5.5) * arcBand * angMask * pow(impActive, 1.5);

    float3 col = lerp(uBasaltChar, uAmberFlame, saturate(0.42 + 0.52 * n + filigree * 0.50 + stressCracks * 0.85));
    col += uSanctumGold * (arcOuterEdge * (1.00 + 0.38 * eff) + arcInnerEdge * 0.68 + runes * 0.85 + filigree * 0.65) * angMask;
    col += uHolyCore * (pow(arcOuterEdge, 2.2) * (0.85 + 0.60 * cntr) * angMask + impRipple * 1.40 + impFlash * 1.20 + cntr * (0.50 * arcBand * angMask));

    float bodyA = arcBand * angMask * (lerp(0.18, 0.30, eff) + filigree * 0.34 + stressCracks * 0.55 + cntr * 0.18);
    float edgeA = max(arcOuterEdge * angMask * 0.96, max(runes * 0.80, max(impRipple * 0.98, impFlash * 0.90)));
    float alpha = saturate(max(bodyA, edgeA)) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique ProfanedAegisBarrier
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
