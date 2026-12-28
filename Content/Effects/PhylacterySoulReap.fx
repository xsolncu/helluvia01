// Necromantic Spectral Soul-Fire Sweeping Arc Shader (v2: High-Detail Radius-Scaled & Crisp Readable Opacity).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the swing
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.45..6.24)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.22..1.0)
float uOverdrive;     // 0..1 boosts spectral fire & veins
float uDetailScale;   // Scales noise frequency with world radius so large 360° quads stay razor crisp!
float uSeed;

float3 uVoidColor;    // Abyssal void indigo-black
float3 uSoulCyan;     // Luminous ectoplasm teal-cyan
float3 uSoulViolet;   // Haunted necromantic violet
float3 uCoreColor;    // Pale soul-white incandescent rim

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float Noise(float2 p)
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

float RidgeFbm3(float2 p)
{
    float v = 0.0;
    v += 0.52 * (1.0 - abs(Noise(p) * 2.0 - 1.0));
    p = p * 2.12 + float2(11.3, 5.7);
    v += 0.30 * (1.0 - abs(Noise(p) * 2.0 - 1.0));
    p = p * 2.08 + float2(7.1, 17.3);
    v += 0.18 * (1.0 - abs(Noise(p) * 2.0 - 1.0));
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
    float od = saturate(uOverdrive);
    float ds = clamp(uDetailScale, 1.0, 2.6);
    float2 p = coords * 2.0 - 1.0;

    // 1. Inverse 2.5D plane transform
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 circleP = float2(local.x, local.y / safeSy);

    float r = length(circleP);
    if (r >= 1.03 || r <= 0.12)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 2. Seamless frac() angular wrap
    float worldAng = atan2(circleP.y, circleP.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float rawDelta = (uCurrentAngle - worldAng) * dirSign;
    float delta = frac(rawDelta * 0.159154943) * 6.2831853;

    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.16, delta);
    float arcLen = clamp(uArcLength, 0.45, 6.24);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.02 || arcFrac < -0.035)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 3. Crisp tapered leading edge + airy dissolving tail
    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.03, 0.09, arcFrac);
    float headPinch = smoothstep(-0.015, 0.18, arcFrac);
    float tailDissolve = pow(saturate(1.0 - safeFrac), 1.95) * smoothstep(1.0, 0.72, arcFrac);
    float arcEnv = headEnv * tailDissolve;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 4. Radius-scaled high-frequency crisp ridge flames (NEVER stretches blurry on huge 360° arcs!)
    float2 unitDir = circleP / max(0.001, r);
    float freqA = (5.2 + r * 3.8) * ds;
    float freqB = 13.5 * ds;
    float2 flameUv = unitDir * freqA + float2(safeFrac * (6.2 * ds) - t * 5.8 + uSeed, r * (7.2 * ds) - t * 2.2);
    float nRidge = RidgeFbm3(flameUv);
    float nCrisp = Noise(unitDir * freqB + float2(safeFrac * (11.0 * ds) - t * 9.0 - uSeed, r * (15.5 * ds)));
    float nSpark = Noise(unitDir * (24.0 * ds) + float2(safeFrac * (16.0 * ds) - t * 6.5 + uSeed, r * (24.0 * ds)));

    // Crisp carved flame filaments with airy gaps so the player & arena remain clearly visible!
    float widthPinch = lerp(0.22, 1.0, headPinch) * lerp(0.28, 1.0, smoothstep(1.0, 0.35, safeFrac));
    float flameCarve = (nRidge - 0.50) * 0.15;
    float innerEdge = lerp(0.92, 0.62, widthPinch) + flameCarve;
    float outerEdge = 0.985 + (nCrisp - 0.5) * 0.032;

    // Tight, razor-sharp radial smoothsteps (3x sharper than v1!)
    float bandMask = smoothstep(innerEdge - 0.028, innerEdge + 0.036, r)
                   * (1.0 - smoothstep(outerEdge - 0.030, outerEdge + 0.012, r));

    // Carve airy translucent gaps into the body using high-contrast ridge threads!
    float silkThreads = smoothstep(0.32, 0.82, nRidge * 0.68 + nCrisp * 0.32);
    float crispBody = bandMask * lerp(0.26, 1.0, silkThreads);

    // Sharp spectral lightning vein inside the crescent
    float veinCenter = lerp(0.86, 0.78, widthPinch) + (nRidge - 0.5) * 0.075;
    float soulVein = exp(-pow((r - veinCenter) / 0.014, 2.0))
                   * smoothstep(0.45, 0.85, nRidge)
                   * smoothstep(-0.01, 0.12, arcFrac);

    // Razor incandescent leading edge (always crisp & vivid even at lower body opacity!)
    float edgeEnv = smoothstep(-0.01, 0.12, arcFrac) * pow(saturate(1.0 - safeFrac), 1.45);
    float razorRim = exp(-pow((r - 0.945) / lerp(0.010, 0.022, widthPinch), 2.0))
                   * (0.80 + 0.20 * nCrisp) * edgeEnv;

    // Delicate, thin inner orbiting silk filaments (NO solid murky inner curtain!)
    float innerRibbonA = exp(-pow((r - 0.50 - (nRidge - 0.5) * 0.04) / 0.018, 2.0)) * smoothstep(0.42, 0.82, nCrisp);
    float innerRibbonB = exp(-pow((r - 0.32 - (nCrisp - 0.5) * 0.03) / 0.015, 2.0)) * smoothstep(0.46, 0.85, nRidge);
    float innerThreads = saturate(innerRibbonA * 0.65 + innerRibbonB * 0.45) * headPinch * (0.45 + 0.35 * od);

    float soulSparks = nSpark * nSpark * nSpark * nSpark * saturate(bandMask + innerThreads);

    // 5. Color & balanced translucent readability (opacity kept airy ~0.58-0.72 in body, crisp at rim!)
    float cyanVioletMix = saturate(nRidge * 0.70 + (r - 0.62) * 1.15 - safeFrac * 0.32 + 0.14 * od);
    float3 flameRgb = lerp(uSoulViolet, uSoulCyan, cyanVioletMix);

    float3 col = lerp(uVoidColor, flameRgb, saturate(0.40 + 0.72 * silkThreads));
    col += uSoulViolet * (soulVein * (0.95 + 0.35 * od) + innerThreads * 0.65);
    col += uSoulCyan * (razorRim * 1.05 + soulVein * 0.55 + innerThreads * 0.45);
    col += uCoreColor * (razorRim * razorRim * 1.15 + soulSparks * 1.75);

    // Balanced readability: airy translucent flame body (max ~0.56), crisp bright rim (~0.84)!
    float bodyAlpha = crispBody * 0.56;
    float rimAlpha = razorRim * 0.84 + soulVein * 0.48;
    float innerAlpha = innerThreads * 0.36;

    float totalAlpha = saturate(max(max(bodyAlpha, rimAlpha), innerAlpha) + soulSparks * 0.55) * arcEnv * op;
    return float4(saturate(col) * totalAlpha, totalAlpha);
}

technique PhylacterySoulReap
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
