// ULTIMATE Post-Signus Shadow-Crimson & Dark-Violet Odachi Slash (Eclipse of the Envoy v90_1 — Tier 8).
// Rich shadow-crimson and deep dark-violet body transitioning smoothly into pitch-black umbral shadow at the tail,
// framed by a dense dark-violet shadow rim with jagged purple lightning crackling along the cutting edge.
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCurrentAngle;
float uSwingDir;
float uArcLength;
float uEllipseRot;
float uScaleY;
float uSurge;
float uShadowEcho;
float uSeed;

float3 uPitchBlack;
float3 uShadowBase;
float3 uDarkViolet;
float3 uShadowCrimson;
float3 uCrimsonVein;
float3 uPurpleBolt;
float3 uBoltCore;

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
    float surge = saturate(uSurge);
    float echo = saturate(uShadowEcho);

    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.84, 0.99, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = qNorm * 1.06;
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.24, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.055 || r <= 0.10)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.24, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.03 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.035, 0.065, arcFrac);
    float headPinch = smoothstep(-0.02, 0.14, arcFrac);
    float tailEnv = smoothstep(1.02, 0.14, safeFrac);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 5.4 + t * 2.6 + uSeed;
    float vRad = r * 5.0;
    float n1 = Fbm3(float2(uStream * 0.85, vRad * 0.85));
    float n2 = Fbm3(float2(uStream * 1.85 + n1 * 2.3, vRad * 1.85 - n1 * 2.0));

    float widthPinch = lerp(0.22, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.16, safeFrac));
    float inR = lerp(0.85, 0.28, widthPinch) + (n1 - 0.5) * 0.24;
    float outR = 0.92 + (n2 - 0.5) * 0.052;
    float band = smoothstep(inR - 0.06, inR + 0.10, r) * (1.0 - smoothstep(outR - 0.035, outR + 0.028, r));

    // Smooth black umbral shadow takeover toward the tail of the slash!
    float tailBlack = smoothstep(0.30, 0.82, safeFrac);

    // Dense dark-violet shadow rim running along the outer cutting edge
    float edgeEnv = smoothstep(-0.01, 0.075, arcFrac) * saturate(1.0 - safeFrac * 0.65);
    float dRimV = (r - (outR - 0.016)) / 0.042;
    float rimDarkV = exp(-(dRimV * dRimV)) * edgeEnv;

    // Crackling purple lightning filament racing along the dark-violet edge!
    float tSnap = floor(t * 18.0) * 1.37;
    float boltOff = (Fbm3(float2(uStream * 3.8 + tSnap, vRad * 1.6)) - 0.5) * 0.068;
    float dBolt = (r - (outR - 0.022 + boltOff)) / (0.011 + 0.003 * surge);
    float rimBolt = exp(-(dBolt * dBolt)) * edgeEnv * (1.0 - tailBlack * 0.55) * (1.0 - echo * 0.35);

    // Secondary thinner branching purple spark near the leading edge
    float bolt2Off = (Fbm3(float2(uStream * 5.2 - tSnap * 0.8, vRad * 2.2 + 7.1)) - 0.5) * 0.092;
    float dBolt2 = (r - (outR - 0.048 + bolt2Off)) / 0.008;
    float rimBolt2 = exp(-(dBolt2 * dBolt2)) * edgeEnv * saturate(1.0 - safeFrac * 1.6) * (0.65 + 0.35 * surge);

    // Rich dark shadow-crimson veins inside the body (fading cleanly into black shadow at tail)
    float veinN = abs(Fbm3(float2(uStream * 1.7 + 2.1, vRad * 2.3 + n1 * 2.5)) * 2.0 - 1.0);
    float vS = veinN * 16.0;
    float vein = exp(-(vS * vS)) * band * (1.0 - tailBlack * 0.75);

    // Color synthesis: deep shadow-crimson + dark violet -> pitch-black umbral tail!
    float fogB = smoothstep(0.15, 0.82, n1 * 0.52 + n2 * 0.48);
    float3 col = lerp(uShadowBase, uShadowCrimson, saturate(0.24 + 0.84 * n1));
    col = lerp(col, uDarkViolet, saturate(smoothstep(0.35, 0.80, n2) * 0.64));
    col = lerp(col, uPitchBlack, tailBlack * 0.92);
    // Dark-violet shadow rim along the outer cutting edge
    col = lerp(col, uDarkViolet * 0.88, rimDarkV * 0.72 * (1.0 - tailBlack * 0.45));
    // Crimson veins + purple lightning arcs along the edge
    col += uCrimsonVein * (vein * (0.86 - 0.25 * echo));
    col += uPurpleBolt * (rimBolt * (1.18 + 0.22 * surge) + rimBolt2 * 0.95);
    col += uBoltCore * ((rimBolt * rimBolt) * 0.82 + (rimBolt2 * rimBolt2) * 0.55);

    float bodyA = band * lerp(0.56, 0.92, fogB);
    float alpha = saturate(max(bodyA, max(rimDarkV * 0.90, max(rimBolt * 0.98, rimBolt2 * 0.86)))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SignusEclipseSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
