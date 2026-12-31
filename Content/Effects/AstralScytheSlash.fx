// ULTIMATE Post-Lunatic Cultist Astral-Void 2.5D Scythe Slash Shader (Eidolon Riftscythe — Tier 6).
// Deep midnight-obsidian cosmic rift body, swirling indigo-violet nebula currents, crackling astral
// cyan constellation veins, antique-gold cultist edge filigree, and blazing pale-violet starlight rim.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the scythe arc
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (1.6..6.22)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.24..1.0)
float uIntensity;     // 0..1 astral intensity & gold-cyan starlight boost
float uSeed;

float3 uVoidMidnight; // Deep midnight-indigo cosmic void
float3 uAstralViolet; // Luminous cultist violet nebula
float3 uCyanConstell; // Astral cyan constellation veins
float3 uStarlightRim; // Pale lavender-white starlight cutting edge
float3 uCultistGold;  // Subtle antique-gold astrolabe trim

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float inten = saturate(uIntensity);
    float2 p = coords * 2.0 - 1.0;

    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.24, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.02 || r <= 0.14)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.22, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.03 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.035, 0.075, arcFrac);
    float headPinch = smoothstep(-0.02, 0.18, arcFrac);
    float tailEnv = smoothstep(1.02, 0.48, safeFrac) * pow(saturate(1.0 - safeFrac * 0.52), 0.88);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Swirling astral nebula + glowing rift filament veins + subtle starfield pinpoints!
    float uStream = safeFrac * 5.2 + t * 2.6 + uSeed;
    float vRad = r * 6.4;
    float neb = Fbm3(float2(uStream, vRad));
    float veinRaw = abs(Fbm3(float2(uStream * 1.45 + neb * 1.85, vRad * 1.45 - neb * 1.45)) * 2.0 - 1.0);
    float astralVeins = pow(saturate(1.0 - veinRaw * 3.9), 2.15) * (0.78 + 0.45 * inten);

    // Pinpoint cosmic stars embedded in the dark indigo rift
    float2 starCell = floor(float2(uStream * 6.5, vRad * 6.5));
    float2 starLocal = frac(float2(uStream * 6.5, vRad * 6.5)) - 0.5;
    float starRand = Hash21(starCell + uSeed);
    float starDot = step(0.84, starRand) * exp(-dot(starLocal, starLocal) * 42.0) * (0.65 + 0.35 * sin(t * 9.0 + starRand * 30.0));

    float widthPinch = lerp(0.18, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.28, safeFrac));
    float innerR = lerp(0.91, 0.42, widthPinch) + (neb - 0.5) * 0.20;
    float outerR = 0.988 + (neb - 0.5) * 0.045;
    float band = smoothstep(innerR - 0.05, innerR + 0.07, r) * (1.0 - smoothstep(outerR - 0.04, outerR + 0.015, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * pow(saturate(1.0 - safeFrac), 1.02);
    float razorRim = exp(-pow((r - 0.94 + (neb - 0.5) * 0.022) / lerp(0.010, 0.026, widthPinch), 2.0)) * edgeEnv;
    float goldFiligree = exp(-pow((r - 0.855) / 0.022, 2.0)) * (0.55 + 0.45 * sin(uStream * 4.5)) * edgeEnv * 0.65;
    float innerAura = exp(-pow((r - 0.86) / 0.115, 2.0)) * edgeEnv * 0.78;

    float3 col = lerp(uVoidMidnight, uAstralViolet, saturate(neb * 1.15 + innerAura * 0.72));
    col = lerp(col, uCyanConstell, saturate(astralVeins * 0.95));
    col += uCultistGold * (goldFiligree * (0.75 + 0.35 * inten));
    col += uStarlightRim * (razorRim * (1.22 + 0.35 * inten) + starDot * 1.25 * band + astralVeins * astralVeins * 0.55);

    float alpha = saturate(max(band * (0.90 + 0.10 * neb), razorRim * 0.98)) * arcEnv * op;
    return float4(saturate(col) * alpha, alpha);
}

technique AstralScytheSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
