// Crimson Plasma + Flame Katana Slash Shader with Pitch-Black Tail, Hot Orange Tones & Small Running Black Lightning Bolts.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the katana sweep
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.45..6.24)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.22..1.0)
float uDetailScale;   // Radius-scaled plasma & lightning detail
float uHeat;          // 0..1 boosts orange plasma veins & leading flare
float uSeed;

float3 uAshDark;      // Pitch-black shadow tail & black lightning core
float3 uDeepCrimson;  // Vivid arterial scarlet-crimson plasma
float3 uBurntOrange;  // Hot molten orange plasma & bolt corona
float3 uEmberCore;    // Incandescent white-gold cutting edge

float Hash11(float x)
{
    float p = frac(x * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

// Piecewise-linear 1D noise produces sharp, angular crackling lightning segments!
float LightningNoise1D(float x)
{
    float i = floor(x);
    float f = x - i;
    return lerp(Hash11(i), Hash11(i + 1.0), f);
}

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

float Fbm2Aniso(float2 p)
{
    float v = 0.62 * Noise2D(p);
    v += 0.38 * Noise2D(p * float2(2.15, 2.05) + float2(7.3, 13.1));
    return v;
}

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

// Evaluates a localized, small crackling black lightning bolt racing along the arc (returns float2(blackCore, orangeHalo)).
float2 EvalSmallBlackBolt(
    float safeFrac,
    float r,
    float band,
    float widthPinch,
    float ds,
    float t,
    float tSnap,
    float trackFreq,
    float speed,
    float rBase,
    float amp,
    float phaseOff)
{
    float scroll = safeFrac * trackFreq - t * speed + phaseOff + uSeed * 0.7;
    float cell = floor(scroll);
    float loc = frac(scroll);

    // Compact small bolt occupying ~30% of each scrolling cell
    float segEnv = smoothstep(0.18, 0.28, loc) * smoothstep(0.54, 0.42, loc);
    if (segEnv <= 0.002)
        return float2(0.0, 0.0);

    float zig = (LightningNoise1D(safeFrac * (34.0 * ds) + cell * 13.7 + tSnap) - 0.5) * amp
              + (LightningNoise1D(safeFrac * (72.0 * ds) - cell * 7.3 - tSnap * 1.5) - 0.5) * (amp * 0.42);
    float rTarget = rBase + zig * (0.45 + 0.55 * widthPinch);
    float d = abs(r - rTarget);

    float core = (1.0 - smoothstep(0.004, 0.013, d)) * segEnv * band;
    float halo = exp(-pow(d / 0.030, 2.0)) * segEnv * band;
    return float2(core, halo);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float ht = saturate(uHeat);
    float ds = clamp(uDetailScale, 1.0, 2.4);
    float2 p = coords * 2.0 - 1.0;

    // 1. Inverse 2.5D plane projection
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 circleP = float2(local.x, local.y / safeSy);

    float r = length(circleP);
    if (r >= 1.03 || r <= 0.12)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 2. Seamless frac() angle wrap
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

    // 3. Sharp katana entry + solid dramatic black tail that dissolves cleanly at the end
    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.03, 0.07, arcFrac);
    float headPinch = smoothstep(-0.015, 0.15, arcFrac);
    float tailEnv = smoothstep(1.0, 0.62, safeFrac) * pow(saturate(1.0 - safeFrac * 0.55), 0.85);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 4. Anisotropic domain-warped Crimson Plasma + Roaring Flame streams (zero leopard spots!)
    float uStream = safeFrac * (4.0 * ds) - t * 7.2 + uSeed;
    float vRad = r * (8.5 * ds);

    float warp1 = Fbm2Aniso(float2(uStream * 0.85, vRad * 0.60 + t * 1.3));
    float warp2 = Noise2D(float2(uStream * 1.80 + warp1 * 2.4, vRad * 1.35 - t * 2.6));

    float plasmaWave = 0.5 + 0.5 * sin(vRad * 2.2 + warp1 * 6.2 - uStream * 2.8);
    float plasmaCrest = smoothstep(0.28, 0.84, plasmaWave * 0.64 + warp2 * 0.36);
    float plasmaHotVein = pow(saturate(plasmaWave * 0.68 + warp2 * 0.32), 2.4);

    float widthPinch = lerp(0.18, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.35, safeFrac));
    float flameLick = (warp1 - 0.5) * 0.17 + (warp2 - 0.5) * 0.07;
    float innerR = lerp(0.92, 0.49, widthPinch) + flameLick;
    float outerR = 0.985 + (warp2 - 0.5) * 0.030;

    float band = smoothstep(innerR - 0.032, innerR + 0.048, r)
               * (1.0 - smoothstep(outerR - 0.032, outerR + 0.014, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float radialNorm = saturate((r - innerR) / max(0.05, outerR - innerR));

    // Incandescent leading katana edge
    float edgeEnv = smoothstep(-0.01, 0.09, arcFrac) * pow(saturate(1.0 - safeFrac), 1.20);
    float razorRim = exp(-pow((r - 0.945) / lerp(0.012, 0.028, widthPinch), 2.0)) * (0.84 + 0.16 * warp2) * edgeEnv;

    // 5. Pitch-Black Shadow Flame Tail (back half + licking charred inner flames)
    float blackTail = smoothstep(0.34, 0.72, safeFrac + (warp1 - 0.5) * 0.20);
    float innerChar = (1.0 - smoothstep(0.08, 0.44, radialNorm)) * smoothstep(0.14, 0.42, safeFrac) * smoothstep(0.28, 0.66, warp1);
    float blackZone = saturate(max(blackTail * 0.98, innerChar * 0.88));
    float tailSmolderEdge = smoothstep(0.72, 0.96, radialNorm) * blackTail * smoothstep(0.92, 0.55, safeFrac);

    // 6. Small Running BLACK Lightning Bolts racing along the slash (with blazing orange-scarlet rim!)
    float tSnap = floor(t * 22.0) * 1.37;
    float2 b1 = EvalSmallBlackBolt(safeFrac, r, band, widthPinch, ds, t, tSnap, 3.6, 3.0, 0.85, 0.13, 0.10);
    float2 b2 = EvalSmallBlackBolt(safeFrac, r, band, widthPinch, ds, t, tSnap, 4.4, 3.8, 0.72, 0.15, 0.48);
    float2 b3 = EvalSmallBlackBolt(safeFrac, r, band, widthPinch, ds, t, tSnap, 5.2, 4.4, 0.89, 0.09, 0.77);

    float boltEnv = smoothstep(0.02, 0.12, safeFrac) * smoothstep(0.86, 0.58, safeFrac);
    float boltBlack = saturate(max(max(b1.x, b2.x), b3.x)) * boltEnv;
    float boltHalo  = saturate(b1.y + b2.y + b3.y) * boltEnv;

    // 7. Final Color Composition: Crimson Plasma + Hot Orange -> Pitch-Black Tail + Black Lightning Bolts!
    float orangeMix = saturate(pow(radialNorm, 1.45) * 0.65 + plasmaHotVein * 0.58 + 0.16 * ht - safeFrac * 0.30);
    float3 plasmaCol = lerp(uDeepCrimson, uBurntOrange, orangeMix) * (0.85 + 0.55 * plasmaCrest);

    float3 col = lerp(plasmaCol, uAshDark, blackZone * 0.96);
    col += uDeepCrimson * (tailSmolderEdge * 0.65 + boltHalo * 0.65);
    col += uBurntOrange * (tailSmolderEdge * 0.55 + boltHalo * 1.10 + razorRim * 0.98);
    col += uEmberCore * (razorRim * razorRim * 1.18 * (1.0 - blackTail * 0.55));

    // Carve pure pitch-black lightning cores cleanly ON TOP of the glowing plasma!
    col = lerp(col, uAshDark, boltBlack * 0.97);

    float baseA = band * lerp(0.62, 0.86, max(plasmaCrest * 0.65, blackZone * 0.98));
    float rimA  = razorRim * 0.92 + boltHalo * 0.62;
    float boltA = boltBlack * 0.97;

    float totalAlpha = saturate(max(max(baseA, rimA), boltA)) * arcEnv * op;
    return float4(saturate(col) * totalAlpha, totalAlpha);
}

technique AshenCalamitySlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
