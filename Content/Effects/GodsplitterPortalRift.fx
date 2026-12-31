// ULTIMATE Radiant Calamity Ragnarok Devourer of Gods Cosmic Spiral Portal (v88_3 — Tier 8).
// Luminous white-lavender blazing center spiraling outward into silky magenta & royal-violet galaxy arms,
// soft cosmic mist halo, and crisp unwarped stardust flecks.
// Exact MainPS signature, ZERO atan2 seam, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uOpen01;
float uSeed;

float3 uVoidIndigo;
float3 uCosmiliteViol;
float3 uDogMagenta;
float3 uDogCyan;
float3 uHotCore;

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float open = saturate(uOpen01);
    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float qFade = 1.0 - smoothstep(0.82, 0.99, r);
    float ang = atan2(p.y, p.x);

    // Continuous Cartesian galaxy swirl (2*pi smooth, ZERO branch-cut seam!)
    float swirlA = (1.0 - saturate(r)) * 4.2 - t * 2.8 + uSeed;
    float sSw, cSw;
    sincos(swirlA, sSw, cSw);
    float2 wp = float2(p.x * cSw - p.y * sSw, p.x * sSw + p.y * cSw);

    float n1 = Fbm3(wp * 3.1 + float2(t * 0.42 + uSeed, -t * 0.36));
    float n2 = Fbm3(wp * 5.6 + float2(n1 * 2.0 - t * 0.68, -n1 * 1.8 + uSeed));

    // Silky 2-arm + 3-arm luminous galaxy spiral streams (exact Ragnarok DoG vortex look!)
    float sp2 = 0.5 + 0.5 * sin(ang * 2.0 + r * 8.4 - t * 5.2 + (n1 - 0.5) * 2.2 + uSeed);
    float sp3 = 0.5 + 0.5 * sin(ang * 3.0 + r * 11.8 - t * 6.4 + (n2 - 0.5) * 1.9 - uSeed);
    float sp2s = sp2 * sqrt(sp2);
    float sp3s = sp3 * sp3;
    float spiralBody = sp2s * 0.68 + sp3s * 0.32;

    float maxR = lerp(0.16, 0.96, open);
    float radSoft = 1.0 - smoothstep(maxR * 0.22, maxR * (0.94 + (n1 - 0.5) * 0.14), r);

    float dHalo = r / max(0.05, maxR * 0.54);
    float outerHalo = exp(-(dHalo * dHalo));
    float dBright = r / max(0.05, maxR * 0.36);
    float innerBright = exp(-(dBright * dBright));
    float dCore = r / max(0.05, maxR * 0.22);
    float blazingCore = exp(-(dCore * dCore));

    // Crisp unwarped pinpoint stardust slowly orbiting inside the vortex
    float sOrb, cOrb;
    sincos(-t * 0.85 + uSeed, sOrb, cOrb);
    float2 spStar = float2(p.x * cOrb - p.y * sOrb, p.x * sOrb + p.y * cOrb) * 8.5;
    float2 scId = floor(spStar);
    float2 scLoc = frac(spStar) - 0.5;
    float hs = Hash21(scId + float2(4.3 + uSeed, 8.1));
    float stars = step(0.80, hs) * exp(-dot(scLoc, scLoc) * 48.0) * radSoft * (0.65 + 0.35 * sin(t * 8.0 + hs * 30.0));

    // Luminous white-lavender core -> radiant neon-magenta/violet spiral arms -> soft cosmic purple halo!
    float3 col = lerp(uVoidIndigo * 1.4, uCosmiliteViol * 1.35, saturate(outerHalo * 1.15 + n1 * 0.65));
    col += uDogMagenta * (spiralBody * radSoft * 1.24 + innerBright * 0.62);
    col += uDogCyan * (sp3s * sp3 * radSoft * 0.34 + stars * 0.85);
    col += uHotCore * (blazingCore * 1.45 + innerBright * spiralBody * 0.82 + stars * 1.25);

    float alpha = saturate(max(outerHalo * 0.90, max(spiralBody * radSoft * 0.94, blazingCore * 0.99))) * open * qFade * op;
    if (alpha <= 0.005)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique GodsplitterPortalRift
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
