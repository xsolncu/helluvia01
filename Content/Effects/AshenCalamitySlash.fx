// ULTRA-HD Crimson Plasma + Pure Pitch-Black Forked Lightning Shader (Ashen Calamity Katana).
// Rotated 3-octave domain-warped flame-plasma striations, obsidian charred tail,
// 2 razor-sharp forked HD pitch-black lightning discharges + 2 crackling micro-spark tracks
// with tight fiery crimson-orange rims (ZERO whitish/pale halo washout!).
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

float3 uAshDark;      // Pitch-black shadow tail & pure black lightning core
float3 uDeepCrimson;  // Vivid arterial scarlet-crimson plasma & tight bolt rim
float3 uBurntOrange;  // Hot molten orange plasma
float3 uEmberCore;    // Incandescent white-gold cutting edge (blade rim ONLY — never on black bolts!)

float Hash11(float x)
{
    float p = frac(x * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float LightningNoise1D(float x)
{
    float i = floor(x);
    float f = x - i;
    return lerp(Hash11(i), Hash11(i + 1.0), f);
}

float HdZig3(float x, float seed)
{
    float z = (LightningNoise1D(x + seed) - 0.5);
    z += (LightningNoise1D(x * 2.45 + seed * 1.7 + 13.1) - 0.5) * 0.48;
    z += (LightningNoise1D(x * 5.85 - seed * 2.3 + 29.7) - 0.5) * 0.24;
    return z;
}

float MicroZig2(float x, float seed)
{
    float z = (LightningNoise1D(x + seed) - 0.5);
    z += (LightningNoise1D(x * 2.65 - seed * 1.9 + 19.3) - 0.5) * 0.45;
    return z;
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

// HD Forked Pure-Black Lightning Discharge: returns float2(blackCore, tightCrimsonRim).
float2 EvalHDBlackBolt(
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

    float segEnv = smoothstep(0.10, 0.24, loc) * smoothstep(0.72, 0.54, loc);
    if (segEnv <= 0.002)
        return float2(0.0, 0.0);

    float taper = pow(saturate(segEnv * 1.35), 0.72);
    float xCoord = safeFrac * (26.0 * ds);
    float zig = HdZig3(xCoord, cell * 17.3 + tSnap + phaseOff * 9.0) * amp;
    float rTarget = rBase + zig * (0.45 + 0.55 * widthPinch);
    float d = abs(r - rTarget);

    // Crisp pitch-black core (thick enough never to wash out into gray) + tight crimson ember rim!
    float coreW = lerp(0.0022, 0.0062, taper);
    float core = (1.0 - smoothstep(coreW * 0.55, coreW * 1.35, d)) * segEnv * band;
    float rim = exp(-pow(d / 0.0115, 2.0)) * segEnv * band;

    float forkEnv = smoothstep(0.28, 0.36, loc) * smoothstep(0.64, 0.50, loc);
    if (forkEnv > 0.002)
    {
        float forkDir = (Hash11(cell * 5.9 + phaseOff * 7.0) > 0.5) ? 1.0 : -1.0;
        float forkProg = saturate((loc - 0.28) / 0.36);
        float forkZig = MicroZig2(xCoord * 1.60, cell * 31.1 - tSnap * 1.4) * (amp * 0.50);
        float rFork = rTarget + forkDir * forkProg * (0.10 * widthPinch) + forkZig * forkProg;
        float df = abs(r - rFork);
        float fw = lerp(0.0016, 0.0038, forkEnv);
        float fCore = (1.0 - smoothstep(fw * 0.55, fw * 1.35, df)) * forkEnv * band;
        float fRim = exp(-pow(df / 0.0085, 2.0)) * forkEnv * band;
        core = max(core, fCore);
        rim = max(rim, fRim * 0.85);
    }

    return float2(core, rim);
}

// Compact crisp pure-black micro-sparks (маленькие проскоки молнии!) — balanced density, zero white halo!
float2 EvalMicroSparkArc(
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
    float scroll = safeFrac * trackFreq - t * speed + phaseOff + uSeed * 0.9;
    float cell = floor(scroll);
    float loc = frac(scroll);

    float alive = step(0.44, Hash11(cell * 3.7 + tSnap * 0.65 + phaseOff * 11.0));
    float segEnv = smoothstep(0.10, 0.20, loc) * smoothstep(0.42, 0.30, loc) * alive;
    if (segEnv <= 0.002)
        return float2(0.0, 0.0);

    float xCoord = safeFrac * (44.0 * ds);
    float zig = MicroZig2(xCoord, cell * 23.1 + tSnap * 1.5 + phaseOff * 7.0) * amp;
    float rTarget = rBase + zig * (0.45 + 0.55 * widthPinch);
    float d = abs(r - rTarget);

    float coreW = lerp(0.0016, 0.0040, segEnv);
    float core = (1.0 - smoothstep(coreW * 0.55, coreW * 1.35, d)) * segEnv * band;
    float rim = exp(-pow(d / 0.0085, 2.0)) * segEnv * band;
    return float2(core, rim);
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

    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 circleP = float2(local.x, local.y / safeSy);

    float r = length(circleP);
    if (r >= 1.03 || r <= 0.12)
        return float4(0.0, 0.0, 0.0, 0.0);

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

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.03, 0.07, arcFrac);
    float headPinch = smoothstep(-0.015, 0.15, arcFrac);
    float tailEnv = smoothstep(1.0, 0.58, safeFrac) * pow(saturate(1.0 - safeFrac * 0.55), 0.85);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // High-Definition rotated 3-octave domain-warped Plasma & Flame striations
    float uStream = safeFrac * (4.6 * ds) - t * 6.8 + uSeed;
    float vRad = r * (9.0 * ds);

    float warp1 = Fbm3(float2(uStream * 0.85, vRad * 0.58 + t * 1.2));
    float warp2 = Fbm3(float2(uStream * 1.92 + warp1 * 2.5, vRad * 1.42 - t * 2.4));

    float plasmaWave = 0.5 + 0.5 * sin(vRad * 2.4 + warp1 * 6.6 - uStream * 3.0);
    float striations = pow(saturate(1.0 - abs(warp2 * 2.0 - 1.0) * 2.4), 1.9);
    float plasmaCrest = smoothstep(0.24, 0.84, plasmaWave * 0.58 + warp2 * 0.42);
    float plasmaHotVein = pow(saturate(plasmaWave * 0.55 + striations * 0.45), 2.1);

    float widthPinch = lerp(0.18, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.34, safeFrac));
    float flameLick = (warp1 - 0.5) * 0.17 + (warp2 - 0.5) * 0.08;
    float innerR = lerp(0.92, 0.48, widthPinch) + flameLick;
    float outerR = 0.986 + (warp2 - 0.5) * 0.028;

    float band = smoothstep(innerR - 0.030, innerR + 0.042, r)
               * (1.0 - smoothstep(outerR - 0.028, outerR + 0.012, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float radialNorm = saturate((r - innerR) / max(0.05, outerR - innerR));

    // Razor incandescent white-gold cutting edge (blade edge ONLY)
    float edgeEnv = smoothstep(-0.01, 0.09, arcFrac) * pow(saturate(1.0 - safeFrac), 1.15);
    float razorRim = exp(-pow((r - 0.948) / lerp(0.009, 0.022, widthPinch), 2.0)) * (0.85 + 0.15 * warp2) * edgeEnv;

    // Pitch-Black Shadow Flame Tail
    float blackTail = smoothstep(0.36, 0.74, safeFrac + (warp1 - 0.5) * 0.22);
    float innerChar = (1.0 - smoothstep(0.08, 0.42, radialNorm)) * smoothstep(0.14, 0.42, safeFrac) * smoothstep(0.28, 0.66, warp1);
    float blackZone = saturate(max(blackTail * 0.98, innerChar * 0.88));
    float tailSmolderEdge = smoothstep(0.72, 0.96, radialNorm) * blackTail * smoothstep(0.92, 0.55, safeFrac);

    // Balanced 2 Primary Forked HD Black Bolts + 2 Crisp Micro-Spark Tracks!
    float tSnap = floor(t * 24.0) * 1.37;
    float2 b1 = EvalHDBlackBolt(safeFrac, r, band, widthPinch, ds, t, tSnap, 2.5, 2.6, 0.83, 0.14, 0.11);
    float2 b2 = EvalHDBlackBolt(safeFrac, r, band, widthPinch, ds, t, tSnap, 3.1, 3.3, 0.70, 0.14, 0.57);
    float2 m1 = EvalMicroSparkArc(safeFrac, r, band, widthPinch, ds, t, tSnap, 8.4, 5.2, 0.88, 0.08, 0.23);
    float2 m2 = EvalMicroSparkArc(safeFrac, r, band, widthPinch, ds, t, tSnap, 9.8, 6.0, 0.72, 0.10, 0.69);

    float boltEnv = smoothstep(0.02, 0.10, safeFrac) * smoothstep(0.88, 0.58, safeFrac);
    float boltCore = max(max(b1.x, b2.x), max(m1.x, m2.x)) * boltEnv;
    float boltRim = max(max(b1.y, b2.y), max(m1.y, m2.y)) * boltEnv;

    // Final Color Composition: ZERO uEmberCore on lightning -> pure pitch-black discharges with fiery crimson-orange rim!
    float orangeMix = saturate(pow(radialNorm, 1.40) * 0.62 + plasmaHotVein * 0.62 + 0.16 * ht - safeFrac * 0.28);
    float3 plasmaCol = lerp(uDeepCrimson, uBurntOrange, orangeMix) * (0.84 + 0.58 * plasmaCrest);

    float3 col = lerp(plasmaCol, uAshDark, blackZone * 0.96);
    col += uDeepCrimson * (tailSmolderEdge * 0.65 + boltRim * 0.72);
    col += uBurntOrange * (tailSmolderEdge * 0.55 + boltRim * 0.52 + razorRim * 0.95 + striations * 0.26 * (1.0 - blackZone));
    col += uEmberCore * (razorRim * razorRim * 1.25 * (1.0 - blackTail * 0.50));

    // Carve pure pitch-black HD lightning cleanly ON TOP!
    col = lerp(col, uAshDark, boltCore * 0.99);

    float baseA = band * lerp(0.64, 0.88, max(plasmaCrest * 0.65, blackZone * 0.98));
    float rimA = razorRim * 0.94 + boltRim * 0.55;
    float boltA = boltCore * 0.99;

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
