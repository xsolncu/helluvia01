// ULTIMATE Real Viscous Blood 2.5D Slash Shader (Sanguine Monolith Rework — Tier 6).
// Deep coagulated blood clots suspended in swirling venous-maroon plasma, surging arterial crimson
// streams, and wet glossy specular highlights — supports any 2.5D & 3D orbital plane with ZERO drift!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the slash
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of arc (1.6..6.22)
float uEllipseRot;    // 2.5D/3D plane tilt rotation in radians
float uScaleY;        // 2.5D/3D perspective squash (0.24..1.0)
float uDetailScale;   // Fixed per-attack detail scale (kept constant during swing!)
float uHeat;          // 0..1 arterial brightness & specular glossiness
float uSeed;

float3 uClotBlack;    // Deep coagulated dark-blood clots
float3 uVenousDark;   // Rich deep venous maroon-burgundy
float3 uArterialRed;  // Vivid arterial crimson blood
float3 uWetSpec;      // Glossy wet ruby-white highlight rim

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

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float heat = saturate(uHeat);
    float ds = clamp(uDetailScale, 0.9, 2.2);
    float2 p = coords * 2.0 - 1.0;

    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.02 || r <= 0.16)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.55, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.03 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.035, 0.075, arcFrac);
    float headPinch = smoothstep(-0.02, 0.18, arcFrac);
    float tailEnv = smoothstep(1.02, 0.48, safeFrac) * pow(saturate(1.0 - safeFrac * 0.54), 0.90);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Domain-warped viscous blood flow + coagulated dark clots + directional wet specular sheen!
    float uStream = safeFrac * (5.6 * ds) - t * 3.8 + uSeed;
    float vRad = r * (6.2 * ds);
    float2 warp;
    warp.x = Fbm3(float2(uStream * 0.75, vRad * 0.75)) - 0.5;
    warp.y = Fbm3(float2(uStream * 0.75 + 4.3, vRad * 0.75 + 2.1)) - 0.5;

    float2 wUv = float2(uStream, vRad) + warp * 1.45;
    float fluid = Fbm3(wUv);
    float fluidLit = Fbm3(wUv + float2(0.18, -0.22));
    float clots = smoothstep(0.45, 0.71, Fbm3(wUv * 1.38 + float2(11.3, 6.7)));
    float wetGloss = pow(saturate((fluidLit - fluid) * 4.6), 2.2) * (1.0 - clots * 0.70);

    float widthPinch = lerp(0.20, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.28, safeFrac));
    float innerR = lerp(0.91, 0.46, widthPinch) + (fluid - 0.5) * 0.22;
    float outerR = 0.988 + (fluid - 0.5) * 0.055;
    float band = smoothstep(innerR - 0.05, innerR + 0.07, r) * (1.0 - smoothstep(outerR - 0.045, outerR + 0.015, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * pow(saturate(1.0 - safeFrac), 1.02);
    float razorRim = exp(-pow((r - 0.938 + (fluid - 0.5) * 0.024) / lerp(0.011, 0.028, widthPinch), 2.0)) * edgeEnv;
    float arterialBand = exp(-pow((r - 0.855) / 0.115, 2.0)) * edgeEnv * 0.85;

    float3 col = lerp(uVenousDark, uArterialRed, saturate(fluid * 1.25 + arterialBand * (0.65 + 0.35 * heat)));
    col = lerp(col, uClotBlack, clots * 0.93);
    col += uArterialRed * (razorRim * 0.65);
    col += uWetSpec * (wetGloss * (0.78 + 0.26 * heat) + razorRim * (0.88 + 0.30 * heat));

    float alpha = saturate(max(band * (0.88 + 0.12 * clots), razorRim * 0.98)) * arcEnv * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SanguineSlash25D
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
