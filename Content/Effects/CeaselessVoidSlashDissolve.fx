// ULTIMATE Dedicated Corrosion & Turbulent Mist Scattering Shader (Ceaseless Maw — Tier 8).
// Dedicated purely for finished slash afterglows: eats organic holes straight through the nebula,
// shatters the crescent silhouette via turbulent eddy advection & rim noise, and disperses the
// surviving dark-blue & burgundy clouds + mini-constellations into shapeless cosmic mist —
// with ZERO white burn-flash and ZERO uniform scale+opacity fading!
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
float uRiftIntensity;
float uDissolve01;    // 0 -> 1 smooth corrosion & turbulent scatter into shapeless cosmic mist
float uSeed;

float3 uAbyssBlack;
float3 uDeepBlue;
float3 uSapphireBlue;
float3 uDeepWine;
float3 uBurgundyGlow;
float3 uHotMagenta;
float3 uStarCyan;
float3 uEventWhite;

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

float SegDist(float2 p, float2 a, float2 b)
{
    float2 pa = p - a;
    float2 ba = b - a;
    float h = saturate(dot(pa, ba) / max(0.0001, dot(ba, ba)));
    return length(pa - ba * h);
}

float Star4At(float2 f, float2 pos, float sz, float tw)
{
    float2 a = abs(f - pos) / max(0.01, sz);
    float sp = max(exp(-a.y * 8.2) * exp(-a.x * 1.45), exp(-a.x * 8.2) * exp(-a.y * 1.45));
    float dia = exp(-(a.x + a.y) * 3.4);
    float core = exp(-dot(a, a) * 4.5);
    return saturate(max(max(sp, dia), core)) * tw;
}

float2 MiniConstellation4(float2 uv, float scale, float t, float seed)
{
    float2 g = uv * scale;
    float2 c = floor(g);
    float2 f = g - c;

    float h1 = Hash21(c + float2(seed, seed * 1.37));
    float h2 = Hash21(c + float2(19.7 + seed, 7.3));

    float2 mp = float2(0.16 + 0.68 * frac(h2 * 13.7), 0.16 + 0.68 * frac(h1 * 29.3));
    float micro = exp(-dot(f - mp, f - mp) * 1900.0) * (0.62 + 0.38 * sin(t * 9.5 + h1 * 55.0)) * 0.78;
    if (h1 <= 0.36)
        return float2(0.0, micro);

    float sR, cR;
    sincos(h2 * 6.2831853, sR, cR);

    float2 b0 = float2(-0.30, -0.14) + (frac(h1 * float2(17.13, 31.71)) - 0.5) * 0.15;
    float2 b1 = float2(-0.08,  0.14) + (frac(h2 * float2(23.47, 47.29)) - 0.5) * 0.15;
    float2 b2 = float2( 0.14, -0.10) + (frac((h1 + h2) * float2(13.91, 37.53)) - 0.5) * 0.15;
    float2 b3 = float2( 0.32,  0.16) + (frac((h1 * 1.7 + h2) * float2(29.17, 19.63)) - 0.5) * 0.14;

    float2 s0 = 0.5 + float2(b0.x * cR - b0.y * sR, b0.x * sR + b0.y * cR);
    float2 s1 = 0.5 + float2(b1.x * cR - b1.y * sR, b1.x * sR + b1.y * cR);
    float2 s2 = 0.5 + float2(b2.x * cR - b2.y * sR, b2.x * sR + b2.y * cR);
    float2 s3 = 0.5 + float2(b3.x * cR - b3.y * sR, b3.x * sR + b3.y * cR);

    float dL = min(SegDist(f, s0, s1), min(SegDist(f, s1, s2), SegDist(f, s2, s3)));
    float dLn = dL / 0.011;
    float lines = exp(-(dLn * dLn)) * 0.58;

    float tw0 = 0.72 + 0.28 * sin(t * 7.2 + h1 * 23.1);
    float tw1 = 0.72 + 0.28 * sin(t * 8.1 + h2 * 41.7 + 1.4);
    float tw2 = 0.72 + 0.28 * sin(t * 6.8 + h1 * 19.3 + 2.8);
    float tw3 = 0.72 + 0.28 * sin(t * 7.6 + h2 * 33.9 + 4.1);

    float stars = max(
        max(Star4At(f, s0, 0.105, tw0), Star4At(f, s1, 0.132, tw1)),
        max(Star4At(f, s2, 0.122, tw2), Star4At(f, s3, 0.098, tw3))
    );
    return float2(lines, saturate(max(stars, micro)));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float rift = saturate(uRiftIntensity);
    float diss = saturate(uDissolve01);

    // Fixed 1.24x padded UV space (matches diam = radiusPx * 2.12f * 1.24f pixel-for-pixel at diss = 0!)
    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.82, 0.99, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 pRaw = qNorm * 1.24;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;

    // 1. Continuous turbulent eddy scattering & tangential wind shear (zero branching on diss!)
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

    float uStream = safeFrac * 4.6 + t * 2.0 + uSeed;
    float vRad = r * 5.4;
    float n1 = Fbm3(float2(uStream * 0.80, vRad * 0.80));
    float n2 = Fbm2(float2(uStream * 1.60 + n1 * 2.2, vRad * 1.60 - n1 * 1.9));
    float n3 = Noise2D(float2(uStream * 2.85 - n2 * 1.5 + 7.1, vRad * 2.65 + n1 * 1.3));

    // Shatter the smooth circular inner/outer borders as diss rises
    float rimBreak = (Noise2D(float2(worldAng * 4.2 + uSeed, r * 3.8 - diss * 2.2)) - 0.5) * 2.6;
    float widthPinch = lerp(0.20, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.25, safeFrac));
    float inR = lerp(0.88, 0.32, widthPinch) - diss * 0.18 + (n1 - 0.5) * 0.26 + rimBreak * (0.26 * diss);
    float outR = 0.96 + (n2 - 0.5) * 0.055 + rimBreak * (0.28 * diss);
    float edgeSoft = lerp(0.055, 0.16, diss);
    float band = smoothstep(inR - edgeSoft, inR + edgeSoft + 0.04, r) * (1.0 - smoothstep(outR - edgeSoft, outR + 0.02 + diss * 0.08, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 2. PURE DARK COSMIC CORROSION (eats clean organic holes -> ZERO white burn flash!)
    float corLo = Fbm2(pRaw * 2.7 + adv * 1.2 + float2(uSeed, -diss * 0.8));
    float corHi = Noise2D(pRaw * 7.6 + float2(-adv.y * 1.6 + 13.1, adv.x * 1.6 + uSeed));
    float corVal = saturate(((corLo * 0.65 + corHi * 0.35) - 0.22) / 0.56);
    float corThresh = diss * 1.14 + safeFrac * 0.14 * diss;

    float eatenMask = smoothstep(corThresh - 0.10, corThresh + 0.10, corVal);
    // Soft darkened misty fringe around eaten holes (no bright flash, pure wispy smoke!)
    float mistHalo = smoothstep(corThresh - 0.20, corThresh + 0.04, corVal) * (1.0 - eatenMask) * smoothstep(0.02, 0.18, diss) * 0.42;
    float survival = max(eatenMask, mistHalo);
    if (survival <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float fogBillow = smoothstep(0.18, 0.84, n1 * 0.54 + n2 * 0.46);
    float burgundyZone = smoothstep(0.32, 0.72, n2 * 0.65 + (1.0 - n1) * 0.35);
    float bluePocket = 1.0 - burgundyZone;

    // Mini-constellations stay strictly inside surviving mist islands and softly fade with them!
    float constMask = band * eatenMask * smoothstep(inR + 0.01, inR + 0.09, r) * (1.0 - smoothstep(outR - 0.04, outR, r));
    float2 nearConst = float2(0.0, 0.0);
    if (constMask > 0.015)
        nearConst = MiniConstellation4(p * 0.96 + float2(-t * 0.012, t * 0.008), 4.6, t, uSeed + 11.7) * constMask;

    // Sharp cutting crest melts away quickly so the slash ceases to look like a rigid crescent!
    float ck = saturate(1.0 - diss * 2.6);
    float crestKeep = ck * sqrt(ck);
    float wBase = saturate(1.0 - abs(n3 * 2.0 - 1.0) * 2.9);
    float wisps = (wBase * wBase) * band * eatenMask * (1.0 - diss * 0.45);
    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * saturate(1.0 - safeFrac * 0.84);
    float rimD = (r - (outR - 0.036 + (n1 - 0.5) * 0.022)) / lerp(0.013, 0.034, widthPinch);
    float outerRim = exp(-(rimD * rimD)) * edgeEnv * crestKeep * eatenMask;

    float3 colBlue = lerp(uAbyssBlack, uDeepBlue, saturate(0.45 + 0.85 * n1));
    colBlue = lerp(colBlue, uSapphireBlue, saturate(smoothstep(0.38, 0.82, n3) * 0.82));

    float3 colBurg = lerp(uAbyssBlack, uDeepWine, saturate(0.50 + 0.72 * fogBillow));
    colBurg = lerp(colBurg, uBurgundyGlow, saturate(smoothstep(0.28, 0.76, n2) * 1.05));

    // Gently cools into darker midnight-burgundy smoke as it scatters (NEVER flashes white!)
    float3 col = lerp(colBlue, colBurg, burgundyZone) * (1.0 - diss * 0.25);
    col += uSapphireBlue * (wisps * 0.42 * bluePocket);
    col += uHotMagenta * (wisps * (0.70 + 0.18 * rift) * burgundyZone + outerRim * 0.88);

    float starFade = 1.0 - diss * 0.45;
    col += uStarCyan * (nearConst.x * 0.45 * starFade);
    col += uHotMagenta * (nearConst.x * 0.55 * starFade);
    col += uEventWhite * (outerRim * outerRim * 1.15 + nearConst.y * 1.75 * starFade + nearConst.x * 0.40 * starFade);

    float volBodyA = band * survival * lerp(0.26, 0.80, fogBillow) * 0.86;
    float constA = max(nearConst.y * 0.98, nearConst.x * 0.72) * starFade;
    float alpha = saturate(max(volBodyA, max(outerRim * 0.90, constA))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique CeaselessVoidSlashDissolve
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
