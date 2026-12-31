// ULTIMATE Gothic Cathedral Brimstone Censer-Whip Slash (Bell of the Brimstone Requiem v93 — Tier 9).
// Swirling charred obsidian-crimson brimstone flame body, twin vibrating acoustic bell-chord strings
// resonating along the arc, glowing molten sulfur veins, and a blazing incandescent scarlet-amber rim.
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

float3 uCharBlack;
float3 uDarkCrimson;
float3 uBrimstoneRed;
float3 uEmberOrange;
float3 uCoreWhite;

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
    if (r >= 1.055 || r <= 0.12)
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
    float headEnv = smoothstep(-0.025, 0.055, arcFrac);
    float headPinch = smoothstep(-0.02, 0.12, arcFrac);
    float tailEnv = smoothstep(1.02, 0.12, safeFrac);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 5.6 + t * 3.2 + uSeed;
    float vRad = r * 5.4;
    float n1 = Fbm2(float2(uStream, vRad));
    float n2 = Fbm2(float2(uStream * 1.85 - t * 4.4 + n1 * 2.0, vRad * 1.6));

    float widthPinch = lerp(0.24, 1.0, headPinch) * lerp(0.28, 1.0, smoothstep(1.0, 0.16, safeFrac));
    float inR = lerp(0.84, 0.28, widthPinch) + (n1 - 0.5) * 0.16;
    float outR = 0.92 + (n2 - 0.5) * 0.034;
    float band = smoothstep(inR - 0.04, inR + 0.07, r) * (1.0 - smoothstep(outR - 0.03, outR + 0.02, r));
    float radPos = saturate((r - inR) / max(0.06, outR - inR));

    // Twin vibrating acoustic bell harmonic chords resonating along the brimstone whip!
    float cPos1 = 0.68 + 0.052 * sin(safeFrac * 22.0 - t * 14.0 + uSeed);
    float cPos2 = 0.42 - 0.052 * sin(safeFrac * 26.0 + t * 12.0 - uSeed);
    float dC1 = (radPos - cPos1) / 0.042;
    float dC2 = (radPos - cPos2) / 0.036;
    float chord1 = exp(-(dC1 * dC1)) * band;
    float chord2 = exp(-(dC2 * dC2)) * band * 0.80;

    float veinS = abs(n2 * 2.0 - 1.0) * 14.0;
    float vein = exp(-(veinS * veinS)) * band;

    float edgeEnv = smoothstep(-0.01, 0.05, arcFrac) * saturate(1.0 - safeFrac * 0.68);
    float dRimB = (r - (outR - 0.012)) / 0.020;
    float dRimH = (r - (outR - 0.010)) / 0.008;
    float rimBrim = exp(-(dRimB * dRimB)) * edgeEnv;
    float rimHot = exp(-(dRimH * dRimH)) * edgeEnv;

    float3 col = lerp(uCharBlack, uDarkCrimson, saturate(n1 * 0.85 + 0.25));
    col += uBrimstoneRed * (band * n1 * 0.96 + chord1 * (1.15 + 0.25 * surge) + chord2 * 0.95 + rimBrim * (1.25 + 0.20 * surge) + vein * 0.86);
    col += uEmberOrange * (chord1 * 0.68 + rimBrim * 0.88 + vein * 0.72);
    col += uCoreWhite * (rimHot * 1.48 + (chord1 * chord1) * 0.58);

    float bodyA = band * lerp(0.45, 0.86, n1 * 0.55 + radPos * 0.45);
    float alpha = saturate(max(bodyA, max(rimBrim * 0.98, chord1 * 0.90))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique BrimstoneRequiemSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
