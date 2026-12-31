// ULTIMATE Roaring Solar Dragonfire Slash (Auric Phoenix Lance v91_1 — Tier 9).
// Pure blackbody solar fire (Deep Scorching Red -> Inferno Orange -> Molten Amber -> Blazing Sun Gold),
// billowing turbulent flame tongues, glowing golden embers, ZERO caramel brown, ZERO milky white streaks!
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
float uCrimsonBias;
float uSurge;
float uSeed;

float3 uBloodEmber;
float3 uRedFire;
float3 uInfernoOrange;
float3 uSolarGold;
float3 uSunCrest;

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
    float crim = saturate(uCrimsonBias);
    float surge = saturate(uSurge);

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
    float headEnv = smoothstep(-0.035, 0.062, arcFrac);
    float headPinch = smoothstep(-0.02, 0.13, arcFrac);
    float tailEnv = smoothstep(1.02, 0.12, safeFrac);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 6.4 + t * 4.0 + uSeed;
    float vRad = r * 5.8 - t * 2.8;
    float n1 = Fbm3(float2(uStream * 0.90, vRad * 0.90));
    float n2 = Fbm3(float2(uStream * 1.90 + n1 * 2.6, vRad * 1.90 - n1 * 2.2));
    float n3 = Fbm3(float2(uStream * 3.60 - n2 * 1.8, vRad * 3.20 + n1 * 1.9));

    float flameLick = (n2 - 0.46) * 0.18 + (n3 - 0.50) * 0.10;
    float widthPinch = lerp(0.26, 1.0, headPinch) * lerp(0.34, 1.0, smoothstep(1.0, 0.16, safeFrac));
    float inR = lerp(0.83, 0.28, widthPinch) + (n1 - 0.5) * 0.24;
    float outR = 0.88 + flameLick;
    float band = smoothstep(inR - 0.06, inR + 0.09, r) * (1.0 - smoothstep(outR - 0.045, outR + 0.035, r));

    float radPos = saturate((r - inR) / max(0.08, outR - inR));
    float leadHeat = saturate(1.0 - safeFrac * 0.58);
    float flameTurb = saturate(n2 * 0.65 + n3 * 0.42 - 0.12);

    float edgeEnv = smoothstep(-0.01, 0.072, arcFrac) * saturate(1.0 - safeFrac * 0.70);
    float dCrest = (r - (outR - 0.020)) / 0.030;
    float flameCrest = exp(-(dCrest * dCrest)) * edgeEnv * (0.76 + 0.54 * n3);

    float cinder = smoothstep(0.72, 0.90, n3) * band * (0.55 + 0.45 * leadHeat);

    float h = saturate(radPos * 0.54 + flameTurb * 0.56 + flameCrest * (0.46 + 0.12 * surge) + lerp(0.14, -0.06, crim) - 0.14) * (0.64 + 0.36 * leadHeat);
    float3 col = lerp(uBloodEmber, uRedFire, smoothstep(0.00, 0.28, h));
    col = lerp(col, uInfernoOrange, smoothstep(0.22, 0.54, h));
    col = lerp(col, uSolarGold, smoothstep(0.48, 0.78, h));
    col = lerp(col, uSunCrest, smoothstep(0.74, 0.96, h));
    col += uSunCrest * (cinder * 0.70 + flameCrest * 0.48);

    float flameA = band * smoothstep(0.10, 0.62, n1 * 0.40 + n2 * 0.60);
    float alpha = saturate(max(flameA * 0.92, flameCrest * 0.98)) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique YharonPhoenixSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
