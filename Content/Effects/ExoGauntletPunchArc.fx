// UPGRADED Exo-Engineer Fist Kinetic Punch Arc Shader (Exo-Engineer Gauntlets v94_1 — Tier 9).
// -25% overall opacity, strongly translucent along the early trail and progressively denser toward the leading
// fist edge, with high-tech engineer pressure chevrons & a focused kinetic air-compression head!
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

float3 uExoDark;
float3 uExoMint;
float3 uExoCyan;
float3 uExoGold;
float3 uExoCore;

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

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    // -25% общей непрозрачности
    float op = saturate(uOpacity) * texA * 0.75;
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
    if (r >= 1.04 || r <= 0.22)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);

    // Компактная дуга удара кулака вместо длинного лезвия меча!
    float arcLen = clamp(uArcLength * 0.68, 0.22, 3.80);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.02 || arcFrac < -0.05)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.04, 0.035, arcFrac);
    // В начале (хвосте) сильно прозрачный, к ведущей кромке кулака быстро уплотняется!
    float tailLin = smoothstep(0.96, 0.0, safeFrac);
    float fistRamp = tailLin * tailLin * (0.24 + 0.76 * tailLin);
    float arcEnv = headEnv * fistRamp;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float n1 = Noise2D(float2(safeFrac * 7.5 + t * 5.0 + uSeed, r * 6.5));
    float n2 = Noise2D(float2(safeFrac * 15.0 - t * 8.0, r * 11.0 + n1 * 1.4));

    float inR = lerp(0.56, 0.80, safeFrac) + (n1 - 0.5) * 0.07;
    float outR = 0.94 + (n2 - 0.5) * 0.025;
    float band = smoothstep(inR - 0.05, inR + 0.08, r) * (1.0 - smoothstep(outR - 0.03, outR + 0.025, r));
    float radPos = saturate((r - inR) / max(0.06, outR - inR));

    // Высокотехнологичная инженерная разметка: шевроны давления + сетка телеметрии
    float chevronCoord = frac(safeFrac * 9.0 + abs(radPos - 0.62) * 1.4 - t * 3.5);
    float chevron = smoothstep(0.84, 0.96, chevronCoord) * (1.0 - smoothstep(0.96, 1.0, chevronCoord)) * band;
    float techTicks = smoothstep(0.76, 0.94, abs(sin(safeFrac * 42.0))) * smoothstep(0.60, 0.85, radPos) * band * 0.55;

    // Плотная ударная кромка кулака впереди дуги (самая заметная часть!)
    float frontBoost = smoothstep(0.54, 0.0, safeFrac);
    float dRim = (r - (outR - 0.020)) / 0.034;
    float rimGlow = exp(-(dRim * dRim)) * headEnv * (0.32 + 0.68 * frontBoost);
    float dCore = (r - (outR - 0.014)) / 0.011;
    float rimCore = exp(-(dCore * dCore)) * headEnv * frontBoost;

    // Сгусток ударного сжатия воздуха прямо в голове удара кулака
    float dNose = safeFrac / 0.14;
    float dNoseR = (radPos - 0.72) / 0.30;
    float fistImpactHead = exp(-(dNose * dNose + dNoseR * dNoseR)) * band;

    float3 col = lerp(uExoDark, uExoMint * 0.58, saturate(radPos * 0.85 + 0.15));
    col += uExoMint * (band * (0.48 + 0.42 * radPos) + rimGlow * (1.05 + 0.25 * surge) + fistImpactHead * 1.15);
    col += uExoCyan * (band * radPos * 0.72 + chevron * 1.15 + rimGlow * 0.65);
    col += uExoGold * (techTicks * (0.95 + 0.35 * surge) + chevron * 0.55 + fistImpactHead * 0.45);
    col += uExoCore * (rimCore * 1.38 + fistImpactHead * 0.88);

    // Профиль прозрачности: сильно прозрачное начало/тело -> плотная кромка и голова удара!
    float bodyA = band * lerp(0.16, 0.62, radPos * radPos);
    float alpha = saturate(max(bodyA, max(rimGlow * 0.92, max(fistImpactHead * 0.96, chevron * 0.72)))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique ExoGauntletPunchArc
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
