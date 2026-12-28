// ULTIMATE Volumetric Ink-and-Smoke Darkness Slash Shader (Shadow Step — Tier 6 Occult).
// Double domain-warped FBM with rotated octaves, 3D chiaroscuro smoke fold lighting,
// curling tattered Dementor tendrils, razor spectral-silver cutting rim & slow age dispersion.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the slash
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.45..6.24)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.22..1.0)
float uDetailScale;   // Radius-scaled noise detail so large Awakened slashes stay razor sharp
float uDisperse;      // 0..1 age dispersion (0 = fresh razor cut, 1 = slowly billowing & tearing apart!)
float uAwakened;      // 0..1 boosts billowing darkness depth, curl warp & ghostly ash highlights
float uSeed;

float3 uVoidBlack;    // Abyssal pitch-black ink core (2, 2, 4)
float3 uSlateSmoke;   // Cold charcoal-slate sculpted smoke folds
float3 uAshMist;      // Ghostly pale-ash curling mist edges
float3 uSilverRim;    // Cold spectral-silver razor cutting edge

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float disp = saturate(uDisperse);
    float awk = saturate(uAwakened);
    float ds = clamp(uDetailScale, 1.0, 2.3);
    float2 p = coords * 2.0 - 1.0;

    // 1. Inverse 2.5D perspective plane transform
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 circleP = float2(local.x, local.y / safeSy);

    float r = length(circleP);
    if (r >= 1.03 || r <= 0.08)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 2. Seamless frac() angular wrap around leading dagger tip
    float worldAng = atan2(circleP.y, circleP.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float rawDelta = (uCurrentAngle - worldAng) * dirSign;
    float delta = frac(rawDelta * 0.159154943) * 6.2831853;

    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.45, 6.24);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.04 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 3. Needle-sharp leading entry + long billowing trailing envelope
    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.035, 0.075, arcFrac);
    float headPinch = smoothstep(-0.02, 0.17, arcFrac);
    float tailEnv = smoothstep(1.02, 0.54, safeFrac) * pow(saturate(1.0 - safeFrac * 0.52), 0.85);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 4. Double Domain-Warped Sculpted Volumetric Ink-Smoke Field!
    float uStream = safeFrac * (5.2 * ds) - t * 3.8 + uSeed;
    float vRad = r * (5.8 * ds) - disp * 1.45;

    float2 q;
    q.x = Fbm2(float2(uStream * 0.90, vRad * 0.85 + t * 0.75)) - 0.5;
    q.y = Fbm2(float2(uStream * 0.90 + 5.2, vRad * 0.85 + 1.3 - t * 0.65)) - 0.5;

    float warpAmp = lerp(1.55, 2.75, disp) * lerp(0.85, 1.28, awk);
    float2 wUv = float2(uStream * 1.15, vRad * 1.15) + q * warpAmp;

    float smoke = Fbm3(wUv);
    // Directional derivative sample for true 3D chiaroscuro sculpted cloud folds!
    float smokeLit = Fbm2(wUv + float2(0.24, -0.28));
    float foldShade = saturate((smokeLit - smoke) * 3.6 + 0.42);

    float tendrilRidge = 1.0 - abs(smoke * 2.0 - 1.0);
    float tendrilCurls = pow(saturate(tendrilRidge), 1.65);

    // 5. Dynamic billowing silhouette: expands and tears apart as uDisperse rises!
    float widthPinch = lerp(0.16, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.34, safeFrac));
    float billowIn = lerp(0.50, 0.30, awk) - disp * 0.22;
    float innerR = lerp(0.92, billowIn, widthPinch) + (smoke - 0.5) * (0.28 + 0.16 * disp);
    float outerR = lerp(0.96, 1.01, disp) + (smoke - 0.5) * (0.12 + 0.14 * disp);

    float band = smoothstep(innerR - 0.06, innerR + 0.08, r)
               * (1.0 - smoothstep(outerR - 0.07, outerR + 0.02, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Erode low-density ink-smoke into drifting torn wisps as uDisperse -> 1.0!
    float erodeThresh = disp * 0.66;
    float cloudDensity = smoothstep(erodeThresh - 0.12, erodeThresh + 0.34, smoke * 0.76 + tendrilCurls * 0.34);
    float coreAbyss = smoothstep(erodeThresh + 0.04, erodeThresh + 0.46, smoke * 0.88 + band * 0.25);

    // 6. Razor-sharp spectral-silver cutting edge (dissolves smoothly into ash mist during dispersion)
    float edgeEnv = smoothstep(-0.01, 0.09, arcFrac) * pow(saturate(1.0 - safeFrac), 1.25) * (1.0 - disp * 0.86);
    float razorRim = exp(-pow((r - 0.935 + q.y * 0.04) / lerp(0.008, 0.022, widthPinch), 2.0))
                   * (0.80 + 0.20 * tendrilCurls) * edgeEnv;

    // 7. Chiaroscuro Palette: Pitch-Black Abyss -> Cold Slate Folds -> Ghostly Ash Rim -> Spectral Silver Edge
    float mistRim = saturate((1.0 - coreAbyss) * 0.85 + foldShade * 0.55) * tendrilCurls;
    float3 col = lerp(uVoidBlack, uSlateSmoke, foldShade * 0.72 * (1.0 - coreAbyss * 0.78));
    col = lerp(col, uAshMist, mistRim * (0.42 + 0.24 * awk));
    col += uSilverRim * (razorRim * (1.05 + 0.25 * awk));

    float totalAlpha = saturate(band * cloudDensity * (0.94 - 0.18 * disp) + razorRim * 0.92) * arcEnv * (1.0 - disp * 0.38) * op;
    return float4(saturate(col) * totalAlpha, totalAlpha);
}

technique ShadowStepSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
