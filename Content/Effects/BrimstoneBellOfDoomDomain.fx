// Full-Screen Bell of Doom Blackout & Screen-Wide Diffused Crimson Light Shader (Bell of the Brimstone Requiem v93_3 — Tier 9).
// Uses clean flat float2/float uniforms (zero float4 branching) to bathe almost the entire screen in soft,
// far-reaching diffused crimson light from the Bell of Doom, smoothly melting into pitch-black near screen edges!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uDarkness01;      // 0..1 smooth fade in and gradual 1.5s fade out!
float uAspect;          // screenWidth / screenHeight
float uShockProgress01; // 0..1 expanding light-wave ring on every 1.5s strike
float uShockFlash01;    // 0..1 immediate crimson flash pulse on strike
float2 uBellUv;         // Bell screen UV (0..1)
float uBellRad;         // Bell base diffused light radius in UV
float2 uPlayerUv;       // Player screen UV (0..1)
float uPlayerRad;       // Player soft halo radius in UV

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float dom = saturate(uDarkness01) * texA;
    if (dom <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float flash = saturate(uShockFlash01);
    float shProg = saturate(uShockProgress01);
    float safeAspect = max(0.5, uAspect);

    float mist = Noise2D(coords * float2(3.8 * safeAspect, 3.8) + float2(t * 0.16, -t * 0.12));

    // Soft screen-edge vignette so crimson radiance smoothly melts into deep black near screen edges
    float2 centered = (coords - 0.5) * 2.0;
    float edgeR = length(centered * float2(0.88, 0.92));
    float borderDarkMask = smoothstep(0.58, 1.24, edgeR);

    // 1. Massive diffused crimson radiance from the Bell of Doom across almost the whole screen!
    float2 bd = coords - uBellUv;
    bd.x *= safeAspect;
    float bDist = length(bd);
    float baseR = max(0.35, uBellRad);
    float breath = 1.0 + 0.06 * sin(t * 3.6) + 0.28 * flash;

    float cNear = bDist / (baseR * 0.58 * breath);
    float nearExp = exp(-(cNear * cNear));

    float cMid = bDist / (baseR * 1.45 * breath);
    float midExp = exp(-(cMid * cMid));

    float cWide = bDist / (baseR * 2.45 * breath);
    float wideExp = exp(-(cWide * cWide)) * (1.0 - borderDarkMask * 0.78);

    float bellCarve = saturate(nearExp * 0.85 + midExp * 0.44 + wideExp * 0.22);
    float bellNearGlow = nearExp * (0.72 + 0.55 * flash);
    float bellScreenDiffuse = (midExp * 0.62 + wideExp * 0.52) * (0.88 + 0.24 * mist + 0.42 * flash);

    // Expanding crimson shockwave illumination ripple every 1.5s
    float shockActive = step(0.004, shProg) * step(shProg, 0.995);
    float invS = 1.0 - shProg;
    float ringRad = lerp(0.06, baseR * 2.40, 1.0 - invS * invS);
    float dRing = (bDist - ringRad) / lerp(0.08, 0.16, shProg);
    float shockLightRing = exp(-(dRing * dRing)) * invS * invS * shockActive;

    // 2. Soft personal visibility halo around the player
    float2 pd = coords - uPlayerUv;
    pd.x *= safeAspect;
    float pDist = length(pd);
    float pG = pDist / max(0.06, uPlayerRad);
    float pExp = exp(-(pG * pG));
    float pCarve = pExp * 0.48;
    float pGlow = pExp * 0.18;

    float totalCarve = saturate(bellCarve + pCarve + shockLightRing * 0.42);
    float baseBlack = lerp(0.89, 0.988, borderDarkMask) * (0.96 + 0.04 * mist);
    float darkAlpha = baseBlack * (1.0 - totalCarve * 0.44) * dom;

    float3 voidBlack = float3(0.010, 0.001, 0.003);
    float3 deepCrimson = float3(0.68, 0.028, 0.055);
    float3 brightRed = float3(1.00, 0.15, 0.18);
    float3 hotEmber = float3(1.00, 0.46, 0.20);

    // Ещё -20% glow-освещения Bell of Doom: мягкий глубокий тёмно-багровый свет без засвета!
    float3 redRadiance = deepCrimson * (bellScreenDiffuse * 0.184 * dom)
                       + brightRed * ((bellNearGlow * 0.120 + shockLightRing * 0.160 + pGlow * 0.088) * dom)
                       + hotEmber * ((bellNearGlow * bellNearGlow * 0.096 + shockLightRing * shockLightRing * 0.088) * dom);

    float3 finalRgb = voidBlack * darkAlpha + redRadiance;
    float finalAlpha = saturate(darkAlpha + (bellScreenDiffuse * 0.051 + bellNearGlow * 0.058 + shockLightRing * 0.070) * dom);

    return float4(saturate(finalRgb), finalAlpha);
}

technique BrimstoneBellOfDoomDomain
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
