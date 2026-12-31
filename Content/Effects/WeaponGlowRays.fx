// REUSABLE Weapon Glow-Mask Volumetric Light Rays Shader (s_rays style for ANY weapon _Glow.png!).
// Samples uImage0 (the weapon's _Glow.png) across an expanded UV-padded quad around (0.5, 0.5),
// casting razor-sharp rotating s_rays-like god-rays outward from every glowing pixel on the mask
// (pentagrams, runes, blade edges, cores) with ZERO rectangular quad clipping.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity (typically ramps with charge01)
float uPadScale;      // Quad expansion multiplier (e.g. 2.4 -> 2.4x space around sprite for long rays)
float uRayLength;     // 0.2..0.75 radial god-ray reach
float uRayDensity;    // Angular ray harmonic count (e.g. 12..18 like s_rays)
float uIntensity;     // 0.5..2.5 brightness boost
float2 uRayOrigin;    // Normalized [0..1] focal origin on _Glow.png (e.g. pentagram core)

float3 uOuterColor;   // Deep outer ray color
float3 uInnerColor;   // Main luminous ray color
float3 uCoreColor;    // Incandescent core flash color

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float SampleGlowAlpha(float2 uv)
{
    float inX = step(0.002, uv.x) * step(uv.x, 0.998);
    float inY = step(0.002, uv.y) * step(uv.y, 0.998);
    return tex2D(uImage0, saturate(uv)).a * inX * inY;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float op = saturate(uOpacity);
    if (op <= 0.003)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float pad = clamp(uPadScale, 1.0, 3.6);
    float rayLen = clamp(uRayLength, 0.15, 0.85);
    float dens = clamp(uRayDensity, 6.0, 28.0);
    float inten = clamp(uIntensity, 0.2, 3.0);

    // Smooth circular edge mask on the padded quad -> ZERO visible box borders!
    float quadR = length((coords - 0.5) * 2.0);
    float quadFade = 1.0 - smoothstep(0.74, 0.98, quadR);
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Exact pixel-aligned unscaled texture UV (invariant under SpriteEffects.FlipVertically!)
    float2 uv = 0.5 + (coords - 0.5) * pad;
    float baseA = SampleGlowAlpha(uv);

    float2 fromOrigin = uv - uRayOrigin;
    float dist = length(fromOrigin) + 0.0001;
    float ang = atan2(fromOrigin.y, fromOrigin.x);

    // Sharp s_rays-style multi-harmonic rotating star spokes!
    float spoke1 = pow(0.5 + 0.5 * sin(ang * dens + t * 2.9), 3.0);
    float spoke2 = pow(0.5 + 0.5 * sin(ang * (dens * 1.64) - t * 3.8 + 1.3), 3.8);
    float spoke3 = pow(0.5 + 0.5 * sin(ang * (dens * 0.64) + t * 1.9 + 2.6), 2.5);
    float spokeMix = saturate(spoke1 * 0.65 + spoke2 * 0.55 + spoke3 * 0.45);
    float rayMod = 0.36 + 0.64 * spokeMix;

    // 14-tap jittered volumetric radial god-ray march inward toward uRayOrigin ->
    // every glowing pixel on _Glow.png blasts smooth light rays outward!
    float jitter = (Hash21(coords * 317.3 + t * 11.7) - 0.5) * (0.72 / 14.0);
    float rayAccum = 0.0;
    float coreAccum = 0.0;
    float weightSum = 0.0;

    for (int k = 1; k <= 14; k++)
    {
        float f = saturate((k / 14.0) + jitter);
        float stepT = (f * f * 0.62 + f * 0.38) * rayLen;
        float2 sUv = uv - fromOrigin * stepT;
        float sa = SampleGlowAlpha(sUv);
        float w = 1.0 - f * 0.70;
        rayAccum += sa * w;
        coreAccum += sa * w * (1.0 - f);
        weightSum += w;
    }

    float rayVal = (rayAccum / max(0.001, weightSum)) * 2.65;
    float coreVal = (coreAccum / max(0.001, weightSum)) * 3.15;

    // Direct s_rays radial star burst centered on the weapon's focal core (e.g., pentagram gem)
    float coreBurstFalloff = exp(-dist * 1.55) * (1.0 - smoothstep(0.95, 1.38, dist));
    float sRaysBurst = coreBurstFalloff * pow(spokeMix, 1.45) * 0.92;

    float rayEnergy = saturate((rayVal * rayMod * 1.35 + sRaysBurst * 0.85) * inten) * quadFade;
    float coreEnergy = saturate((baseA * 1.30 + coreVal * rayMod * 0.85 + sRaysBurst * 0.45 * exp(-dist * 3.0)) * inten) * quadFade;

    float3 col = lerp(uOuterColor, uInnerColor, saturate(rayEnergy * 1.35));
    col += uInnerColor * (rayEnergy * 0.85);
    col += uCoreColor * (pow(coreEnergy, 1.45) * 1.25 + pow(rayEnergy, 2.35) * 0.62);

    float alpha = saturate(max(rayEnergy * 0.95, coreEnergy * 0.98)) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique WeaponGlowRays
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
