// ULTIMATE Active Deep-Blue & Burgundy Nebula Slash with Embedded Mini-Constellations (Ceaseless Maw — Tier 8).
// Dedicated lean active-swing shader (zero dissolve branches -> guaranteed clean ps_3_0 / MojoShader execution!).
// Deep cosmic midnight-blue & velvety burgundy-wine volumetric fog, rose-magenta cutting edge, and
// two parallax depth layers of rotating 4-star & 3-star mini-constellations strictly INSIDE the slash!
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
float uSeed;

float3 uAbyssBlack;    // Pitch midnight-blue space (#04061A)
float3 uDeepBlue;      // Rich dark cosmic blue (#0C1A72)
float3 uSapphireBlue;  // Luminous deep space-blue clouds (#1C3AB2)
float3 uDeepWine;      // Deep velvety burgundy-wine (#60082A)
float3 uBurgundyGlow;  // Rich luminous burgundy-crimson (#BA124C)
float3 uHotMagenta;    // Rose-magenta nebula crest (#F82ED4)
float3 uStarCyan;      // Crisp icy-cyan starlight (#94E8FF)
float3 uEventWhite;    // Blazing star core & crest (#FFF6FF)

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
    if (frac(h1 * 13.7) > 0.54)
        dL = min(dL, SegDist(f, s1, s3));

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

float2 MiniConstellation3(float2 uv, float scale, float t, float seed)
{
    float2 g = uv * scale;
    float2 c = floor(g);
    float2 f = g - c;

    float h1 = Hash21(c + float2(seed, seed * 1.41));
    float h2 = Hash21(c + float2(11.3 + seed, 23.7));
    if (h1 <= 0.40)
        return float2(0.0, 0.0);

    float sR, cR;
    sincos(h2 * 6.2831853, sR, cR);

    float2 b0 = float2(-0.26, -0.12) + (frac(h1 * float2(17.1, 29.3)) - 0.5) * 0.14;
    float2 b1 = float2( 0.02,  0.16) + (frac(h2 * float2(23.7, 41.9)) - 0.5) * 0.14;
    float2 b2 = float2( 0.28, -0.08) + (frac((h1 + h2) * float2(13.3, 37.1)) - 0.5) * 0.14;

    float2 s0 = 0.5 + float2(b0.x * cR - b0.y * sR, b0.x * sR + b0.y * cR);
    float2 s1 = 0.5 + float2(b1.x * cR - b1.y * sR, b1.x * sR + b1.y * cR);
    float2 s2 = 0.5 + float2(b2.x * cR - b2.y * sR, b2.x * sR + b2.y * cR);

    float dL = min(SegDist(f, s0, s1), SegDist(f, s1, s2));
    float dLn = dL / 0.013;
    float lines = exp(-(dLn * dLn)) * 0.52;

    float tw0 = 0.70 + 0.30 * sin(t * 7.8 + h1 * 27.1);
    float tw1 = 0.70 + 0.30 * sin(t * 8.4 + h2 * 39.3 + 2.1);
    float tw2 = 0.70 + 0.30 * sin(t * 7.1 + h1 * 19.7 + 4.2);
    float stars = max(Star4At(f, s0, 0.110, tw0), max(Star4At(f, s1, 0.130, tw1), Star4At(f, s2, 0.105, tw2)));
    return float2(lines, stars);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float rift = saturate(uRiftIntensity);
    float2 p = coords * 2.0 - 1.0;

    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.015 || r <= 0.12)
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
    float headEnv = smoothstep(-0.035, 0.08, arcFrac);
    float headPinch = smoothstep(-0.02, 0.16, arcFrac);
    float tailEnv = smoothstep(1.02, 0.34, safeFrac) * pow(max(0.0001, saturate(1.0 - safeFrac * 0.48)), 0.85);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 4.6 + t * 2.0 + uSeed;
    float vRad = r * 5.4;
    float n1 = Fbm3(float2(uStream * 0.80, vRad * 0.80));
    float n2 = Fbm3(float2(uStream * 1.60 + n1 * 2.2, vRad * 1.60 - n1 * 1.9));
    float n3 = Fbm2(float2(uStream * 2.65 - n2 * 1.5 + 7.1, vRad * 2.45 + n1 * 1.3));

    float widthPinch = lerp(0.20, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.25, safeFrac));
    float inR = lerp(0.88, 0.32, widthPinch) + (n1 - 0.5) * 0.26 + (n2 - 0.5) * 0.10;
    float outR = 0.96 + (n2 - 0.5) * 0.055;
    float band = smoothstep(inR - 0.06, inR + 0.11, r) * (1.0 - smoothstep(outR - 0.045, outR + 0.02, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float fogBillow = smoothstep(0.18, 0.84, n1 * 0.54 + n2 * 0.46);
    float burgundyZone = smoothstep(0.32, 0.72, n2 * 0.65 + (1.0 - n1) * 0.35);
    float bluePocket = 1.0 - burgundyZone;

    float constMask = band * smoothstep(inR + 0.01, inR + 0.10, r) * (1.0 - smoothstep(outR - 0.04, outR, r));
    float2 nearConst = float2(0.0, 0.0);
    float2 farConst  = float2(0.0, 0.0);
    if (constMask > 0.01)
    {
        nearConst = MiniConstellation4(p * 0.96 + float2(-t * 0.012,  t * 0.008), 4.6, t, uSeed + 11.7) * constMask;
        farConst  = MiniConstellation3(p * 1.08 + float2( t * 0.018, -t * 0.012), 7.4, t, uSeed + 3.1)  * constMask;
    }

    float wBase = saturate(1.0 - abs(n3 * 2.0 - 1.0) * 2.9);
    float wisps = (wBase * wBase) * band;
    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * saturate(1.0 - safeFrac * 0.84);
    float rimD = (r - (outR - 0.036 + (n1 - 0.5) * 0.022)) / lerp(0.013, 0.034, widthPinch);
    float outerRim = exp(-(rimD * rimD)) * edgeEnv;
    float igD = (r - (outR - 0.12)) / 0.12;
    float innerGlow = exp(-(igD * igD)) * edgeEnv * 0.62;

    float3 colBlue = lerp(uAbyssBlack, uDeepBlue, saturate(0.45 + 0.85 * n1));
    colBlue = lerp(colBlue, uSapphireBlue, saturate(smoothstep(0.38, 0.82, n3) * 0.82));

    float3 colBurg = lerp(uAbyssBlack, uDeepWine, saturate(0.50 + 0.72 * fogBillow));
    colBurg = lerp(colBurg, uBurgundyGlow, saturate(smoothstep(0.28, 0.76, n2) * 1.05));

    float3 col = lerp(colBlue, colBurg, burgundyZone);
    col += uSapphireBlue * (wisps * 0.45 * bluePocket);
    col += uHotMagenta * (wisps * (0.76 + 0.22 * rift) * burgundyZone + outerRim * 0.88 + innerGlow * 0.42);

    col += uStarCyan * (farConst.x * 0.78 + farConst.y * 1.35 + nearConst.x * 0.45);
    col += uHotMagenta * (nearConst.x * 0.65 + nearConst.y * 0.55);
    col += uEventWhite * (outerRim * outerRim * (1.15 + 0.28 * rift) + nearConst.y * 1.85 + farConst.y * 1.15 + nearConst.x * 0.50);

    float volBodyA = band * lerp(0.26, 0.78, fogBillow) * 0.86;
    float constA = max(max(nearConst.y * 0.99, farConst.y * 0.92), max(nearConst.x * 0.76, farConst.x * 0.60));
    float alpha = saturate(max(volBodyA, max(outerRim * 0.92, constA))) * arcEnv * op;
    return float4(saturate(col) * alpha, alpha);
}

technique CeaselessVoidSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
