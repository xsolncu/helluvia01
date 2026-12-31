// Dedicated Rising Ectoplasm & Spirit-Fire Evaporation Shader for Poltergeist Severance (PostDrawTiles).
// Gently drifts upward like haunting spirit smoke while organic FBM holes corrode the slash cleanly.
// Standard MainPS signature, ZERO uMode, ZERO pow(), ZERO white blowout.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCurrentAngle;
float uSwingDir;
float uArcLength;
float uEllipseRot;
float uScaleY;
float uPhase01;
float uDissolve01;
float uSeed;

float3 uAbyssDark;
float3 uDeepTeal;
float3 uDeepBlood;
float3 uSpectralCyan;
float3 uBloodCrimson;
float3 uGhostWhite;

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
    float phase = saturate(uPhase01);

    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.82, 0.99, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 pRaw = qNorm * 1.24;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;

    // Ethereal upward-rising ghost-flame curl + soft smoke turbulence
    float ax = (Fbm2(pRaw * 2.3 + float2(uSeed, -t * 0.45)) - 0.5) * 2.4;
    float ay = (Fbm2(pRaw * 2.3 + float2(17.4, uSeed + t * 0.40)) - 0.5) * 2.4;
    float2 adv = float2(ax * 0.30, ay * 0.30 + 0.16) * diss;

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
    float headPinch = smoothstep(-0.02, 0.15, arcFrac);
    float tailEnv = smoothstep(1.02 + diss * 0.12, 0.28, safeFrac) * sqrt(saturate(1.0 - safeFrac * 0.44));
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 5.2 + t * 2.2 + uSeed;
    float vRad = r * 5.0;
    float n1 = Fbm3(float2(uStream * 0.85, vRad * 0.85));
    float n2 = Fbm2(float2(uStream * 1.75 + n1 * 2.1, vRad * 1.75 - n1 * 1.8));

    float rimBreak = (Noise2D(float2(worldAng * 4.2 + uSeed, r * 3.8 - diss * 2.0)) - 0.5) * 2.4;
    float widthPinch = lerp(0.22, 1.0, headPinch) * lerp(0.30, 1.0, smoothstep(1.0, 0.22, safeFrac));
    float inR = lerp(0.85, 0.29, widthPinch) - diss * 0.16 + (n1 - 0.5) * 0.22 + rimBreak * (0.24 * diss);
    float outR = 0.91 + (n2 - 0.5) * 0.045 + rimBreak * (0.26 * diss);
    float edgeSoft = lerp(0.055, 0.16, diss);
    float band = smoothstep(inR - edgeSoft, inR + edgeSoft + 0.04, r) * (1.0 - smoothstep(outR - edgeSoft, outR + 0.02 + diss * 0.08, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float corLo = Fbm2(pRaw * 2.8 + adv * 1.1 + float2(uSeed, -diss * 0.9));
    float corHi = Noise2D(pRaw * 7.8 + float2(-adv.y * 1.4 + 13.1, adv.x * 1.4 + uSeed));
    float corVal = saturate(((corLo * 0.64 + corHi * 0.36) - 0.22) / 0.56);
    float corThresh = diss * 1.12 + safeFrac * 0.14 * diss;

    float eatenMask = smoothstep(corThresh - 0.095, corThresh + 0.095, corVal);
    float mistHalo = smoothstep(corThresh - 0.19, corThresh + 0.04, corVal) * (1.0 - eatenMask) * smoothstep(0.02, 0.16, diss) * 0.44;
    float survival = max(eatenMask, mistHalo);
    if (survival <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float3 darkHue = lerp(uDeepTeal, uDeepBlood, phase);
    float3 priHue = lerp(uSpectralCyan, uBloodCrimson, phase);
    float3 secHue = lerp(uBloodCrimson, uSpectralCyan, phase);

    float fogB = smoothstep(0.18, 0.84, n1 * 0.55 + n2 * 0.45);
    float ck = saturate(1.0 - diss * 2.4);
    float crestKeep = ck * sqrt(ck);
    float rimD = (r - (outR - 0.012)) / lerp(0.016, 0.036, widthPinch);
    float outerRim = exp(-(rimD * rimD)) * smoothstep(-0.01, 0.08, arcFrac) * saturate(1.0 - safeFrac * 0.82) * crestKeep * eatenMask;

    float3 col = lerp(uAbyssDark, darkHue, saturate(0.42 + 0.88 * n1));
    col = lerp(col, priHue, saturate(n2 * 0.72 + 0.12)) * (1.0 - diss * 0.22);
    col += secHue * (mistHalo * 0.85 + outerRim * 0.52);
    col += priHue * (outerRim * 0.92);
    col += uGhostWhite * ((outerRim * outerRim) * 0.70);

    float alpha = saturate(max(band * survival * lerp(0.32, 0.84, fogB) * 0.86, outerRim * 0.88)) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique PoltergeistFlameSlashDissolve
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
