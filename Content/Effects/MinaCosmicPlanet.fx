// Branchless 3D Cosmic Planets, Saturn, Gas Giants & Relativistic Pulsars shader (v66).
// D3DCompiler effect target fx_2_0, pixel shader ps_3_0.
sampler2D DummyTex : register(s0);

float uTime;
float uOpacity;
float4 uColorDark;
float4 uColorMid;
float4 uColorHot;
float4 uAtmoColor;
float4 uStyleA;   // x = bandWeight, y = crackWeight, z = ringWeight, w = pulsarWeight
float4 uStyleB;   // x = ringTiltRad, y = seed, z = ringGapStrength, w = spinSpeed

float Sq(float x)
{
    return x * x;
}

float Pow4(float x)
{
    float x2 = x * x;
    return x2 * x2;
}

float2 Rotate2D(float2 v, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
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

float4 CosmicPlanetPS(float2 uv : TEXCOORD0) : COLOR0
{
    float texMask = tex2D(DummyTex, uv).a;
    float op = saturate(uOpacity) * saturate(texMask);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = (uv - 0.5) * 2.0;
    float r = length(p);
    float quadFade = 1.0 - smoothstep(0.91, 0.995, r);
    if (quadFade <= 0.001)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 1000.0);
    float bandW   = saturate(uStyleA.x);
    float crackW  = saturate(uStyleA.y);
    float ringW   = saturate(uStyleA.z);
    float pulsarW = saturate(uStyleA.w);

    float ringTilt = uStyleB.x;
    float seed     = uStyleB.y;
    float gapStr   = saturate(uStyleB.z);
    float spinSpd  = max(0.10, uStyleB.w);

    // Радиус сферы: обычный = 0.60, окольцованный (Сатурн / газовый гигант) = 0.39, пульсар = 0.24!
    float R = lerp(0.60, 0.39, ringW);
    R = lerp(R, 0.24, pulsarW);

    float2 sp = p / R;
    float sr = length(sp);
    float sphereMask = 1.0 - smoothstep(0.955, 1.015, sr);
    float nz = sqrt(max(0.0001, 1.0 - min(0.9999, sr * sr)));
    float3 N = normalize(float3(sp.x, sp.y, nz));

    // Объёмное освещение и эффект Френеля
    float3 lightDir = normalize(float3(-0.56, -0.44, 0.70));
    float ndl = saturate(dot(N, lightDir));
    float fresnel = Pow4(saturate(1.0 - N.z));

    // Вращение текстуры сферы без atan2 (0 швов!)
    float spin = t * spinSpd + seed * 1.37;
    float2 rotXZ = Rotate2D(float2(N.x, N.z), spin);
    float2 surfCoord = float2(rotXZ.x * 2.5 + rotXZ.y * 1.35, N.y * 2.75) + float2(seed * 3.1, seed * 1.9);

    float nA = Fbm3(surfCoord);
    float nB = Fbm3(surfCoord * 2.15 + float2(nA * 1.40, -t * 0.28));
    float ridge = 1.0 - abs(nB * 2.0 - 1.0);
    float crack = Pow4(saturate(ridge));

    // 1. Базовая плазменная/солнечная поверхность (когда bandW == 0 и crackW == 0)
    float plasmaVal = saturate(0.32 + 0.68 * nA + 0.30 * crack);
    float3 colPlasma = lerp(uColorDark.rgb, uColorMid.rgb, smoothstep(0.15, 0.62, plasmaVal));
    colPlasma = lerp(colPlasma, uColorHot.rgb, smoothstep(0.54, 0.95, plasmaVal + ndl * 0.22));
    colPlasma += uColorHot.rgb * fresnel * 0.55;

    // 2. Полосатый газовый гигант / Сатурн (bandW -> 1.0)
    float bandPhase = N.y * 8.2 + (nA - 0.5) * 1.35 + (nB - 0.5) * 0.55;
    float bandWave = 0.5 + 0.5 * sin(bandPhase * 3.14159 + seed);
    float bandFine = 0.5 + 0.5 * sin(bandPhase * 7.5 - seed * 1.7);
    float3 colBand = lerp(uColorDark.rgb, uColorMid.rgb, bandWave);
    colBand = lerp(colBand, uColorHot.rgb, smoothstep(0.58, 0.96, bandFine * bandWave + 0.25 * nB));
    colBand = colBand * (0.24 + 0.88 * ndl) + uAtmoColor.rgb * fresnel * 0.78;

    // 3. Раскалённая магмовая / пустотная трещиноватая планета (crackW -> 1.0)
    float3 rockBase = lerp(uColorDark.rgb, uColorDark.rgb * 2.6 + uColorMid.rgb * 0.22, ndl * 0.85 + 0.15 * nA);
    float lavaMask = saturate(crack * 1.65 + smoothstep(0.66, 0.90, nA) * 0.38);
    float3 lavaCol = lerp(uColorMid.rgb, uColorHot.rgb, smoothstep(0.32, 0.90, lavaMask));
    float3 colCrack = lerp(rockBase, lavaCol, lavaMask) + uAtmoColor.rgb * fresnel * (0.65 + 0.35 * nB);

    // 4. Релятивистский пульсар (нейтронное ядро, pulsarW -> 1.0)
    float3 colPulsarCore = lerp(uColorMid.rgb, uColorHot.rgb, smoothstep(0.15, 0.85, N.z + 0.25 * nB)) + float3(0.45, 0.55, 0.65) * fresnel;

    // Бесшовное ветвенезависимое смешивание поверхности!
    float3 sphereRgb = lerp(colPlasma, colBand, bandW);
    sphereRgb = lerp(sphereRgb, colCrack, crackW);
    sphereRgb = lerp(sphereRgb, colPulsarCore, pulsarW);

    // Внешняя атмосфера / корона вокруг планеты
    float distOut = max(0.0, sr - 0.95);
    float coronaDecay = lerp(5.0, 2.2, pulsarW);
    float corona = exp(-distOut * coronaDecay) * (0.56 + 0.28 * Fbm3(p * 3.6 - float2(t * 0.55, seed)));
    float3 col = uAtmoColor.rgb * corona * lerp(0.95, 1.35, pulsarW);
    float alpha = saturate(corona * lerp(0.82, 0.96, pulsarW));

    // 5. 3D-КОЛЬЦА САТУРНА И ГАЗОВЫХ ГИГАНТОВ (полностью ветвенезависимые, без `bool`!)
    float2 rp = Rotate2D(p, -ringTilt);
    float ringR = length(float2(rp.x, rp.y / 0.29));
    float ringEnv = smoothstep(R * 1.24, R * 1.38, ringR) * (1.0 - smoothstep(R * 2.22, R * 2.42, ringR));
    // Щель Кассини (тёмный разрыв в кольцах Сатурна!)
    float cassiniGap = 1.0 - gapStr * 0.82 * exp(-Sq((ringR - R * 1.82) / (R * 0.085)));
    float rStripes = 0.45 + 0.55 * sin(ringR * 44.0 + seed * 3.0);
    float rFine = 0.74 + 0.26 * sin(ringR * 98.0 - t * 1.8);
    float ringAlphaAll = saturate(ringEnv * cassiniGap * (0.50 + 0.50 * rStripes) * rFine * 0.94) * ringW;
    float3 ringColBase = lerp(uColorMid.rgb, uColorHot.rgb, rStripes * 0.72 + 0.18);
    ringColBase = lerp(ringColBase, uAtmoColor.rgb, 0.28);

    float isFrontRing = smoothstep(-0.015, 0.015, rp.y);
    float backRingAlpha = ringAlphaAll * (1.0 - isFrontRing);
    float frontRingAlpha = ringAlphaAll * isFrontRing;
    float backShadow = 0.36 + 0.64 * smoothstep(R * 0.72, R * 1.18, abs(rp.x));

    // 6. ДВОЙНЫЕ ВРАЩАЮЩИЕСЯ РЕЛЯТИВИСТСКИЕ ДЖЕТЫ ПУЛЬСАРА (pulsarW -> 1.0!)
    float jetSpin = ringTilt + t * 2.35;
    float2 jp = Rotate2D(p, -jetSpin);
    float jetWidth = 0.022 + 0.115 * abs(jp.x);
    float jetCore = exp(-Sq(jp.y / jetWidth)) * smoothstep(0.08, 0.28, abs(jp.x)) * (1.0 - smoothstep(0.68, 0.98, abs(jp.x)));
    float jetPulse = 0.76 + 0.24 * sin(abs(jp.x) * 24.0 - t * 14.0);
    float jetMag = saturate(jetCore * jetPulse * 1.35) * pulsarW;

    // Тонкое магнитное экваториальное кольцо пульсара
    float magR = length(float2(jp.y, jp.x / 0.32));
    float magRing = exp(-Sq((magR - 0.52) / 0.045)) * 0.68 * pulsarW;
    float3 pulsarFxRgb = lerp(uAtmoColor.rgb, float3(1.0, 1.0, 1.0), saturate(jetCore * 0.85)) * (jetMag + magRing);
    float pulsarFxAlpha = saturate(jetMag * 0.95 + magRing * 0.85);

    // Финальный 3D-композитинг: корона -> заднее кольцо -> сфера -> переднее кольцо -> джеты пульсара!
    col = lerp(col, ringColBase * backShadow, backRingAlpha);
    alpha = max(alpha, backRingAlpha);

    col = lerp(col, sphereRgb, sphereMask);
    alpha = max(alpha, sphereMask);

    col = lerp(col, ringColBase * 1.12, frontRingAlpha);
    alpha = max(alpha, frontRingAlpha);

    col += pulsarFxRgb;
    alpha = max(alpha, pulsarFxAlpha);

    return float4(saturate(col) * quadFade * op, saturate(alpha) * quadFade * op);
}

technique CosmicPlanet
{
    pass P0
    {
        PixelShader = compile ps_3_0 CosmicPlanetPS();
    }
}
