// ULTIMATE Post-Polterghast Spectral Ectoplasm & Bloodrage Spirit-Fire Slash (Poltergeist Severance v89 — Tier 8).
// Swirling haunted spectral smoke with licking ghost-flame tongues along the outer rim, curling phantom wisps,
// and seamless dual-phase shifting via uPhase01 (0=Ectoplasm Cyan, 1=Bloodrage Crimson, 0.5=Dual Soulfire).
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
float uPhase01;       // 0.0 = Ectoplasm Cyan, 1.0 = Bloodrage Crimson
float uSurge;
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
    float phase = saturate(uPhase01);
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
    float headEnv = smoothstep(-0.035, 0.075, arcFrac);
    float headPinch = smoothstep(-0.02, 0.15, arcFrac);
    float tailEnv = smoothstep(1.02, 0.26, safeFrac) * sqrt(saturate(1.0 - safeFrac * 0.44));
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 5.2 + t * 2.6 + uSeed;
    float vRad = r * 5.0;
    float n1 = Fbm3(float2(uStream * 0.85, vRad * 0.85));
    float n2 = Fbm3(float2(uStream * 1.75 + n1 * 2.3, vRad * 1.75 - n1 * 2.0));

    // Licking spectral flame tongues dancing along the outer edge!
    float flameLick = (Fbm3(float2(uStream * 2.4 - t * 1.6, vRad * 2.2)) - 0.5) * 0.11;
    float widthPinch = lerp(0.22, 1.0, headPinch) * lerp(0.30, 1.0, smoothstep(1.0, 0.22, safeFrac));
    float inR = lerp(0.85, 0.29, widthPinch) + (n1 - 0.5) * 0.24;
    float outR = 0.91 + flameLick;
    float band = smoothstep(inR - 0.06, inR + 0.10, r) * (1.0 - smoothstep(outR - 0.045, outR + 0.025, r));

    // Ethereal curling soul-wisp ribbons suspended inside the spectral fire
    float wispN = abs(Fbm3(float2(uStream * 1.55 + 2.1, vRad * 2.25 + n1 * 2.5)) * 2.0 - 1.0);
    float wS = wispN * 15.0;
    float wisp = exp(-(wS * wS)) * band;
    float wgS = wispN * 4.8;
    float wispGlow = exp(-(wgS * wgS)) * band;

    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * saturate(1.0 - safeFrac * 0.82);
    float dOut = (r - (outR - 0.012)) / 0.024;
    float dIn  = (r - (outR - 0.048)) / 0.032;
    float dCore = (r - (outR - 0.018)) / 0.012;
    float rimOut = exp(-(dOut * dOut)) * edgeEnv;
    float rimIn  = exp(-(dIn * dIn)) * edgeEnv;
    float rimCore = exp(-(dCore * dCore)) * edgeEnv;

    float3 darkHue = lerp(uDeepTeal, uDeepBlood, phase);
    float3 priHue = lerp(uSpectralCyan, uBloodCrimson, phase);
    float3 secHue = lerp(uBloodCrimson, uSpectralCyan, phase);

    float fogB = smoothstep(0.18, 0.84, n1 * 0.55 + n2 * 0.45);
    float3 col = lerp(uAbyssDark, darkHue, saturate(0.42 + 0.88 * n1));
    col = lerp(col, priHue, saturate(smoothstep(0.32, 0.78, n2) * 0.78));
    col += secHue * (rimIn * (1.05 + 0.20 * surge) + wispGlow * 0.65);
    col += priHue * (rimOut * (1.28 + 0.22 * surge) + wisp * 0.88);
    col += uGhostWhite * (rimCore * 1.45 + wisp * 1.15);

    float alpha = saturate(max(band * lerp(0.38, 0.88, fogB), max(rimOut * 0.95, max(rimIn * 0.84, wisp * 0.95)))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique PoltergeistFlameSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
