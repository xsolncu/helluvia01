// ULTIMATE Deep-Blue & Burgundy Cosmic Blowback / Black-Hole Spit Shader (Ceaseless Maw — Tier 8).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress;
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

float2 EjectedMiniConstellation(float2 uv, float scale, float t, float seed)
{
    float2 g = uv * scale;
    float2 c = floor(g);
    float2 f = g - c;

    float h1 = Hash21(c + float2(seed, seed * 1.37));
    float h2 = Hash21(c + float2(19.7 + seed, 7.3));
    float2 mp = float2(0.16 + 0.68 * frac(h2 * 13.7), 0.16 + 0.68 * frac(h1 * 29.3));
    float micro = exp(-dot(f - mp, f - mp) * 1800.0) * (0.62 + 0.38 * sin(t * 9.5 + h1 * 55.0)) * 0.78;
    if (h1 <= 0.36)
        return float2(0.0, micro);

    float sR, cR;
    sincos(h2 * 6.2831853, sR, cR);

    float2 b0 = float2(-0.28, -0.14) + (frac(h1 * float2(17.13, 31.71)) - 0.5) * 0.15;
    float2 b1 = float2(-0.06,  0.14) + (frac(h2 * float2(23.47, 47.29)) - 0.5) * 0.15;
    float2 b2 = float2( 0.16, -0.10) + (frac((h1 + h2) * float2(13.91, 37.53)) - 0.5) * 0.15;
    float2 b3 = float2( 0.32,  0.15) + (frac((h1 * 1.7 + h2) * float2(29.17, 19.63)) - 0.5) * 0.14;

    float2 s0 = 0.5 + float2(b0.x * cR - b0.y * sR, b0.x * sR + b0.y * cR);
    float2 s1 = 0.5 + float2(b1.x * cR - b1.y * sR, b1.x * sR + b1.y * cR);
    float2 s2 = 0.5 + float2(b2.x * cR - b2.y * sR, b2.x * sR + b2.y * cR);
    float2 s3 = 0.5 + float2(b3.x * cR - b3.y * sR, b3.x * sR + b3.y * cR);

    float dL = min(SegDist(f, s0, s1), min(SegDist(f, s1, s2), SegDist(f, s2, s3)));
    float dLn = dL / 0.012;
    float lines = exp(-(dLn * dLn)) * 0.58;

    float tw0 = 0.72 + 0.28 * sin(t * 7.2 + h1 * 23.1);
    float tw1 = 0.72 + 0.28 * sin(t * 8.1 + h2 * 41.7 + 1.4);
    float tw2 = 0.72 + 0.28 * sin(t * 6.8 + h1 * 19.3 + 2.8);
    float tw3 = 0.72 + 0.28 * sin(t * 7.6 + h2 * 33.9 + 4.1);
    float stars = max(max(Star4At(f, s0, 0.105, tw0), Star4At(f, s1, 0.132, tw1)), max(Star4At(f, s2, 0.122, tw2), Star4At(f, s3, 0.098, tw3)));
    return float2(lines, saturate(max(stars, micro)));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float prog = saturate(uProgress);
    float2 p = coords * 2.0 - 1.0;

    float quadFade = 1.0 - smoothstep(0.84, 0.99, max(abs(p.x), abs(p.y)));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float expP = 1.0 - pow(max(0.0001, 1.0 - prog), 3.2);
    float2 o = float2(p.x + 0.76, p.y);
    float dist = length(o);
    float ang = atan2(o.y, o.x);
    float absAng = abs(ang);

    float maxReach = lerp(0.36, 1.70, expP);
    float halfFan = lerp(0.54, 0.94, expP);
    float angMask = 1.0 - smoothstep(halfFan * 0.54, halfFan, absAng);
    if (angMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float radNorm = dist / max(0.05, maxReach);

    float n1 = Fbm3(float2(dist * 3.8 - expP * 3.6 + uSeed, ang * 3.4));
    float n2 = Fbm3(float2(dist * 7.2 - expP * 5.0 + n1 * 2.2 + uSeed, ang * 6.2 - n1 * 1.8));
    float n3 = Fbm2(float2(dist * 10.8 - expP * 6.0 - n2 * 1.6, ang * 8.8));

    float frontEdge = 1.0 - smoothstep(0.62 + (n1 - 0.5) * 0.34, 1.04 + (n2 - 0.5) * 0.24, radNorm);
    float backHollow = smoothstep(0.03 + prog * 0.26, 0.24 + prog * 0.38, radNorm);
    float dissolve = smoothstep(prog * 1.04 - 0.28, prog * 1.04 + 0.20, n1 * 0.55 + n2 * 0.55);
    float plume = frontEdge * backHollow * angMask * dissolve;
    if (plume <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float fogBillow = smoothstep(0.16, 0.84, n1 * 0.52 + n2 * 0.48);
    float burgundyZone = smoothstep(0.32, 0.72, n2 * 0.65 + (1.0 - n1) * 0.35);
    float saD = (radNorm - (0.80 + (n1 - 0.5) * 0.14)) / 0.044;
    float shockArc = exp(-(saD * saD)) * angMask * saturate(n2 * 1.35) * pow(max(0.0001, 1.0 - prog), 1.45);
    float vB = saturate(1.0 - abs(n3 * 2.0 - 1.0) * 3.1);
    float veins = (vB * vB) * plume;

    float2 ejConst = float2(0.0, 0.0);
    if (plume > 0.01)
    {
        float2 driftUv = float2(p.x - expP * 0.48, p.y * (1.0 - expP * 0.14));
        ejConst = EjectedMiniConstellation(driftUv, 4.8, t, uSeed + 19.3) * plume;
    }

    float3 colBlue = lerp(uAbyssBlack, uDeepBlue, saturate(0.45 + 0.85 * n1));
    colBlue = lerp(colBlue, uSapphireBlue, saturate(smoothstep(0.38, 0.82, n3) * 0.82));
    float3 colBurg = lerp(uAbyssBlack, uDeepWine, saturate(0.48 + 0.70 * fogBillow));
    colBurg = lerp(colBurg, uBurgundyGlow, saturate(smoothstep(0.28, 0.76, n2) * 1.12));

    float3 col = lerp(colBlue, colBurg, burgundyZone);
    col += uSapphireBlue * (veins * 0.45 * (1.0 - burgundyZone));
    col += uHotMagenta * (veins * 0.90 * burgundyZone + shockArc * 1.02 + ejConst.x * 0.62);
    col += uStarCyan * (ejConst.x * 0.68 + ejConst.y * 1.25);
    col += uEventWhite * (shockArc * shockArc * 1.28 + ejConst.y * 1.85 + ejConst.x * 0.45);

    float slowFade = pow(max(0.0001, 1.0 - prog), 1.18);
    float volA = plume * lerp(0.24, 0.82, fogBillow);
    float alpha = saturate(max(volA, max(shockArc * 0.92, max(ejConst.y * 0.99, ejConst.x * 0.74)))) * slowFade * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique CeaselessCosmicEjection
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
