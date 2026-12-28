// Supersonic Electromagnetic Railgun Plasma Beam Shader (Overdrive Rail-Lance).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uLengthPx;      // World beam length in px (keeps Mach rings & plasma texture crisp at any length!)
float uOverdrive;     // 0..1 Overdrive boost (more arcs & hot cyan-white glow)
float uSeed;

float3 uDarkColor;    // Deep gunmetal-navy outer plasma rim
float3 uCyanColor;    // High-voltage electric neon-cyan
float3 uCoreColor;    // Pure white-blue plasma core

float Hash11(float x)
{
    float p = frac(x * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float Lightning1D(float x)
{
    float i = floor(x);
    float f = x - i;
    return lerp(Hash11(i), Hash11(i + 1.0), f);
}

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
    float od = saturate(uOverdrive);
    float u = coords.x;              // 0 = muzzle, 1 = beam tip
    float v = coords.y * 2.0 - 1.0;  // -1..+1 across beam width
    float av = abs(v);

    // Smooth needle-sharp tapers at muzzle and tip (ZERO rectangular box edges!)
    float muzzleEnv = smoothstep(0.0, 0.055, u);
    float tipEnv = smoothstep(1.0, 0.86, u);
    float endEnv = muzzleEnv * tipEnv;
    float edgeV = 1.0 - smoothstep(0.80, 0.98, av);
    if (endEnv * edgeV <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float lenPx = max(64.0, uLengthPx);
    float worldU = (u * lenPx) / 68.0; // Normalized physical coordinate along beam

    // 1. Streaming electromagnetic plasma turbulence
    float n1 = Noise2D(float2(worldU * 1.4 - t * 14.5 + uSeed, v * 3.8));
    float n2 = Noise2D(float2(worldU * 3.4 - t * 22.0 - uSeed, v * 7.2 + n1 * 1.6));

    // Width tapers gently into a supersonic spear tip at u -> 1
    float taperW = lerp(1.0, 0.22, smoothstep(0.75, 1.0, u)) * lerp(0.65, 1.0, muzzleEnv);
    float rNorm = av / max(0.02, taperW);

    // 2. Incandescent central plasma rod + magnetic containment sheath
    float hotCore = exp(-pow(rNorm / (0.14 + 0.05 * od), 2.0));
    float plasmaBody = exp(-pow(rNorm / (0.42 + 0.10 * n1), 2.0)) * (0.72 + 0.28 * n2);
    float darkOuter = exp(-pow(rNorm / 0.66, 2.0)) * (1.0 - smoothstep(0.42, 0.92, rNorm));

    // 3. Twin helical magnetic rail streams wrapping around the core!
    float helixA = sin(worldU * 3.6 - t * 18.0 + uSeed) * (0.28 + 0.08 * od) * taperW;
    float helixB = -helixA;
    float ribA = exp(-pow((v - helixA) / 0.055, 2.0)) * (0.65 + 0.35 * n2);
    float ribB = exp(-pow((v - helixB) / 0.055, 2.0)) * (0.65 + 0.35 * n1);

    // 4. Supersonic Mach shock-chevrons racing forward along the beam!
    float machCell = frac(worldU * 0.55 - t * 5.2 + uSeed * 0.3);
    float chevron = abs((machCell - 0.5) - av * 0.34);
    float machRing = exp(-pow(chevron / 0.042, 2.0)) * exp(-pow(rNorm / 0.78, 2.0)) * (0.45 + 0.45 * od);

    // 5. High-voltage crackling lightning arcs skimming along upper & lower flanks!
    float tSnap = floor(t * 24.0) * 1.73;
    float boltY1 = (0.34 + 0.16 * (Lightning1D(worldU * 5.8 + tSnap + uSeed) - 0.5)) * taperW;
    float boltY2 = -(0.34 + 0.16 * (Lightning1D(worldU * 6.4 - tSnap * 1.3 - uSeed) - 0.5)) * taperW;
    float arc1 = exp(-pow((v - boltY1) / 0.024, 2.0)) * smoothstep(0.28, 0.72, n2);
    float arc2 = exp(-pow((v - boltY2) / 0.024, 2.0)) * smoothstep(0.28, 0.72, n1);
    float arcs = saturate(arc1 + arc2) * (0.65 + 0.45 * od);

    // 6. Final color & crisp premultiplied alpha
    float3 col = uDarkColor * (darkOuter * 0.85);
    col = lerp(col, uCyanColor, saturate(plasmaBody * 1.15 + (ribA + ribB) * 0.55));
    col += uCyanColor * (machRing * 0.78 + arcs * 0.95 + (ribA + ribB) * 0.45);
    col += uCoreColor * (hotCore * (1.20 + 0.25 * od) + arcs * 0.75 + machRing * 0.40);

    float alpha = saturate(max(max(plasmaBody * 0.82, hotCore * 0.98), max((ribA + ribB) * 0.55, arcs * 0.85)) + machRing * 0.35) * endEnv * edgeV * op;
    return float4(saturate(col) * alpha, alpha);
}

technique RailgunPlasmaBeam
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
