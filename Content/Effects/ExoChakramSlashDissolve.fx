// Clean Fast Tactical Radar-Arc Fade Shader (Prism-Halo Chakram v92_3 — PostDrawTiles, Skill bursts only).
// ZERO lingering wireframe grid: smoothly dissipates radar range rings and phosphor glow in a crisp pulse.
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

float3 uTechDark;
float3 uExoCyan;
float3 uExoEmerald;
float3 uExoGold;
float3 uPrismWhite;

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

    float diss = saturate(uDissolve01);
    float fade = (1.0 - diss) * (1.0 - diss);
    if (fade <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.84, 0.99, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = qNorm * 1.08;
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.24, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.08 || r <= 0.14)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.24, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.04 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float arcEnv = smoothstep(-0.02, 0.05, arcFrac) * smoothstep(1.02, 0.12, safeFrac);

    // Expanding thin radar echo arcs (NO mesh!)
    float dOut = (r - (0.92 + diss * 0.06)) / 0.014;
    float dMid = (r - (0.76 + diss * 0.04)) / 0.010;
    float rOut = exp(-(dOut * dOut));
    float rMid = exp(-(dMid * dMid)) * 0.72;
    float softPhosphor = exp(-safeFrac * 3.2) * smoothstep(0.55, 0.92, r) * (1.0 - smoothstep(0.92, 0.98, r)) * 0.36;

    float3 col = uExoEmerald * (rOut * 1.10 + rMid * 0.90 + softPhosphor);
    col += uExoCyan * (rOut * 0.65 + softPhosphor * 0.5);
    col += uPrismWhite * ((rOut * rOut) * 0.75);

    float alpha = saturate(max(rOut * 0.90, max(rMid * 0.75, softPhosphor))) * fade * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramSlashDissolve
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
