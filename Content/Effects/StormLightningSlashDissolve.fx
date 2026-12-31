// ULTIMATE Dedicated Corrosion & Scattering Shader for Storm Lightning Afterglows (Astral Voltbreaker v84).
// Corrodes the storm slash with organic holes & turbulent scatter into drifting deep-cobalt & storm-violet
// fog with flickering white-blue residual arcs — ZERO white burn flash, ZERO scale+opacity ballooning!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCurrentAngle;
float uSwingDir;
float uArcLength;
float uEllipseRot;
float uScaleY;
float uSurge;
float uDissolve01;
float uSeed;

float3 uAbyssNavy;
float3 uDeepCobalt;
float3 uStormViolet;
float3 uSkyAzure;
float3 uWhiteBlue;
float3 uHotWhite;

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
    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.82, 0.99, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 pRaw = qNorm * 1.24;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;

    float ax = (Fbm2(pRaw * 2.2 + float2(uSeed, -t * 0.45)) - 0.5) * 2.8;
    float ay = (Fbm2(pRaw * 2.2 + float2(17.4, uSeed + t * 0.40)) - 0.5) * 2.8;
    float bx = (Noise2D(pRaw * 5.4 + float2(-ay * 0.8 + uSeed, ax * 0.8)) - 0.5) * 2.6;
    float by = (Noise2D(pRaw * 5.4 + float2(9.3, -14.1 + uSeed)) - 0.5) * 2.6;

    float rawLen = max(0.15, length(pRaw));
    float2 tanDir = float2(-pRaw.y, pRaw.x) * (dirSign / rawLen);
    float2 adv = float2(ax * 0.40 + bx * 0.18, ay * 0.40 + by * 0.18) * diss
               - tanDir * (0.16 * diss * (0.5 + 0.5 * ax));

    float2 p = pRaw + adv;
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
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
    if (arcFrac > 1.12 || arcFrac < -0.16)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.04 - diss * 0.14, lerp(0.08, 0.24, diss), arcFrac);
    float headPinch = smoothstep(-0.02, 0.16, arcFrac);
    float tailEnv = smoothstep(1.02 + diss * 0.12, 0.34, safeFrac) * pow(max(0.0001, saturate(1.0 - safeFrac * 0.46)), 0.85);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 4.8 + t * 2.4 + uSeed;
    float vRad = r * 5.6;
    float n1 = Fbm3(float2(uStream * 0.82, vRad * 0.82));
    float n2 = Fbm2(float2(uStream * 1.65 + n1 * 2.2, vRad * 1.65 - n1 * 1.9));

    float rimBreak = (Noise2D(float2(worldAng * 4.2 + uSeed, r * 3.8 - diss * 2.2)) - 0.5) * 2.6;
    float widthPinch = lerp(0.20, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.25, safeFrac));
    float inR = lerp(0.86, 0.30, widthPinch) - diss * 0.18 + (n1 - 0.5) * 0.26 + rimBreak * (0.26 * diss);
    float outR = 0.91 + (n2 - 0.5) * 0.055 + rimBreak * (0.28 * diss);
    float edgeSoft = lerp(0.055, 0.16, diss);
    float band = smoothstep(inR - edgeSoft, inR + edgeSoft + 0.04, r) * (1.0 - smoothstep(outR - edgeSoft, outR + 0.02 + diss * 0.08, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float corLo = Fbm2(pRaw * 2.7 + adv * 1.2 + float2(uSeed, -diss * 0.8));
    float corHi = Noise2D(pRaw * 7.6 + float2(-adv.y * 1.6 + 13.1, adv.x * 1.6 + uSeed));
    float corVal = saturate(((corLo * 0.65 + corHi * 0.35) - 0.22) / 0.56);
    float corThresh = diss * 1.14 + safeFrac * 0.14 * diss;

    float eatenMask = smoothstep(corThresh - 0.10, corThresh + 0.10, corVal);
    float mistHalo = smoothstep(corThresh - 0.20, corThresh + 0.04, corVal) * (1.0 - eatenMask) * smoothstep(0.02, 0.18, diss) * 0.42;
    float survival = max(eatenMask, mistHalo);
    if (survival <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float tSnap = floor(t * 14.0) * 1.73;
    float bmN = abs(Fbm2(float2(uStream * 1.75 + tSnap * 0.21, vRad * 2.35 + n1 * 2.6)) * 2.0 - 1.0);
    float bmS = bmN * 19.5;
    float boltFade = saturate(1.0 - diss * 1.20);
    float boltMain = exp(-(bmS * bmS)) * band * eatenMask * boltFade;
    float biS = bmN * 5.8;
    float boltIllume = exp(-(biS * biS)) * band * eatenMask * boltFade;

    float fogBillow = smoothstep(0.18, 0.84, n1 * 0.54 + n2 * 0.46);
    float violetZone = smoothstep(0.34, 0.74, n2 * 0.65 + (1.0 - n1) * 0.35);

    float ck = saturate(1.0 - diss * 2.4);
    float crestKeep = ck * sqrt(ck);
    float rimD = (r - (outR - 0.01 + (n1 - 0.5) * 0.04)) / lerp(0.014, 0.036, widthPinch);
    float outerRim = exp(-(rimD * rimD)) * smoothstep(-0.01, 0.08, arcFrac) * saturate(1.0 - safeFrac * 0.82) * crestKeep * eatenMask;

    float3 colBlue = lerp(uAbyssNavy, uDeepCobalt, saturate(0.48 + 0.88 * n1));
    float3 colViol = lerp(uAbyssNavy, uStormViolet, saturate(0.42 + 0.82 * fogBillow));
    float3 col = lerp(colBlue, colViol, violetZone) * (1.0 - diss * 0.24);
    col += uSkyAzure * (boltIllume * 0.90 + outerRim * 0.92);
    col += uWhiteBlue * (boltMain * 1.35 + outerRim * 0.80);
    col += uHotWhite * ((boltMain * boltMain) * 1.15 + (outerRim * outerRim) * 0.80);

    float volBodyA = band * survival * lerp(0.28, 0.82, fogBillow) * 0.86;
    float alpha = saturate(max(volBodyA, max(outerRim * 0.90, boltMain * 0.98))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique StormLightningSlashDissolve
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
