// Radiant Relativistic Gargantua Black Hole shader for Mina Phase 2 Abyss.
// D3DCompiler effect target fx_2_0, pixel shader ps_3_0.
sampler2D DummyTex : register(s0);

float uTime;
float uOpacity;      // 0..1 overall opacity
float uDiskTilt;     // Radians, default ~ -0.44
float uSpinSpeed;    // Accretion swirl speed multiplier
float uIntensity;    // Brightness multiplier (default ~ 0.98 — vivid & incandescent!)

float Sq(float x)
{
    return x * x;
}

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ValueNoise(float2 p)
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

float Fbm3(float2 p)
{
    float v = 0.0;
    float a = 0.54;
    float2x2 m = float2x2(0.80, -0.60, 0.60, 0.80);
    v += a * ValueNoise(p); p = mul(m, p) * 2.04 + float2(3.1, 1.7); a *= 0.50;
    v += a * ValueNoise(p); p = mul(m, p) * 2.03 + float2(5.7, 2.9); a *= 0.50;
    v += a * ValueNoise(p);
    return v;
}

float3 RadiantBlackbodyRamp(float h)
{
    h = saturate(h);
    float3 c0 = float3(0.025, 0.003, 0.002);
    float3 c1 = float3(0.76, 0.11, 0.015);
    float3 c2 = float3(1.00, 0.42, 0.04);
    float3 c3 = float3(1.00, 0.82, 0.30);
    float3 c4 = float3(1.00, 0.99, 0.93);

    float3 col = lerp(c0, c1, smoothstep(0.00, 0.24, h));
    col = lerp(col, c2, smoothstep(0.20, 0.50, h));
    col = lerp(col, c3, smoothstep(0.46, 0.78, h));
    col = lerp(col, c4, smoothstep(0.74, 0.98, h));
    return col;
}

float4 GargantuaPS(float2 uv : TEXCOORD0) : COLOR0
{
    float texMask = tex2D(DummyTex, uv).a;
    float op = saturate(uOpacity) * saturate(texMask);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 q = (uv - 0.5) * 2.0;

    float edgeDist = length(q);
    float quadFade = 1.0 - smoothstep(0.82, 0.99, edgeDist);
    if (quadFade <= 0.001)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ca = cos(-uDiskTilt);
    float sa = sin(-uDiskTilt);
    float2 p = float2(q.x * ca - q.y * sa, q.x * sa + q.y * ca);

    float r = length(p);
    float R = 0.258;
    float t = fmod(uTime, 1000.0) * max(0.30, uSpinSpeed);

    // 1. Pitch-black shadow core (event horizon)
    float shadowMask = 1.0 - smoothstep(R - 0.014, R + 0.010, r);

    // 2. Blazing razor-sharp white-hot photon ring right at r == R
    float photonSharp = exp(-Sq((r - R) / 0.013));
    float photonSoft = exp(-Sq((r - R) / 0.040));
    float photonHeat = photonSharp * 1.48 + photonSoft * 0.44;

    // 3. Gravitationally lensed upper & lower arches
    float2 pUp = p - float2(0.0, -0.022);
    float rUp = length(pUp);
    float angUp = atan2(pUp.y, pUp.x);
    float upBand = exp(-Sq((rUp - (R + 0.054)) / 0.084)) * smoothstep(0.10, -0.14, p.y);
    float upSwirl = Fbm3(float2(angUp * 3.5 - t * 0.82, rUp * 13.0 - t * 0.36));
    float upperArch = upBand * (0.42 + 0.86 * upSwirl) * smoothstep(R - 0.008, R + 0.016, r);

    float2 pDown = p - float2(0.0, 0.014);
    float rDown = length(pDown);
    float angDown = atan2(pDown.y, pDown.x);
    float downBand = exp(-Sq((rDown - (R + 0.025)) / 0.046)) * smoothstep(-0.04, 0.14, p.y);
    float downSwirl = Fbm3(float2(angDown * 4.0 + t * 0.72, rDown * 13.5));
    float lowerArch = downBand * (0.44 + 0.74 * downSwirl) * smoothstep(R - 0.008, R + 0.016, r);

    // 4. Wide tilted incandescent accretion disk with crisp swirling plasma rings
    float diskYShift = 0.048;
    float2 dp = float2(p.x, (p.y - diskYShift) / 0.252);
    float rd = length(dp);
    float angD = atan2(dp.y, dp.x);

    float innerEdge = smoothstep(0.20, 0.34, rd);
    float outerEdge = 1.0 - smoothstep(0.55, 0.94, rd);
    float radialCore = exp(-Sq((rd - 0.36) / 0.22));
    float diskEnv = innerEdge * outerEdge * (0.50 + 0.68 * radialCore);

    float shearAng = angD + 3.5 / max(0.24, rd) - t * 1.12;
    float n1 = Fbm3(float2(cos(shearAng) * 2.5 + rd * 5.8, sin(shearAng) * 2.5 - t * 0.42));
    float n2 = Fbm3(float2(rd * 16.5 - t * 0.68, angD * 2.8 + rd * 4.5));
    float ringStripes = 0.58 + 0.42 * sin(rd * 24.0 - t * 2.2 + n1 * 3.8);
    float streaks = (0.38 + 0.74 * n1 * (0.58 + 0.62 * n2)) * (0.72 + 0.38 * ringStripes);

    float beaming = 0.82 + 0.32 * smoothstep(-0.85, 0.85, p.x * 0.55 - p.y * 0.85);

    // Front glowing equatorial plasma belt crossing IN FRONT of the lower half of the shadow
    float beltCurveY = diskYShift + 0.062 * sqrt(saturate(1.0 - p.x * p.x * 1.35));
    float frontBelt = smoothstep(-0.045, 0.085, p.y - diskYShift) * exp(-Sq((p.y - beltCurveY) / 0.084));
    float frontBridge = frontBelt * (1.0 - smoothstep(0.48, 0.92, abs(p.x))) * (0.58 + 0.62 * n1);

    float diskBack = diskEnv * streaks * beaming * (1.0 - shadowMask);
    float diskFront = (diskEnv * smoothstep(-0.02, 0.14, p.y - diskYShift) * 0.78 + frontBridge * 1.02) * streaks * beaming;

    // 5. Warm outer ember corona radiating smoothly into deep space
    float outerGlow = exp(-Sq(r / 0.54)) * 0.24 * (1.0 - shadowMask * 0.88);
    float diskHaze = exp(-Sq(rd / 0.74)) * 0.22 * (1.0 - shadowMask * 0.80);

    float backEnergy = diskBack * 1.14 + upperArch * 1.06 + lowerArch * 0.84 + outerGlow + diskHaze;
    float frontEnergy = diskFront * 1.16 + photonHeat;
    float innerRimLeak = shadowMask * exp(-Sq((R - r) / 0.030)) * 0.18;

    float rawHeat = (backEnergy * (1.0 - shadowMask) + frontEnergy + innerRimLeak) * clamp(uIntensity, 0.35, 1.35);

    // Gentle filmic shoulder: preserves fiery orange-gold filaments while letting the core & photon ring BLAZE white-hot!
    float filmicHeat = rawHeat / (1.0 + rawHeat * 0.34);
    float3 plasmaRgb = RadiantBlackbodyRamp(filmicHeat);

    float hotGleam = smoothstep(0.84, 1.38, rawHeat);
    plasmaRgb = saturate(plasmaRgb + float3(0.32, 0.28, 0.20) * (hotGleam * 0.65 + photonSharp * 0.55));

    float plasmaAlpha = saturate(rawHeat * 1.28);
    float finalAlpha = saturate(max(shadowMask, plasmaAlpha)) * quadFade * op;
    float3 outRgb = plasmaRgb * quadFade * op;

    return float4(saturate(outRgb), finalAlpha);
}

technique GargantuaBlackHole
{
    pass P0
    {
        PixelShader = compile ps_3_0 GargantuaPS();
    }
}
