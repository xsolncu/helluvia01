// NEW Flagship Fast Pitch-Black & Pure Scarlet-Crimson Dissolve Shader (Helluvia Sovereign Blade v100 — Tier 10).
// Rapidly dissolves residual greatsword arcs into dark void-obsidian shreds rimmed with deep ruby-scarlet embers!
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
float uDissolve01;
float uSeed;

float3 uVoidBlack;
float3 uDeepCrimson;
float3 uPureScarlet;
float3 uRubyFlash;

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

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float diss = saturate(uDissolve01);
    float invD = 1.0 - diss;
    float op = saturate(uOpacity) * texA * (invD * (0.35 + 0.65 * invD));
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);

    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.85, 0.992, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = qNorm * 1.08;
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.06 || r <= 0.08)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.28, 6.24);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.04 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headProg = saturate(1.0 - safeFrac);
    float headEnv = smoothstep(-0.025, 0.05, arcFrac);
    float tailEnv = smoothstep(1.03, 0.08, safeFrac);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uN = safeFrac * 7.8 - t * 2.8 + uSeed;
    float vN = r * 6.8 - diss * 2.2;
    float2 q;
    q.x = Fbm2(float2(uN * 0.9, vN * 0.9)) - 0.5;
    q.y = Fbm2(float2(uN * 0.9 + 5.7, vN * 0.9 + 2.3)) - 0.5;
    float field = Fbm2(float2(uN * 1.3, vN * 1.3) + q * lerp(1.6, 2.8, diss));

    float inR = lerp(0.86, 0.22, smoothstep(1.0, 0.16, safeFrac)) + (field - 0.5) * (0.22 + 0.14 * diss);
    float outR = 0.92 + diss * 0.05 + q.y * 0.06;
    float band = smoothstep(inR - 0.04, inR + 0.07, r) * (1.0 - smoothstep(outR - 0.03, outR + 0.025, r));

    float thresh = lerp(0.08, 0.94, diss * (0.70 + 0.30 * safeFrac));
    float keepMask = smoothstep(thresh - 0.07, thresh + 0.09, field) * band;
    float burnEdge = smoothstep(thresh - 0.11, thresh, field) * (1.0 - smoothstep(thresh, thresh + 0.13, field)) * band;

    float3 col = lerp(uVoidBlack, uDeepCrimson, saturate(field * 0.95 * headProg));
    col += uPureScarlet * (keepMask * 0.35 * headProg + burnEdge * 1.28);
    col += uRubyFlash * (burnEdge * 1.05 * invD);

    float alpha = saturate(max(keepMask * 0.94, burnEdge * 0.96)) * arcEnv * quadFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipSlashDissolve
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
