// Dedicated Rising Solar Fire & Glowing Ember Corrosion Dissolve Shader (Auric Phoenix Lance v91_1 — PostDrawTiles).
// Pure saturated red-orange-gold fire dissolving into rising embers (ZERO caramel, ZERO milky white streaks).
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
float uDissolve01;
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

float Fbm2(float2 p)
{
    float v = 0.62 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.38 * Noise2D(p);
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
    float diss = saturate(uDissolve01);
    float crim = saturate(uCrimsonBias);

    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.82, 0.99, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 pRaw = qNorm * 1.24;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;

    float ax = (Fbm2(pRaw * 2.4 + float2(uSeed, -t * 0.50)) - 0.5) * 2.4;
    float ay = (Fbm2(pRaw * 2.4 + float2(17.4, uSeed + t * 0.45)) - 0.5) * 2.4;
    float2 adv = float2(ax * 0.30, ay * 0.30 + 0.20) * diss;

    float2 p = pRaw + adv;
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.24, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.20 || r <= 0.05)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.24, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.12 || arcFrac < -0.14)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.04 - diss * 0.12, lerp(0.08, 0.22, diss), arcFrac);
    float headPinch = smoothstep(-0.02, 0.13, arcFrac);
    float tailEnv = smoothstep(1.02 + diss * 0.12, 0.14, safeFrac);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 6.0 + t * 3.0 + uSeed;
    float vRad = r * 5.4 - t * 2.0;
    float n1 = Fbm3(float2(uStream * 0.90, vRad * 0.90));
    float n2 = Fbm2(float2(uStream * 1.85 + n1 * 2.2, vRad * 1.85 - n1 * 1.9));

    float rimBreak = (Noise2D(float2(worldAng * 4.4 + uSeed, r * 3.8 - diss * 2.2)) - 0.5) * 2.4;
    float widthPinch = lerp(0.26, 1.0, headPinch) * lerp(0.34, 1.0, smoothstep(1.0, 0.16, safeFrac));
    float inR = lerp(0.83, 0.28, widthPinch) - diss * 0.16 + (n1 - 0.5) * 0.22 + rimBreak * (0.24 * diss);
    float outR = 0.89 + (n2 - 0.5) * 0.08 + rimBreak * (0.26 * diss);
    float edgeSoft = lerp(0.055, 0.16, diss);
    float band = smoothstep(inR - edgeSoft, inR + edgeSoft + 0.04, r) * (1.0 - smoothstep(outR - edgeSoft, outR + 0.02 + diss * 0.08, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float corLo = Fbm2(pRaw * 2.8 + adv * 1.1 + float2(uSeed, -diss * 0.95));
    float corHi = Noise2D(pRaw * 7.8 + float2(-adv.y * 1.4 + 13.1, adv.x * 1.4 + uSeed));
    float corVal = saturate(((corLo * 0.64 + corHi * 0.36) - 0.22) / 0.56);
    float corThresh = diss * 1.12 + safeFrac * 0.14 * diss;

    float eatenMask = smoothstep(corThresh - 0.095, corThresh + 0.095, corVal);
    float emberEdge = smoothstep(corThresh - 0.19, corThresh + 0.04, corVal) * (1.0 - eatenMask) * smoothstep(0.02, 0.16, diss) * 0.56;
    float survival = max(eatenMask, emberEdge);
    if (survival <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float radPos = saturate((r - inR) / max(0.08, outR - inR));
    float ck = saturate(1.0 - diss * 2.2);
    float crestKeep = ck * sqrt(ck);
    float rimD = (r - (outR - 0.018)) / lerp(0.020, 0.042, widthPinch);
    float outerRim = exp(-(rimD * rimD)) * smoothstep(-0.01, 0.08, arcFrac) * saturate(1.0 - safeFrac * 0.76) * crestKeep * eatenMask;

    float h = saturate(radPos * 0.50 + n2 * 0.52 + outerRim * 0.44 + lerp(0.10, -0.06, crim) - diss * 0.30);
    float3 col = lerp(uBloodEmber, uRedFire, smoothstep(0.00, 0.30, h));
    col = lerp(col, uInfernoOrange, smoothstep(0.24, 0.56, h));
    col = lerp(col, uSolarGold, smoothstep(0.50, 0.80, h));
    col += uSunCrest * (outerRim * 0.58 + emberEdge * 0.75);

    float flameA = band * survival * smoothstep(0.10, 0.66, n1 * 0.44 + n2 * 0.56);
    float alpha = saturate(max(flameA * 0.88, outerRim * 0.90)) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique YharonPhoenixSlashDissolve
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
