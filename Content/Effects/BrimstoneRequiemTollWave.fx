// NEW Gothic Cathedral Acoustic Toll-Wave Shader (Bell of the Brimstone Requiem v93 — Tier 9).
// Twin expanding brimstone shockwave rings laced with pointed cathedral gothic arches, acoustic pressure ribs,
// and searing molten ember ripples whenever a War-Bell tolls!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress01;    // 0..1 expansion progress
float uOverdrive01;   // 1.0 on Chain-Toll / Requiem overdrive!
float uSeed;

float3 uCharBlack;
float3 uDarkCrimson;
float3 uBrimstoneRed;
float3 uEmberOrange;
float3 uCoreWhite;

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
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float prog = saturate(uProgress01);
    float invP = 1.0 - prog;
    float fade = invP * (0.45 + 0.55 * invP);
    if (fade <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float a = atan2(p.y, p.x);
    float n1 = Noise2D(p * 5.0 + float2(t * 1.1 + uSeed, -t * 0.9));
    float ov = saturate(uOverdrive01);

    // Expanding acoustic wavefront radius (smooth ease-out!)
    float ringR = lerp(0.14, 0.86, 1.0 - invP * invP);
    float thickOut = lerp(0.052, 0.028, prog) * (1.0 + 0.25 * ov);
    float dOut = (r - (ringR + (n1 - 0.5) * 0.042)) / thickOut;
    float wOut = exp(-(dOut * dOut));

    float dIn = (r - (ringR - 0.13 + (n1 - 0.5) * 0.032)) / 0.024;
    float wIn = exp(-(dIn * dIn)) * 0.78;

    // Pointed gothic cathedral arches ringing between the primary and echo wavefronts!
    float archWave = abs(sin(a * 8.0 + t * 1.6 + uSeed));
    float archR = ringR - 0.065 - archWave * 0.052;
    float dArch = (r - archR) / 0.015;
    float gothicArch = exp(-(dArch * dArch)) * 0.94;

    // Acoustic pressure ticks vibrating radially around the soundwave!
    float radMask = smoothstep(0.62, 0.94, abs(cos(a * 16.0 - t * 3.8 + uSeed)));
    float dRad = (r - ringR) / 0.085;
    float radialSnd = radMask * exp(-(dRad * dRad)) * 0.58;

    float3 col = uCharBlack * 0.24 + uDarkCrimson * (wIn * 0.95 + wOut * 0.65);
    col += uBrimstoneRed * (wOut * (1.25 + 0.25 * ov) + gothicArch * 1.15 + wIn * 0.85 + radialSnd * 0.92);
    col += uEmberOrange * ((wOut * wOut) * (1.10 + 0.30 * ov) + gothicArch * 0.58 + radialSnd * 0.68);
    col += uCoreWhite * ((wOut * wOut * wOut) * 1.25 + (gothicArch * gothicArch) * 0.58);

    float edgeFade = 1.0 - smoothstep(0.84, 0.995, r);
    float alpha = saturate(max(wOut * 0.96, max(wIn * 0.78, max(gothicArch * 0.92, radialSnd * 0.66)))) * fade * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique BrimstoneRequiemTollWave
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
