// Reusable Screen Tilt & Semicircle Tornado Vortex post-process shader.
// D3DCompiler effect target fx_2_0, pixel shader ps_3_0.
sampler2D Scene : register(s0);

float uIntensity;     // 0..1 overall blend
float uTiltAngle;     // Radians (negative = tilt left, positive = tilt right)
float uZoom;          // Auto-zoom (>= 1.0) to prevent black corners when tilted/bent
float uArcBend;       // 0..1 semicircular horizon bend (tornado dome curvature!)
float uSwirlAngle;    // Radians (leftward tornado twist around outer screen!)
float uAspect;        // width / height (e.g. 1.777)
float uChroma;        // 0..1 subtle prismatic fringe on outer tornado rim

float4 ScreenTiltVortexPS(float2 uv : TEXCOORD0) : COLOR0
{
    float intensity = saturate(uIntensity);
    if (intensity <= 0.001)
        return tex2D(Scene, uv);

    float2 p = uv - 0.5;
    float aspect = max(0.5, uAspect);
    float2 pa = float2(p.x * aspect, p.y);
    float r = length(pa);

    // 1. Semicircle arc bend: curves the frame into a dramatic sweeping semicircular horizon!
    float arc = saturate(uArcBend);
    float2 bent = p;
    if (arc > 0.001)
    {
        float x2 = p.x * p.x;
        // Curves horizontal lines downward at edges / upward at center into a semicircle arch
        bent.y += arc * (0.28 * x2 - 0.045) * (0.65 + 0.70 * abs(p.y));
        // Subtle cylindrical wrap pull along X near top/bottom edges
        bent.x *= 1.0 - arc * 0.14 * (p.y * p.y * 2.2);
    }

    // 2. Leftward tornado vortex swirl (protects immediate center around player for fair readability!)
    float swirlMask = smoothstep(0.11, 0.78, r);
    float totalRot = uTiltAngle + uSwirlAngle * swirlMask;

    float cs = cos(totalRot);
    float sn = sin(totalRot);

    // Aspect-correct rotation so circles stay circles and never shear awkwardly
    float2 rotA = float2(bent.x * aspect, bent.y);
    rotA = float2(rotA.x * cs - rotA.y * sn, rotA.x * sn + rotA.y * cs);
    float2 warped = float2(rotA.x / aspect, rotA.y);

    // Zoom inward smoothly so rotated/bent corners stay cleanly inside 0..1
    float zoom = max(1.0, uZoom);
    float2 sampleUv = saturate(0.5 + warped / zoom);

    float4 src = tex2D(Scene, sampleUv);

    // Subtle cosmic chromatic dispersion on outer rim during tornado/tilt
    float chroma = saturate(uChroma) * smoothstep(0.24, 0.85, r);
    if (chroma > 0.002)
    {
        float2 dir = (r > 0.001) ? (p / r) : float2(1.0, 0.0);
        float shift = chroma * 0.0065;
        float rChan = tex2D(Scene, saturate(sampleUv + dir * shift)).r;
        float bChan = tex2D(Scene, saturate(sampleUv - dir * shift)).b;
        src.rgb = float3(lerp(src.r, rChan, 0.75), src.g, lerp(src.b, bChan, 0.75));
    }

    float4 orig = tex2D(Scene, uv);
    return lerp(orig, src, intensity);
}

technique ScreenTiltVortex
{
    pass P0
    {
        PixelShader = compile ps_3_0 ScreenTiltVortexPS();
    }
}
