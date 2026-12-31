// ULTIMATE Deep-Blue & Burgundy Nebula Spatial Dash Rift with True Mini-Constellations (Ceaseless Maw — Tier 8).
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

float2 RiftMiniConstellation(float2 uv, float scale, float t, float seed)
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
    float stars = max(max(Star4At(f, s0, 0.105, tw0), Star4At(f, s1, 0.130, tw1)), max(Star4At(f, s2, 0.120, tw2), Star4At(f, s3, 0.098, tw3)));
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

    float lenEnv = smoothstep(1.0, 0.72, abs(p.x));
    float edgeFadeY = 1.0 - smoothstep(0.84, 0.99, abs(p.y));
    if (lenEnv <= 0.002 || edgeFadeY <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float endTaper = pow(max(0.0001, saturate(1.0 - p.x * p.x)), 0.72);
    float signY = (p.y >= 0.0) ? 1.0 : -1.0;

    float n1 = Fbm3(float2(p.x * 3.2 + uSeed, p.y * 3.6 - signY * prog * 1.6));
    float n2 = Fbm3(float2(p.x * 5.8 + n1 * 2.4 + uSeed, p.y * 5.4 + n1 * 2.0 - t * 1.4));
    float n3 = Fbm2(float2(p.x * 9.0 - n2 * 1.8, p.y * 8.0 + signY * prog * 2.2));

    float halfW = lerp(0.34, 0.62, prog) * endTaper + (n1 - 0.5) * 0.22 * endTaper;
    float absY = abs(p.y + (n1 - 0.5) * 0.14 * endTaper);

    float fogBillow = smoothstep(0.18, 0.84, n1 * 0.54 + n2 * 0.46);
    float dissolveMask = smoothstep(prog * 1.06 - 0.24, prog * 1.06 + 0.18, n2 * 0.62 + n1 * 0.48);
    float outerNebula = (1.0 - smoothstep(halfW * 0.42, halfW + 0.24, absY)) * dissolveMask * lenEnv;
    float burgundyZone = smoothstep(0.32, 0.72, n2 * 0.65 + (1.0 - n1) * 0.35);

    float coreWidth = max(0.012, lerp(0.080, 0.020, prog) * endTaper);
    float csD = absY / coreWidth;
    float coreSeam = exp(-(csD * csD)) * lenEnv * (1.0 - prog * 0.45);
    float mhD = (absY - halfW * 0.58) / 0.070;
    float magentaHalo = exp(-(mhD * mhD)) * lenEnv * dissolveMask;
    float nvB = saturate(1.0 - abs(n3 * 2.0 - 1.0) * 3.0);
    float nebulaVeins = (nvB * nvB) * outerNebula;

    float2 riftConst = float2(0.0, 0.0);
    if (outerNebula > 0.01)
    {
        float dispY = p.y - signY * (prog * 0.36);
        riftConst = RiftMiniConstellation(float2(p.x * 1.9, dispY * 1.4), 4.2, t, uSeed + 7.3) * outerNebula;
    }

    float3 colBlue = lerp(uAbyssBlack, uDeepBlue, saturate(0.45 + 0.85 * n1));
    colBlue = lerp(colBlue, uSapphireBlue, saturate(smoothstep(0.38, 0.82, n3) * 0.82));
    float3 colBurg = lerp(uAbyssBlack, uDeepWine, saturate(0.48 + 0.70 * fogBillow));
    colBurg = lerp(colBurg, uBurgundyGlow, saturate(smoothstep(0.28, 0.76, n2) * 1.08));

    float3 col = lerp(colBlue, colBurg, burgundyZone);
    col += uSapphireBlue * (nebulaVeins * 0.45 * (1.0 - burgundyZone));
    col += uHotMagenta * (magentaHalo * 0.94 + coreSeam * 0.95 + nebulaVeins * 0.78 * burgundyZone + riftConst.x * 0.62);
    col += uStarCyan * (riftConst.x * 0.70 + riftConst.y * 1.25);
    col += uEventWhite * (coreSeam * coreSeam * 1.38 + riftConst.y * 1.85 + riftConst.x * 0.48);

    float fadeOut = 1.0 - prog * prog * 0.70;
    float volA = outerNebula * lerp(0.24, 0.78, fogBillow) * 0.88;
    float alpha = saturate(max(volA, max(coreSeam * 0.96, max(magentaHalo * 0.84, max(riftConst.y * 0.99, riftConst.x * 0.76))))) * edgeFadeY * fadeOut * op;
    return float4(saturate(col) * alpha, alpha);
}

technique CeaselessNebulaRift
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
