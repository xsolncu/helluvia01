// True Interstellar Gargantua Relativistic Black Hole shader (v51 + optional uCenterClear for centered 2x Web Surge).
// D3DCompiler effect target fx_2_0, pixel shader ps_3_0.
sampler2D DummyTex : register(s0);

float uTime;
float uOpacity;      // 0..1 overall opacity
float uDiskTilt;     // Radians, default ~ -0.44
float uSpinSpeed;    // Orbital filament flow speed
float uIntensity;    // Luminance multiplier (default ~ 0.98)
float uQuadAspect;   // Width / Height of drawn quad (default ~ 1.116 for 1.92 x 1.72 quad)
float uCenterClear;  // 0..1: 0.0 = 100% untouched v51 look; 1.0 = clears front disk inside shadow (centered 2x Web Surge)

float Sq(float x)
{
    return x * x;
}

float Pow4(float x)
{
    float x2 = x * x;
    return x2 * x2;
}

float Pow8(float x)
{
    float x4 = Pow4(x);
    return x4 * x4;
}

float Pow14(float x)
{
    float x2 = x * x;
    float x4 = x2 * x2;
    float x8 = x4 * x4;
    return x8 * x4 * x2;
}

// Полиномиальный smooth minimum (плавный S-переход от круговой линзы к 3D-плоскости диска)
float SmoothMin(float a, float b, float k)
{
    float h = max(k - abs(a - b), 0.0) / max(0.0001, k);
    return min(a, b) - h * h * k * 0.25;
}

// Поворот 2D-вектора (без atan2 — 0 швов разрыва +pi/-pi на 360°)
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

// Раскалённая палитра белого света Гаргантюа
float3 IncandescentWhiteHalo(float e)
{
    e = saturate(e);
    float3 c0 = float3(0.014, 0.011, 0.009);
    float3 c1 = float3(0.58, 0.42, 0.30);
    float3 c2 = float3(0.94, 0.85, 0.77);
    float3 c3 = float3(1.00, 0.98, 0.96);
    float3 c4 = float3(1.00, 1.00, 1.00);

    float3 col = lerp(c0, c1, smoothstep(0.00, 0.24, e));
    col = lerp(col, c2, smoothstep(0.18, 0.50, e));
    col = lerp(col, c3, smoothstep(0.42, 0.74, e));
    col = lerp(col, c4, smoothstep(0.68, 0.96, e));
    return col;
}

// Палитра массивного переднего аккреционного диска
float3 IncandescentDiskColor(float h, float whiteCrest)
{
    h = saturate(h);
    float3 d0 = float3(0.025, 0.010, 0.005);
    float3 d1 = float3(0.46, 0.18, 0.065);
    float3 d2 = float3(0.88, 0.50, 0.20);
    float3 d3 = float3(1.00, 0.86, 0.69);
    float3 d4 = float3(1.00, 0.99, 0.97);

    float3 col = lerp(d0, d1, smoothstep(0.00, 0.24, h));
    col = lerp(col, d2, smoothstep(0.20, 0.52, h));
    col = lerp(col, d3, smoothstep(0.46, 0.78, h));
    col = lerp(col, d4, smoothstep(0.72, 0.96, h));
    return lerp(col, float3(1.00, 0.99, 0.98), saturate(whiteCrest));
}

// Ближние яркие тонкие нити света (работают по нормализованному радиусу кольца uCoord ∈ [0..1])
float EvalInnerLightThreads(float uCoord, float innerStart, float outerEnd, float2 flowDir, float t, float freqMul)
{
    float u = saturate((uCoord - innerStart) / max(0.001, outerEnd - innerStart));
    float env = smoothstep(0.00, 0.16, u) * (1.0 - smoothstep(0.60, 1.00, u));
    if (env <= 0.001)
        return 0.0;

    float fadeOut = exp(-u * 1.05);
    float2 dirA = Rotate2D(flowDir, -t * 0.42);
    float2 dirB = Rotate2D(flowDir, t * 0.34);
    float flowA = Fbm3(dirA * 2.2 + float2(4.1, u * 4.8));
    float flowB = Fbm3(dirB * 3.8 + float2(8.3, u * 8.5));

    float w1 = 0.5 + 0.5 * sin(u * (27.0 * freqMul) + flowA * 0.80 - t * 0.52);
    float w2 = 0.5 + 0.5 * sin(u * (46.0 * freqMul) - flowB * 0.72 + t * 0.36);
    float hairA = Pow8(w1);
    float hairB = Pow14(w2);

    float wispBreak = 0.52 + 0.62 * flowA * (0.68 + 0.32 * flowB);
    return env * fadeOut * (0.58 * hairA + 0.50 * hairB) * wispBreak;
}

// Дальние ультра-тонкие полупрозрачные локоны света (последний виток еле заметен, мягко уходит в край диска!)
float EvalDistantGhostThreads(float uCoord, float farStart, float farEnd, float2 flowDir, float t, float freqMul)
{
    float u = saturate((uCoord - farStart) / max(0.001, farEnd - farStart));
    float env = smoothstep(0.00, 0.16, u) * (1.0 - smoothstep(0.76, 1.00, u));
    if (env <= 0.001)
        return 0.0;

    float distFade = exp(-u * 2.45);
    float2 dirA = Rotate2D(flowDir, -t * 0.30);
    float2 dirB = Rotate2D(flowDir, t * 0.24);
    float flowA = Fbm3(dirA * 2.0 + float2(3.1, u * 4.2 + 3.1));
    float flowB = Fbm3(dirB * 3.4 + float2(6.7, u * 7.4 + 6.7));

    float w1 = 0.5 + 0.5 * sin(u * (22.5 * freqMul) + flowA * 0.95 - t * 0.36);
    float w2 = 0.5 + 0.5 * sin(u * (36.0 * freqMul) - flowB * 0.85 + t * 0.26);
    float ghostA = Pow14(w1);
    float ghostB = Pow14(w2);

    float airyMask = 0.42 + 0.72 * flowA;
    return env * distFade * (0.44 * ghostA + 0.36 * ghostB) * airyMask;
}

float4 GargantuaPS(float2 uv : TEXCOORD0) : COLOR0
{
    float texMask = tex2D(DummyTex, uv).a;
    float op = saturate(uOpacity) * saturate(texMask);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 uvCentered = (uv - 0.5) * 2.0;
    float quadFade = 1.0 - smoothstep(0.88, 0.995, length(uvCentered));
    if (quadFade <= 0.001)
        return float4(0.0, 0.0, 0.0, 0.0);

    float aspect = max(1.0, uQuadAspect);
    float2 q = float2(uvCentered.x * aspect, uvCentered.y);

    // Поворот в плоскость диска Гаргантюа
    float ca = cos(-uDiskTilt);
    float sa = sin(-uDiskTilt);
    float2 p = float2(q.x * ca - q.y * sa, q.x * sa + q.y * ca);

    // ИДЕАЛЬНО РОВНАЯ ОКРУЖНОСТЬ ГОРИЗОНТА СОБЫТИЙ
    float R = 0.178;
    float r = length(p);
    float dr = r - R;
    float drPos = max(0.0, dr);
    float t = fmod(uTime, 1000.0) * max(0.25, uSpinSpeed);

    // Ровная экваториальная плоскость диска
    float diskPlaneY = 0.032 + 0.010 * (1.0 - saturate(Sq(p.x / 0.95)));
    float dy = p.y - diskPlaneY;

    // Непрерывные единичные векторы направления (без atan2 — 0 швов!)
    float2 sphereDir = p / max(r, 0.0001);
    float2 wingScaled = float2(p.x, (dy - 0.014) / 0.138);
    float2 wingDir = wingScaled / max(length(wingScaled), 0.0001);
    float2 flowDirU = normalize(lerp(sphereDir, wingDir, smoothstep(0.16, 0.48, abs(p.x))) + float2(0.0001, 0.0));

    // 1. ЧЁРНАЯ СФЕРА ГОРИЗОНТА СОБЫТИЙ + ОСТРОЕ БЕЛОЕ ФОТОННОЕ КОЛЬЦО
    float shadowMask = 1.0 - smoothstep(R - 0.0040, R + 0.0040, r);
    float photonRazor = exp(-Sq(dr / 0.0058));
    float photonHalo = exp(-Sq(dr / 0.020)) * smoothstep(-0.004, 0.007, dr);
    float photonRing = photonRazor * 1.55 + photonHalo * 0.54;

    // 2. ИСТИННАЯ 3D-КООРДИНАТА ЛИНЗИРОВАННОГО ДИСКА (БЕЗ "СОСИСКИ" И БЕЗ ЗАЛОМА НА КОНЧИКАХ!):
    //    - uCirc = 0..1 над чёрной сферой (идеально круглая верхняя корона до r = R + 0.235)
    //    - uWing = 0..1 по плоскости 3D-диска под углом наклона sinIncl = 0.132 до края R_disk = 0.845
    //    - SmoothMin(uCirc, uWing, 0.42) даёт единую сетку концентрических колец:
    //      каждый локон огибает чёрную дыру по кругу, скользит вниз по плечу и
    //      ПЛАВНО ЗАВОРАЧИВАЕТ ВНИЗ ПРЯМО В КРАЙ 3D-ДИСКА НА СВОЁМ РАДИУСЕ!
    float uCirc = drPos / 0.235;
    float rWing = length(wingScaled);
    float uWing = max(0.0, rWing - R) / (0.930 - R);
    float uRing = max(0.0, SmoothMin(uCirc, uWing, 0.42));

    // Верхняя часть плавно прячется за телом переднего диска — никаких обрубленных дуг снизу крыла!
    float upperMask = smoothstep(0.036, -0.010, dy);
    float doppler = 0.92 + 0.20 * smoothstep(0.68, -0.58, p.x);

    // Стройное плотное белое свечение прямо вдоль горизонта и внутренних плеч (без раздутого "бублика"!)
    float2 upperSilkDir = Rotate2D(flowDirU, -t * 0.44);
    float upperSilk = 0.94 + 0.12 * Fbm3(upperSilkDir * 2.4 + float2(1.7, uRing * 3.8));
    float upperDenseWhite = exp(-Sq(uRing / 0.165)) * upperMask * upperSilk * doppler;

    // Ближние яркие тонкие нити: заворачиваются вниз прямо в среднюю часть 3D-диска!
    float upperInnerThreads = EvalInnerLightThreads(uRing, 0.11, 0.68, flowDirU, t, 1.0)
        * upperMask * doppler;

    // Дальние ультра-тонкие полупрозрачные локоны: заворачиваются вниз прямо в самый кончик 3D-диска!
    float upperGhostThreads = EvalDistantGhostThreads(uRing, 0.42, 1.12, flowDirU, t, 1.0)
        * upperMask * doppler;

    // Собранный раскалённый оптический блум (+10% от v46)
    float upperBloomTight = exp(-uRing / 0.24) * upperMask * 0.44 * doppler;
    float upperBloomWide = exp(-uRing / 0.62) * upperMask * 0.19 * doppler;

    // 3. НИЖНЯЯ ДУГА: ПЛОТНЫЙ БЕЛЫЙ СВЕТ + БЛИЖНИЕ НИТИ + ДАЛЬНИЕ ПРОЗРАЧНЫЕ ЛОКОНЫ!
    float lowerMask = smoothstep(0.008, 0.048, dy) * (1.0 - smoothstep(0.32, 0.56, abs(p.x)));
    float2 lowerSilkDir = Rotate2D(sphereDir, t * 0.42);
    float lowerSilk = 0.94 + 0.12 * Fbm3(lowerSilkDir * 2.6 + float2(5.3, drPos * 18.0));

    float uLower = drPos / 0.235;
    float lowerDenseWhite = exp(-Sq(uLower / 0.128)) * lowerMask * lowerSilk * 1.18 * doppler;
    float lowerInnerThreads = EvalInnerLightThreads(uLower, 0.085, 0.42, sphereDir, -t * 0.9, 1.04) * lowerMask * doppler;
    float lowerGhostThreads = EvalDistantGhostThreads(uLower, 0.29, 1.04, sphereDir, -t * 0.72, 0.95) * lowerMask * doppler;

    float lowerBloomTight = exp(-uLower / 0.21) * lowerMask * 0.36 * doppler;
    float lowerBloomWide = exp(-uLower / 0.54) * lowerMask * 0.15 * doppler;

    // 4. МАССИВНЫЙ ПЕРЕДНИЙ АККРЕЦИОННЫЙ ДИСК С ВЫРАЖЕННЫМ 3D-РАСШИРЕНИЕМ БЛИЖЕ К ДЫРЕ!
    //    (Ощутимо шире и объёмнее перед чёрной сферой: ~0.131 в центре -> ~0.068 на середине -> ~0.028 у края,
    //     при этом 100% независим от `shadowMask` — 0 скачка на `r == R` и чистый тёмный серп снизу сферы!)
    float wingTaper = sqrt(saturate(1.0 - Sq(p.x / 0.942)));
    float nearHoleBulge = exp(-Sq(p.x / 0.40));
    float frontHalfH = 0.009 + 0.029 * (wingTaper * wingTaper) + 0.032 * nearHoleBulge;
    float frontBeltY = dy - (0.011 + 0.016 * nearHoleBulge);

    float frontSlabRaw = exp(-Sq(frontBeltY / frontHalfH)) * smoothstep(0.952, 0.705, abs(p.x));
    float frontEdgeClean = smoothstep(frontHalfH * 2.05, frontHalfH * 0.65, frontBeltY);
    float frontSlab = frontSlabRaw * frontEdgeClean;

    float frontAlpha = smoothstep(0.04, 0.58, frontSlab);
    // При uCenterClear == 0.0 -> diskKeep == 1.0 (внешний вид чёрной дыры НИКАК не меняется!)
    float diskKeep = 1.0 - saturate(uCenterClear) * (1.0 - smoothstep(R - 0.014, R + 0.085, r));
    frontAlpha *= diskKeep;

    // Волокна плазмы и пылевые дорожки естественно расширяются вместе с 3D-толщиной диска ближе к центру!
    float beltV = frontBeltY / max(0.024, frontHalfH);
    float flowShift = p.x * 5.8 - t * 1.18 + beltV * 0.45;
    float plasmaA = Fbm3(float2(flowShift, beltV * 1.35 + frontBeltY * 12.0));
    float plasmaB = Fbm3(float2(p.x * 11.5 - t * 1.65 + plasmaA * 1.8, beltV * 2.35 + frontBeltY * 20.0));
    float plasmaStreaks = 0.44 + 0.56 * plasmaB;

    float smoothWingHeat = smoothstep(0.08, 0.55, abs(p.x));
    float tipCoolFade = smoothstep(0.946, 0.682, abs(p.x));
    float topRidgeMask = exp(-Sq((frontBeltY + frontHalfH * 0.58) / max(0.010, frontHalfH * 0.48))) * tipCoolFade;
    float darkDustBelly = smoothstep(-0.15, 0.85, beltV) * (0.44 + 0.56 * (1.0 - plasmaA)) * (1.0 - 0.44 * smoothWingHeat);

    float diskFrontBody = frontSlab * (0.54 + 0.74 * plasmaA * plasmaStreaks) * (1.0 - 0.38 * darkDustBelly) * doppler;
    float diskTopCrest = topRidgeMask * (0.48 + 0.58 * smoothWingHeat) * (0.72 + 0.40 * plasmaB) * doppler;

    // 5. ФИНАЛЬНАЯ СБОРКА ЦВЕТА (+10% ЯРКОСТИ ОТ v46, ИДЕАЛЬНО ГЛАДКИЙ КОМПОЗИТИНГ!)
    float intScale = clamp(uIntensity, 0.55, 1.45) * 1.06;

    float coreRadiantBloom = exp(-drPos / 0.175) * 0.22 * (1.0 - shadowMask);
    float wingBloom = exp(-abs(frontBeltY) / (frontHalfH * 1.45 + 0.015))
        * smoothstep(0.99, 0.62, abs(p.x)) * 0.22 * doppler;

    float upperWhiteE = (upperDenseWhite * 1.34 + upperInnerThreads * 0.88 + upperBloomTight + upperBloomWide) * (1.0 - shadowMask) * intScale;
    float lowerWhiteE = (lowerDenseWhite * 1.24 + lowerInnerThreads * 0.86 + lowerBloomTight + lowerBloomWide) * (1.0 - shadowMask) * intScale;
    float totalBackHaloE = upperWhiteE + lowerWhiteE + (coreRadiantBloom + wingBloom * (1.0 - shadowMask)) * intScale;

    float haloFilmic = totalBackHaloE / (1.0 + totalBackHaloE * 0.26);
    float3 backCol = IncandescentWhiteHalo(haloFilmic);

    float innerThreadsAll = (upperInnerThreads + lowerInnerThreads) * (1.0 - shadowMask) * intScale;
    backCol += float3(1.00, 0.97, 0.94) * saturate(innerThreadsAll * 0.55);

    float ghostThreadsAll = (upperGhostThreads + lowerGhostThreads) * (1.0 - shadowMask) * intScale;
    backCol += float3(0.92, 0.85, 0.78) * saturate(ghostThreadsAll * 0.86);

    float photonVis = photonRing * intScale;
    backCol += float3(1.00, 0.99, 0.98) * (photonVis / (1.0 + photonVis * 0.26));
    float innerLensVeil = shadowMask * (exp(-Sq((-dr) / 0.020)) * 0.26 + exp(-Sq((-dr) / 0.048)) * 0.07);
    backCol += float3(1.00, 0.95, 0.90) * innerLensVeil * intScale;

    float diskBodyE = (diskFrontBody * 1.18 + diskTopCrest * 0.76) * intScale;
    float diskFilmic = diskBodyE / (1.0 + diskBodyE * 0.34);
    float whiteCrestMix = saturate(smoothWingHeat * 0.78 + diskTopCrest * 0.42) * (1.0 - darkDustBelly * 0.72);
    float3 frontDiskRgb = IncandescentDiskColor(diskFilmic, whiteCrestMix);

    float3 col = lerp(backCol, frontDiskRgb, frontAlpha);
    col += float3(1.00, 0.97, 0.94) * saturate(diskTopCrest * smoothWingHeat * 0.22) * intScale * diskKeep;

    float backAlpha = saturate((totalBackHaloE + photonVis) * 1.28 + ghostThreadsAll * 0.88);
    float solidOccluder = max(shadowMask, frontAlpha * 0.95);
    float finalAlpha = saturate(max(solidOccluder, max(backAlpha, frontAlpha))) * quadFade * op;
    float3 outRgb = saturate(col) * quadFade * op;

    return float4(outRgb, finalAlpha);
}

technique GargantuaBlackHole
{
    pass P0
    {
        PixelShader = compile ps_3_0 GargantuaPS();
    }
}
