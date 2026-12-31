// ULTIMATE 5-Element Celestial Luminite Arsenal 2.5D/3D Translucent Trail Shader (Sovereign's Pantheon — Tier 7).
// High-visibility translucent plasma interior (lets bullets & bosses read cleanly through the sweep)
// paired with razor-sharp luminous cutting rims and 4 continuous elemental micro-detail channels (ZERO uMode).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the slash
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.22..6.22)
float uEllipseRot;    // 2.5D/3D plane rotation in radians
float uScaleY;        // 2.5D/3D perspective squash (0.22..1.0)
float uIntensity;     // 0..1 brightness boost
float uSeed;

float4 uDetailWeights; // x = Solar Flame, y = Vortex Lightning, z = Nebula/Stardust Stars, w = Luminite Crystals
float3 uDarkCol;       // Deep shadow contrast tone
float3 uMidCol;        // Rich primary elemental tone
float3 uBrightCol;     // Blazing energetic filaments & veins
float3 uCoreCol;       // Incandescent cutting rim & sparks

float Hash11(float x)
{
    float p = frac(x * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float LNoise1D(float x)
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
    float safeSy = clamp(uScaleY, 0.22, 1.0);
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
    float headPinch = smoothstep(-0.02, 0.16, arcFrac);
    float tailEnv = smoothstep(1.02, 0.44, safeFrac) * pow(saturate(1.0 - safeFrac * 0.58), 0.95);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Forward-flowing translucent elemental filaments
    float uStream = safeFrac * 5.6 + t * 2.8 + uSeed;
    float vRad = r * 7.4;
    float n1 = Fbm3(float2(uStream * 0.90, vRad * 0.72));
    float n2 = Fbm3(float2(uStream * 1.85 + n1 * 2.1, vRad * 1.45 - n1 * 1.6));
    float veins = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0) * 3.1), 2.0);

    float wFlame = uDetailWeights.x;
    float wBolt  = uDetailWeights.y;
    float wStar  = uDetailWeights.z;
    float wCrys  = uDetailWeights.w;

    float dFlame = smoothstep(0.32, 0.84, 0.5 + 0.5 * sin(vRad * 2.6 + n1 * 6.5 - uStream * 2.5)) * wFlame;

    float tSnap = floor(t * 24.0) * 1.37 + uSeed * 3.1;
    float zig = (LNoise1D(safeFrac * 32.0 + tSnap) - 0.5) * 0.14 + (LNoise1D(safeFrac * 74.0 - tSnap * 1.5) - 0.5) * 0.06;
    float dBolt = exp(-pow((r - (0.81 + zig)) / 0.014, 2.0))
                * smoothstep(0.05, 0.15, safeFrac) * smoothstep(0.86, 0.54, safeFrac) * wBolt;

    float2 starCell = floor(float2(uStream * 7.0, vRad * 7.0));
    float2 starLoc = frac(float2(uStream * 7.0, vRad * 7.0)) - 0.5;
    float starRand = Hash21(starCell + uSeed);
    float dStar = step(0.83, starRand) * exp(-dot(starLoc, starLoc) * 38.0)
                * (0.65 + 0.35 * sin(t * 10.0 + starRand * 24.0)) * wStar;

    float cGrid = abs(frac(uStream * 2.4 + vRad * 1.6) - 0.5) + abs(frac(uStream * 2.4 - vRad * 1.6) - 0.5);
    float dCrys = smoothstep(0.76, 0.96, cGrid) * wCrys;

    // Sleeker translucent ribbon profile so center of screen stays clean & readable
    float widthPinch = lerp(0.18, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.30, safeFrac));
    float innerR = lerp(0.92, 0.50, widthPinch) + (n1 - 0.5) * 0.16;
    float outerR = 0.988 + (n2 - 0.5) * 0.030;
    float band = smoothstep(innerR - 0.035, innerR + 0.055, r) * (1.0 - smoothstep(outerR - 0.032, outerR + 0.012, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * pow(saturate(1.0 - safeFrac), 1.05);
    float razorRim = exp(-pow((r - 0.944) / lerp(0.009, 0.022, widthPinch), 2.0)) * edgeEnv;
    float innerGlow = exp(-pow((r - 0.865) / 0.10, 2.0)) * edgeEnv * 0.70;

    float3 col = lerp(uDarkCol, uMidCol, saturate(n1 * 1.15 + innerGlow * 0.65));
    col = lerp(col, uBrightCol, saturate(veins * 0.95 + dFlame * 0.68 + dCrys * 0.68));
    col += uBrightCol * (razorRim * 0.65 + dBolt * 0.92 + dCrys * 0.45);
    col += uCoreCol * (razorRim * razorRim * (1.22 + 0.30 * inten) + dBolt * 1.12 + dStar * 1.42 * band + veins * veins * 0.45);

    // Translucent gossamer body + crisp luminous edge & micro-details for high combat visibility!
    float bodyA = band * (0.34 + 0.24 * max(veins, n1 * 0.65));
    float detailA = max(razorRim * 0.86, max(dBolt * 0.88, dStar * 0.92 * band));
    float alpha = saturate(max(bodyA, detailA)) * arcEnv * op;
    return float4(saturate(col) * alpha, alpha);
}

technique CelestialArsenalTrail
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
