// ULTIMATE Dementor Darkness Aura & Swirling Smoke Plume Shader (Shadow Step — Tier 6 Occult).
// Double domain-warped fluid curling smoke with velocity-streamed wake, tattered cloak edges,
// sculptural 3D cloud chiaroscuro and pitch-black void core.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uDisperse;      // 0..1 age erosion & curl expansion for drifting plumes
float uFlowDirX;      // Normalized velocity X for trailing wake advection
float uFlowDirY;      // Normalized velocity Y for trailing wake advection
float uIntensity;     // 0..1 boosts dark void thickness & ash curl contrast
float uSeed;

float3 uVoidBlack;    // Abyssal pitch-black core
float3 uSlateSmoke;   // Cold charcoal-slate smoke folds
float3 uAshMist;      // Pale ghostly ash curling edges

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

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(17.1, 31.7);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(43.3, 11.9);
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
    float disp = saturate(uDisperse);
    float inten = saturate(uIntensity);
    float2 p = coords * 2.0 - 1.0;

    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Advect smoke opposite to motion + sinister Dementor upward billow!
    float2 flow = float2(uFlowDirX, uFlowDirY);
    float flowLen = length(flow);
    float2 dir = (flowLen > 0.01) ? (flow / flowLen) : float2(0.0, -1.0);

    float2 adv = p * (2.6 + 0.6 * disp) - float2(uFlowDirX * t * 1.9, (uFlowDirY + 0.65) * t * 1.9) + float2(uSeed, -uSeed * 0.7);

    // Double domain warp -> thick sculptural smoke curls & tattered Dementor tendrils!
    float2 q;
    q.x = Fbm2(adv * 0.95 + float2(0.0, t * 0.55)) - 0.5;
    q.y = Fbm2(adv * 0.95 + float2(6.4, 2.1 - t * 0.48)) - 0.5;

    float warpStrength = lerp(2.25, 3.10, disp);
    float2 wUv = adv * 1.20 + q * warpStrength;
    float smoke = Fbm3(wUv);
    float smokeLit = Fbm2(wUv + float2(0.25, -0.30));

    float fold = saturate((smokeLit - smoke) * 3.8 + 0.44);
    float curlRidge = pow(saturate(1.0 - abs(smoke * 2.0 - 1.0)), 1.55);

    // Elongate wake cleanly behind velocity vector when dashing/moving!
    float along = dot(p, dir);
    float across = dot(p, float2(-dir.y, dir.x));
    float wakeStretch = lerp(1.0, (along < 0.0) ? 0.68 : 1.18, saturate(flowLen));
    float wakeR = length(float2(along * wakeStretch, across * 1.06));

    float radialFalloff = 1.0 - smoothstep(0.16, 0.96, wakeR + (smoke - 0.5) * 0.44);
    float erode = disp * 0.64;
    float wispMask = smoothstep(0.22 + erode, 0.76 + erode * 0.55, smoke * 0.70 + curlRidge * 0.44) * radialFalloff;
    float voidCore = smoothstep(0.56 - disp * 0.25, 0.14, wakeR + (smoke - 0.5) * 0.24) * (1.0 - disp * 0.72);

    float3 col = lerp(uVoidBlack, uSlateSmoke, fold * 0.78 * (1.0 - voidCore * 0.86));
    col = lerp(col, uAshMist, curlRidge * fold * (0.48 + 0.18 * inten) * (1.0 - voidCore * 0.80));

    float edgeFade = 1.0 - smoothstep(0.84, 0.99, r);
    float alpha = saturate(max(voidCore * (0.92 + 0.06 * inten), wispMask * 0.90)) * edgeFade * (1.0 - disp * 0.42) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique ShadowStepAura
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
