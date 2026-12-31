// OVERHAULED Deep 3D ShadowStep-Style SCal Brimstone Scythe Slash Shader (Calamity Twin Scythes v95_2 — Tier 9 5/5).
// Pitch-black shadow tail -> shimmering black-crimson chiaroscuro folds, 3 parallax depth layers of red stars,
// and intertwined black + crimson lightning tendrils -> blazing crimson-orange head -> razor-sharp cutting rim
// framed by an outer pitch-black shadow halo! ZERO rectangles, ZERO white blotches, ZERO pow(), ZERO uMode.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCurrentAngle;
float uSwingDir;
float uArcLength;
float uEllipseRot;
float uScaleY;
float uSurge;
float uSeed;

float3 uAbyssBlack;
float3 uDeepBurgundy;
float3 uCrimsonRed;
float3 uEmberOrange;
float3 uHotAmber;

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
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.04;
}

float Fbm2(float2 p)
{
    float v = 0.64 * Noise2D(p);
    p = RotOct(p) + float2(17.1, 31.7);
    v += 0.36 * Noise2D(p);
    return v;
}

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(17.1, 31.7);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(43.3, 11.9);
    v += 0.16 * Noise2D(p);
    return v;
}

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

// Smooth 4-point pinpoint star layer (ZERO square/rectangle artifacts!)
float StarDepthLayer(float2 uv, float density, float seed, float starSz)
{
    float2 g = uv * density + float2(seed * 3.1, -seed * 2.3);
    float2 id = floor(g);
    float2 f = frac(g) - 0.5;
    float h1 = Hash21(id + float2(seed, -seed));
    float h2 = Hash21(id * 1.7 + float2(9.3, 4.1));
    float2 off = (float2(h1, h2) - 0.5) * 0.52;
    float2 d = f - off;
    float dist = length(d);
    float dPin = dist / starSz;
    float pin = exp(-(dPin * dPin));
    float dx1 = abs(d.x) / (starSz * 0.34);
    float dy1 = abs(d.y) / (starSz * 2.25);
    float dx2 = abs(d.x) / (starSz * 2.25);
    float dy2 = abs(d.y) / (starSz * 0.34);
    float crossGlint = exp(-(dx1 * dx1 + dy1 * dy1)) + exp(-(dx2 * dx2 + dy2 * dy2));
    float gate = smoothstep(0.64, 0.92, h1);
    return saturate(pin * 1.25 + crossGlint * 0.58) * gate;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float surge = saturate(uSurge);

    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.86, 0.992, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = qNorm * 1.08;
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.06 || r <= 0.09)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.28, 6.24);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.03 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headProg = saturate(1.0 - safeFrac); // 0 = black tail start, 1 = blazing crimson-orange leading end!
    float headEnv = smoothstep(-0.025, 0.045, arcFrac);
    float headPinch = smoothstep(-0.02, 0.13, arcFrac);
    float tailEnv = smoothstep(1.02, 0.12, safeFrac);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // ShadowStep-style double domain-warped 3D chiaroscuro dark-ink smoke field!
    float uStream = safeFrac * 5.6 - t * 3.6 + uSeed;
    float vRad = r * 5.8;
    float2 q;
    q.x = Fbm2(float2(uStream * 0.90, vRad * 0.85 + t * 0.72)) - 0.5;
    q.y = Fbm2(float2(uStream * 0.90 + 5.2, vRad * 0.85 + 1.3 - t * 0.62)) - 0.5;
    float2 wUv = float2(uStream * 1.15, vRad * 1.15) + q * 1.68;

    float smoke = Fbm3(wUv);
    float smokeLit = Fbm2(wUv + float2(0.24, -0.28));
    float foldShade = saturate((smokeLit - smoke) * 3.6 + 0.42);
    float iridesc = 1.0 - abs(smoke * 2.0 - 1.0);
    float blackRedShimmer = iridesc * iridesc; // Shimmering black-red folds (ZERO white blotches!)

    float widthPinch = lerp(0.16, 1.0, headPinch) * lerp(0.26, 1.0, smoothstep(1.0, 0.20, safeFrac));
    float inR = lerp(0.88, 0.24, widthPinch) + (smoke - 0.5) * 0.22;
    float outR = 0.91 + q.y * 0.024;
    float band = smoothstep(inR - 0.04, inR + 0.07, r) * (1.0 - smoothstep(outR - 0.015, outR + 0.012, r));
    float radPos = saturate((r - inR) / max(0.06, outR - inR));

    // 3D Multi-Depth Red Stars strictly INSIDE the dark 3D slash volume!
    float innerStarMask = band * smoothstep(0.05, 0.22, radPos) * (1.0 - smoothstep(0.80, 0.95, radPos));
    float starDeep = StarDepthLayer(cp * 1.42 + q * 0.12, 7.6, uSeed + 1.3, 0.056) * 0.52;
    float starMid  = StarDepthLayer(cp * 1.04 + q * 0.20, 5.2, uSeed + 4.7, 0.070) * 0.92;
    float starNear = StarDepthLayer(cp * 0.74 + q * 0.28, 3.5, uSeed + 8.9, 0.084) * 1.28;
    float stars3D = saturate(starDeep + starMid + starNear) * innerStarMask;

    // Intertwined Red + Pitch-Black Lightning Tendrils inside the trail!
    float ln1 = Fbm2(float2(uStream * 2.4 - t * 6.2, vRad * 2.2 + q.x * 2.4));
    float ln2 = Fbm2(float2(uStream * 3.1 + t * 5.1 + 9.2, vRad * 2.8 - q.y * 2.4));
    float dRedB = abs(ln1 * 2.0 - 1.0) * 20.0;
    float dBlkB = abs(ln2 * 2.0 - 1.0) * 18.0;
    float redBolt = exp(-(dRedB * dRedB)) * band * smoothstep(0.10, 0.45, headProg);
    float blackBolt = exp(-(dBlkB * dBlkB)) * band * 0.94;

    // Razor-sharp cutting edge + OUTER BLACK SHADOW GLOW strictly outside the rim!
    float edgeEnv = smoothstep(-0.015, 0.05, arcFrac) * (0.28 + 0.72 * headProg);
    float dRazor = (r - outR) / 0.0085;
    float dRazorIn = (r - (outR - 0.018)) / 0.022;
    float razorEdge = exp(-(dRazor * dRazor)) * edgeEnv;
    float razorInner = exp(-(dRazorIn * dRazorIn)) * edgeEnv;

    float dOutBlk = (r - (outR + 0.036)) / 0.036;
    float outerBlackHalo = exp(-(dOutBlk * dOutBlk)) * smoothstep(outR - 0.006, outR + 0.014, r) * edgeEnv;

    // Rich non-blinding palette: Pitch-black start -> shimmering black-burgundy-red -> crimson-orange end!
    float tailReveal = smoothstep(0.0, 0.56, headProg);
    float3 darkBody = lerp(uAbyssBlack, lerp(uDeepBurgundy, uCrimsonRed, saturate(foldShade * 0.74 + blackRedShimmer * 0.48)), tailReveal);
    float endWarm = smoothstep(0.50, 0.98, headProg) * (0.42 + 0.58 * radPos);
    float3 col = lerp(darkBody, lerp(uCrimsonRed, uEmberOrange, 0.42 + 0.58 * foldShade), endWarm * 0.72);

    // Carve stark black lightning shoots & ignite crimson-orange lightning shoots
    col = lerp(col, uAbyssBlack, blackBolt * 0.88);
    col += lerp(uCrimsonRed, uEmberOrange, endWarm) * (redBolt * (1.12 + 0.28 * surge));

    // Add deep 3D red & ember-orange stars inside the slash
    col += lerp(uCrimsonRed, uHotAmber, saturate(starNear * 0.65 + endWarm * 0.35)) * (stars3D * 1.45);

    // Razor-sharp cutting edge (crimson -> hot red-orange, ZERO blinding white!)
    col += lerp(uCrimsonRed, uEmberOrange, 0.32 + 0.68 * headProg) * (razorInner * 0.82);
    col += lerp(uEmberOrange, uHotAmber, 0.30 + 0.70 * headProg) * (razorEdge * (1.32 + 0.25 * surge));

    // Outer pitch-black shadow halo outside the razor edge!
    col = lerp(col, uAbyssBlack, saturate(outerBlackHalo * 0.96));

    float bodyA = band * lerp(0.76, 0.92, headProg * 0.55 + foldShade * 0.45);
    float alpha = saturate(max(bodyA, max(razorEdge * 0.98, outerBlackHalo * 0.80))) * arcEnv * quadFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique CalamityScytheSlash3D
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
