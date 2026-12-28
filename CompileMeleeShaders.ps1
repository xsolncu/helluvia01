$ErrorActionPreference = "Stop"

$shaders = @(
    "Content\Effects\DimensionalRiftSlash.fx",
    "Content\Effects\LiquidFlameArc.fx",
    "Content\Effects\VoltaicChainArc.fx",
    "Content\Effects\ArcanePrismSlash.fx",
    "Content\Effects\ShadowBladeEruption.fx",
    "Content\Effects\CrimsonShadowRibbon.fx",
    "Content\Effects\ToxicAcidGlob.fx",
    "Content\Effects\PrismaticCrescent.fx",
    "Content\Effects\HellfireCrescent.fx",
    "Content\Effects\PrismaticCrescentBlade.fx",
    "Content\Effects\PhylacterySoulReap.fx",
    "Content\Effects\SoulChainBeam.fx",
    "Content\Effects\AshenCalamitySlash.fx",
    "Content\Effects\RailgunPlasmaBeam.fx",
    "Content\Effects\ThornbloomPetalSlash.fx",
    "Content\Effects\ShadowStepSlash.fx",
    "Content\Effects\ShadowStepAura.fx",
    "Content\Effects\ShadowStepBlinkRift.fx",
    "Content\Effects\PlagueConeStrike.fx",
    "Content\Effects\PlagueCyberDash.fx",
    "Content\Effects\PlagueTeleportMatrix.fx",
    "Content\Effects\PlagueSciScanGrid.fx",
    "Content\Effects\TectonicSlash25D.fx",
    "Content\Effects\TectonicQuakeSlam.fx",
    "Content\Effects\SanguineSlash25D.fx",
    "Content\Effects\SanguineBloodCanopy.fx",
    "Content\Effects\SanguineBloodShield.fx",
    "Content\Effects\SanguineBloodCocoon.fx",
    "Content\Effects\SanguineBloodCone.fx"
)

$cs = @"
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public static class HelluviaMeleeD3DCompiler
{
    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.StdCall)]
    private static extern int D3DCompileFromFile(
        string pFileName,
        IntPtr pDefines,
        IntPtr pInclude,
        [MarshalAs(UnmanagedType.LPStr)] string pEntrypoint,
        [MarshalAs(UnmanagedType.LPStr)] string pTarget,
        uint Flags1,
        uint Flags2,
        out IntPtr ppCode,
        out IntPtr ppErrorMsgs
    );

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ReleaseDelegate(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr GetBufferPointerDelegate(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate UIntPtr GetBufferSizeDelegate(IntPtr self);

    private static byte[] ReadBlobAndRelease(IntPtr blob)
    {
        if (blob == IntPtr.Zero) return null;
        try
        {
            IntPtr vtable = Marshal.ReadIntPtr(blob);
            var getPtr = Marshal.GetDelegateForFunctionPointer<GetBufferPointerDelegate>(Marshal.ReadIntPtr(vtable, 3 * IntPtr.Size));
            var getSize = Marshal.GetDelegateForFunctionPointer<GetBufferSizeDelegate>(Marshal.ReadIntPtr(vtable, 4 * IntPtr.Size));

            IntPtr dataPtr = getPtr(blob);
            int size = checked((int)getSize(blob).ToUInt64());
            byte[] buffer = new byte[size];
            if (size > 0)
                Marshal.Copy(dataPtr, buffer, 0, size);
            return buffer;
        }
        finally
        {
            IntPtr vtable = Marshal.ReadIntPtr(blob);
            var release = Marshal.GetDelegateForFunctionPointer<ReleaseDelegate>(Marshal.ReadIntPtr(vtable, 2 * IntPtr.Size));
            release(blob);
        }
    }

    public static void CompileFxToFxb(string fxPath, string fxbPath)
    {
        IntPtr codeBlob;
        IntPtr errBlob;
        int hr = D3DCompileFromFile(
            fxPath,
            IntPtr.Zero,
            new IntPtr(1),
            null,
            "fx_2_0",
            1u << 15,
            0u,
            out codeBlob,
            out errBlob
        );

        byte[] errBytes = ReadBlobAndRelease(errBlob);
        string errText = errBytes != null ? Encoding.ASCII.GetString(errBytes).Trim() : string.Empty;

        if (hr < 0 || codeBlob == IntPtr.Zero)
        {
            ReadBlobAndRelease(codeBlob);
            throw new Exception("D3DCompileFromFile failed (HR=0x" + hr.ToString("X8") + "): " + errText);
        }

        if (!string.IsNullOrEmpty(errText))
            Console.WriteLine("[WARN] " + errText);

        byte[] bytecode = ReadBlobAndRelease(codeBlob);
        File.WriteAllBytes(fxbPath, bytecode);
    }
}
"@

if (-not ("HelluviaMeleeD3DCompiler" -as [type])) {
    Add-Type -TypeDefinition $cs -Language CSharp
}

$root = (Get-Location).Path
foreach ($rel in $shaders) {
    $fxFull = Join-Path $root $rel
    if (-not (Test-Path $fxFull)) {
        throw "Shader source not found: $fxFull"
    }
    $fxbFull = [System.IO.Path]::ChangeExtension($fxFull, ".fxb")
    Write-Host "[CompileMeleeShaders] Compiling $rel -> $([System.IO.Path]::GetFileName($fxbFull)) ..." -ForegroundColor Cyan
    [HelluviaMeleeD3DCompiler]::CompileFxToFxb($fxFull, $fxbFull)
    $size = (Get-Item $fxbFull).Length
    Write-Host "[CompileMeleeShaders] OK ($size bytes): $fxbFull" -ForegroundColor Green
}

Write-Host "[CompileMeleeShaders] All melee shaders compiled successfully!" -ForegroundColor Green
