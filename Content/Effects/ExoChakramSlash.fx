// ULTIMATE Draedon Cyber-Emerald Tactical Radar Sweep + Subtle Holographic Grid (Prism-Halo Chakram v92_4 — Tier 9).
// Vivid scientific green phosphor sweep, delicate low-contrast inner holo-grid, thin concentric range-finder arcs,
// 36 outer degree ticks, leading scan needle, and golden radar ping blips!
// Standard MainPS signature, ZERO uMode, ZERO pow().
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

float3 uTechDark;
float3 uExoCyan;
float3 uExoEmerald;
float3 uExoGold;
float3 uPrismWhite;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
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
    float surge = saturate(uSurge);

    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.84, 0.99, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = qNorm * 1.06;
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.24, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.055 || r <= 0.14)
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
    float headEnv = smoothstep(-0.022, 0.036, arcFrac);
    float headPinch = smoothstep(-0.02, 0.08, arcFrac);
    float tailEnv = smoothstep(1.02, 0.08, safeFrac);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float widthPinch = lerp(0.32, 1.0, headPinch) * lerp(0.26, 1.0, smoothstep(1.0, 0.15, safeFrac));
    float inR = lerp(0.84, 0.24, widthPinch);
    float outR = 0.93;
    float band = smoothstep(inR - 0.02, inR + 0.03, r) * (1.0 - smoothstep(outR - 0.015, outR + 0.015, r));
    float radPos = saturate((r - inR) / max(0.08, outR - inR));

    // Delicate, subtle holographic grid inside the radar band (clean & not overpowering!)
    float gu = safeFrac * 22.0 + t * 5.0 + uSeed;
    float gv = radPos * 5.0;
    float subRad = smoothstep(0.90, 0.98, abs(frac(gv) - 0.5) * 2.0);
    float subAng = smoothstep(0.91, 0.98, abs(frac(gu) - 0.5) * 2.0);
    float subtleGrid = max(subRad, subAng) * band * (0.26 + 0.20 * exp(-safeFrac * 2.0));

    // Exponential cyber-green radar phosphor glow decaying behind the leading scan beam
    float phosphor = exp(-safeFrac * 2.8) * band * (0.28 + 0.52 * radPos);

    // 4 thin concentric range-finder arcs
    float dR1 = (r - 0.88) / 0.008;
    float dR2 = (r - 0.72) / 0.007;
    float dR3 = (r - 0.54) / 0.007;
    float dR4 = (r - 0.36) / 0.007;
    float r1 = exp(-(dR1 * dR1)) * band;
    float r2 = exp(-(dR2 * dR2)) * band;
    float r3 = exp(-(dR3 * dR3)) * band * smoothstep(-0.10, 0.20, sin(worldAng * 12.0 + t * 5.0 + uSeed));
    float r4 = exp(-(dR4 * dR4)) * band * smoothstep(0.0, 0.25, sin(worldAng * 8.0 - t * 4.0 - uSeed));
    float rangeRings = saturate(r1 + r2 * 0.85 + r3 * 0.70 + r4 * 0.55);

    // 36 degree calibration ticks along outer radar rim
    float tickAng = smoothstep(0.86, 0.97, abs(cos(worldAng * 18.0 + uSeed)));
    float dTick = (r - 0.84) / 0.032;
    float ticks = tickAng * exp(-(dTick * dTick)) * band * (0.45 + 0.55 * exp(-safeFrac * 2.0));

    // Leading radar scan needle
    float dLead = arcFrac / 0.024;
    float leadBeam = exp(-(dLead * dLead)) * band;

    // Radar ping blips
    float2 bCell = floor(float2(worldAng * 4.5 + 10.0, r * 5.0));
    float bRnd = Hash21(bCell + float2(floor(t * 2.5), uSeed));
    float2 bOff = frac(float2(worldAng * 4.5 + 10.0, r * 5.0)) - 0.5;
    float bDist = length(bOff) / 0.14;
    float blips = step(0.83, bRnd) * exp(-(bDist * bDist)) * band * exp(-safeFrac * 1.8);

    // Razor emerald-green outer blade rim
    float edgeEnv = smoothstep(-0.01, 0.04, arcFrac) * saturate(1.0 - safeFrac * 0.65);
    float dOut = (r - (outR - 0.008)) / 0.013;
    float dCyn = (r - (outR - 0.026)) / 0.018;
    float dHot = (r - (outR - 0.009)) / 0.006;
    float rimOut = exp(-(dOut * dOut)) * edgeEnv;
    float rimCyn = exp(-(dCyn * dCyn)) * edgeEnv;
    float rimHot = exp(-(dHot * dHot)) * edgeEnv;

    float3 col = uTechDark * (0.35 * band);
    col += uExoEmerald * (phosphor * 1.08 + subtleGrid * 0.72 + rangeRings * (1.04 + 0.18 * surge) + ticks * 0.96 + leadBeam * 1.28 + rimOut * 1.25);
    col += uExoCyan * (phosphor * 0.30 + rimCyn * (1.12 + 0.16 * surge) + r2 * 0.52);
    col += uExoGold * (blips * 1.45 + (ticks * leadBeam) * 1.12);
    col += uPrismWhite * (leadBeam * 1.18 + rimHot * 1.56 + blips * 0.85);

    float alpha = saturate(max(phosphor * 0.76, max(subtleGrid * 0.54, max(rangeRings * 0.90, max(ticks * 0.85, max(leadBeam * 0.98, max(rimOut * 0.98, blips * 0.95))))))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
