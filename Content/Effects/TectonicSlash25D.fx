// ULTIMATE Post-Golem Lihzahrd Basalt & Molten-Amber 2.5D Slash Shader (Tectonic Monolith — Tier 6).
// Heavy carved-stone outer sweep, jagged glowing magma-amber fault veins, granular rock dust,
// and blazing solar-gold razor edge — supports ANY 2.5D plane (horizontal, diagonal, vertical)!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the slash / crescent center
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of arc (2.2..6.20)
float uEllipseRot;    // 2.5D plane tilt rotation in radians
float uScaleY;        // 2.5D perspective squash (0.30..1.0)
float uHeat;          // 0..1 molten amber fissure intensity
float uSeed;

float3 uBasaltDark;   // Deep dark carved temple basalt
float3 uEarthOchre;   // Weathered bronze-ochre dust & stone facet
float3 uMagmaAmber;   // Blazing molten amber-orange seismic fault lines
float3 uSolarCore;    // Incandescent solar-gold cutting rim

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
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.08;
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
    float2 p = coords * 2.0 - 1.0;

    // 1. Inverse 2.5D plane projection
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.24, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.02 || r <= 0.16)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 2. Seamless angular wrap from leading edge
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
    float tailEnv = smoothstep(1.02, 0.52, safeFrac) * pow(saturate(1.0 - safeFrac * 0.55), 0.90);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 3. Fractured basalt rock & seismic magma vein noise
    float uStream = safeFrac * 6.4 - t * 4.6 + uSeed;
    float vRad = r * 7.2;
    float rock = Fbm3(float2(uStream, vRad));
    float crackRaw = abs(Fbm3(float2(uStream * 1.45 + rock * 1.8, vRad * 1.45 - rock * 1.4)) * 2.0 - 1.0);
    float magmaVeins = pow(saturate(1.0 - crackRaw * 3.8), 2.15) * (0.70 + 0.55 * heat);

    // 4. Broad colossal stone-blade band profile
    float widthPinch = lerp(0.22, 1.0, headPinch) * lerp(0.35, 1.0, smoothstep(1.0, 0.30, safeFrac));
    float innerR = lerp(0.90, 0.44, widthPinch) + (rock - 0.5) * 0.20;
    float outerR = 0.985 + (rock - 0.5) * 0.05;
    float band = smoothstep(innerR - 0.05, innerR + 0.07, r) * (1.0 - smoothstep(outerR - 0.04, outerR + 0.015, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 5. Blazing solar-amber razor cutting edge
    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * pow(saturate(1.0 - safeFrac), 1.05);
    float razorRim = exp(-pow((r - 0.935 + (rock - 0.5) * 0.025) / lerp(0.012, 0.032, widthPinch), 2.0)) * edgeEnv;
    float innerGlow = exp(-pow((r - 0.86) / 0.095, 2.0)) * edgeEnv * 0.72;

    // 6. Earthen basalt -> bronze dust -> molten magma veins -> solar-gold edge
    float3 col = lerp(uBasaltDark, uEarthOchre, smoothstep(0.28, 0.74, rock) * 0.78);
    col = lerp(col, uMagmaAmber, saturate(magmaVeins * 1.15 + innerGlow * (0.65 + 0.35 * heat)));
    col += uSolarCore * (razorRim * (1.25 + 0.35 * heat) + magmaVeins * magmaVeins * 0.65);

    float alpha = saturate(max(band * (0.86 + 0.14 * rock), razorRim * 0.98)) * arcEnv * op;
    return float4(saturate(col) * alpha, alpha);
}

technique TectonicSlash25D
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
