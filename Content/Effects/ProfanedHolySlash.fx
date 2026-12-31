// ULTIMATE Post-Profaned Guardians Holy Flame Sword Slash Shader (Profaned Sanctum Aegis — Tier 7).
// Charred profaned basalt contrast edge, molten amber-gold sacred fire currents, illuminated golden
// filigree streaks, floating profaned ember sparks, and a razor incandescent white-gold cutting edge.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the sword sweep
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.24..6.22)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.24..1.0)
float uHolySurge;     // 0..1 intensifies golden brilliance (max on Shield Bash & Counter-Attack!)
float uSeed;

float3 uBasaltChar;   // Deep charred profaned obsidian-basalt base
float3 uAmberFlame;   // Rich molten profaned amber-orange fire
float3 uSanctumGold;  // Radiant antique paladin gold filaments
float3 uHolyCore;     // Incandescent white-gold sacred edge & sparks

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
    float surge = saturate(uHolySurge);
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
    float arcLen = clamp(uArcLength, 0.24, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.03 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.035, 0.075, arcFrac);
    float headPinch = smoothstep(-0.02, 0.16, arcFrac);
    float tailEnv = smoothstep(1.02, 0.44, safeFrac) * pow(saturate(1.0 - safeFrac * 0.54), 0.90);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Forward-flowing profaned holy flame + sacred gold filigree veins
    float uStream = safeFrac * 5.2 + t * 3.0 + uSeed;
    float vRad = r * 7.2;
    float n1 = Fbm3(float2(uStream * 0.88, vRad * 0.72));
    float n2 = Fbm3(float2(uStream * 1.85 + n1 * 2.1, vRad * 1.48 - n1 * 1.5));
    float holyVeins = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0) * 3.2), 2.1);

    // Floating holy ember flecks inside the sweep
    float2 emberCell = floor(float2(uStream * 6.4, vRad * 6.4));
    float2 emberLoc = frac(float2(uStream * 6.4, vRad * 6.4)) - 0.5;
    float emberRand = Hash21(emberCell + uSeed);
    float embers = step(0.84, emberRand) * exp(-dot(emberLoc, emberLoc) * 40.0)
                 * (0.65 + 0.35 * sin(t * 11.0 + emberRand * 24.0));

    float widthPinch = lerp(0.18, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.30, safeFrac));
    float innerR = lerp(0.92, 0.46, widthPinch) + (n1 - 0.5) * 0.18;
    float outerR = 0.988 + (n2 - 0.5) * 0.030;
    float band = smoothstep(innerR - 0.035, innerR + 0.055, r) * (1.0 - smoothstep(outerR - 0.032, outerR + 0.012, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * pow(saturate(1.0 - safeFrac), 1.02);
    float razorRim = exp(-pow((r - 0.946) / lerp(0.009, 0.023, widthPinch), 2.0)) * edgeEnv;
    float goldFiligree = exp(-pow((r - 0.845) / 0.022, 2.0)) * (0.55 + 0.45 * sin(uStream * 4.2)) * edgeEnv * 0.72;
    float innerGlow = exp(-pow((r - 0.865) / 0.105, 2.0)) * edgeEnv * 0.76;

    float3 col = lerp(uBasaltChar, uAmberFlame, saturate(n1 * 1.15 + innerGlow * 0.65));
    col = lerp(col, uSanctumGold, saturate(holyVeins * 0.95 + goldFiligree * 0.85));
    col += uSanctumGold * (razorRim * 0.65 + goldFiligree * 0.55);
    col += uHolyCore * (razorRim * razorRim * (1.28 + 0.38 * surge) + embers * 1.35 * band + holyVeins * holyVeins * 0.52);

    float bodyA = band * (0.48 + 0.28 * max(holyVeins, n1 * 0.75));
    float detailA = max(razorRim * 0.96, max(goldFiligree * 0.85, embers * 0.95 * band));
    float alpha = saturate(max(bodyA, detailA)) * arcEnv * op;
    return float4(saturate(col) * alpha, alpha);
}

technique ProfanedHolySlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
