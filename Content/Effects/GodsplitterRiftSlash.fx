// ULTIMATE Clean Post-Devourer of Gods Cosmilite Rift Slash Shader (Aetherial Godsplitter v88_1 — Tier 8).
// Deep void-indigo & royal cosmilite-violet dimensional body, smooth chromatic Magenta/Cyan razor cutting rim,
// organic jagged dimensional rift fractures, and floating crystalline diamond sparks (ZERO grid, ZERO blocky steps).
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
float uColorBias;     // 0.0 = Magenta (Right), 1.0 = Cyan (Left), 0.5 = Dual
float uWhipMode;      // 0.0 = Normal, 1.0 = Twin Segment Whip overdriven
float uSeed;

float3 uVoidIndigo;
float3 uCosmiliteViol;
float3 uDogMagenta;
float3 uDogCyan;
float3 uHotCore;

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
    float whip = saturate(uWhipMode);
    float bias = saturate(uColorBias);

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
    float tailEnv = smoothstep(1.02, 0.28, safeFrac) * sqrt(saturate(1.0 - safeFrac * 0.45));
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 4.8 + t * 2.3 + uSeed;
    float vRad = r * 5.2;
    float n1 = Fbm3(float2(uStream * 0.85, vRad * 0.85));
    float n2 = Fbm3(float2(uStream * 1.70 + n1 * 2.2, vRad * 1.70 - n1 * 1.8));

    float widthPinch = lerp(0.22, 1.0, headPinch) * lerp(0.30, 1.0, smoothstep(1.0, 0.22, safeFrac));
    float inR = lerp(0.86, 0.30 - whip * 0.05, widthPinch) + (n1 - 0.5) * 0.22 + (n2 - 0.5) * 0.09;
    float outR = 0.92 + (n2 - 0.5) * 0.042;
    float band = smoothstep(inR - 0.055, inR + 0.10, r) * (1.0 - smoothstep(outR - 0.04, outR + 0.02, r));

    // Organic jagged dimensional rift fractures (ridged FBM — NO wireframe grid!)
    float tSnap = floor(t * 14.0) * 1.43;
    float crackN = abs(Fbm3(float2(uStream * 1.90 + tSnap * 0.15, vRad * 2.40 + n1 * 2.6)) * 2.0 - 1.0);
    float cS = crackN * 19.0;
    float crack = exp(-(cS * cS)) * band;
    float cgS = crackN * 5.5;
    float crackGlow = exp(-(cgS * cgS)) * band;

    float crack2N = abs(Fbm2(float2(uStream * 3.50 - n2 * 2.1, vRad * 4.20 + n1 * 2.0)) * 2.0 - 1.0);
    float c2S = crack2N * 23.0;
    float crackSub = exp(-(c2S * c2S)) * band * smoothstep(0.28, 0.78, n2);

    // Smooth chromatic DoG Magenta / Cyan split along the razor cutting rim!
    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * saturate(1.0 - safeFrac * 0.82);
    float dRimOuter = (r - (outR - 0.010)) / (0.022 + 0.008 * whip);
    float dRimInner = (r - (outR - 0.042)) / 0.028;
    float dRimCore  = (r - (outR - 0.018)) / 0.012;
    float rimOuter = exp(-(dRimOuter * dRimOuter)) * edgeEnv;
    float rimInner = exp(-(dRimInner * dRimInner)) * edgeEnv;
    float rimCore  = exp(-(dRimCore * dRimCore)) * edgeEnv;

    // Sparkling cosmilite diamond micro-dust inside the rift body
    float2 gCell = float2(uStream * 2.6, vRad * 2.6);
    float2 cId = floor(gCell);
    float2 cLoc = frac(gCell) - 0.5;
    float hs = Hash21(cId + float2(4.1 + uSeed, 8.7));
    float dDia = (abs(cLoc.x) + abs(cLoc.y)) * 7.5;
    float sparks = step(0.78, hs) * exp(-(dDia * dDia)) * band;

    float3 primaryHue = lerp(uDogMagenta, uDogCyan, bias);
    float3 secondaryHue = lerp(uDogCyan, uDogMagenta, bias);

    float fogBillow = smoothstep(0.18, 0.84, n1 * 0.55 + n2 * 0.45);
    float3 col = lerp(uVoidIndigo, uCosmiliteViol, saturate(0.45 + 0.85 * n1));
    col = lerp(col, primaryHue, saturate(smoothstep(0.32, 0.76, n2) * 0.74));
    col += secondaryHue * (crackGlow * (0.82 + 0.25 * whip) + rimInner * 1.05 + sparks * 0.85);
    col += primaryHue * (rimOuter * (1.28 + 0.20 * whip) + crack * 0.60 + crackSub * 0.85);
    col += uHotCore * (rimCore * 1.45 + crack * 1.35 + crackSub * 0.90 + sparks * 1.45);

    float varOpacity = lerp(0.40, 0.88, fogBillow);
    float rimA = max(rimOuter * 0.95, max(rimInner * 0.84, rimCore * 0.98));
    float detailA = max(crack * 0.98, max(crackSub * 0.88, sparks * 0.94));
    float alpha = saturate(max(band * varOpacity, max(rimA, detailA))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique GodsplitterRiftSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
