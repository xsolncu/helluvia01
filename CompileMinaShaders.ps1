# Компилирует HLSL-шейдеры (.fx -> .fxb) через системный Windows d3dcompiler_47.dll
# Запуск из корня мода helluvia01:
# powershell -ExecutionPolicy Bypass -File .\CompileMinaShaders.ps1

$ErrorActionPreference = "Stop"

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

public static class D3DCompiler47
{
    [DllImport("d3dcompiler_47.dll", CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    public static extern int D3DCompileFromFile(
        [MarshalAs(UnmanagedType.LPWStr)] string pFileName,
        IntPtr pDefines,
        IntPtr pInclude,
        [MarshalAs(UnmanagedType.LPStr)] string pEntrypoint,
        [MarshalAs(UnmanagedType.LPStr)] string pTarget,
        uint Flags1,
        uint Flags2,
        out IntPtr ppCode,
        out IntPtr ppErrorMsgs);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr GetBufferPointerDel(IntPtr thisPtr);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate UIntPtr GetBufferSizeDel(IntPtr thisPtr);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ReleaseDel(IntPtr thisPtr);

    public static byte[] ReadBlobAndRelease(IntPtr blob)
    {
        if (blob == IntPtr.Zero) return Array.Empty<byte>();
        try
        {
            IntPtr vtable = Marshal.ReadIntPtr(blob);
            var getPtr = Marshal.GetDelegateForFunctionPointer<GetBufferPointerDel>(Marshal.ReadIntPtr(vtable, 3 * IntPtr.Size));
            var getSize = Marshal.GetDelegateForFunctionPointer<GetBufferSizeDel>(Marshal.ReadIntPtr(vtable, 4 * IntPtr.Size));
            IntPtr dataPtr = getPtr(blob);
            int size = (int)getSize(blob).ToUInt64();
            byte[] bytes = new byte[size];
            if (size > 0) Marshal.Copy(dataPtr, bytes, 0, size);
            return bytes;
        }
        finally
        {
            IntPtr vtable = Marshal.ReadIntPtr(blob);
            var release = Marshal.GetDelegateForFunctionPointer<ReleaseDel>(Marshal.ReadIntPtr(vtable, 2 * IntPtr.Size));
            release(blob);
        }
    }
}
"@

$shaders = @(
    "Content\Effects\MinaVoidCone.fx",
    "Content\Effects\MinaVoidFlame.fx",
    "Content\Effects\MinaCosmicInk.fx",
    "Content\Effects\BurningShockwave.fx",
    "Content\Effects\MinaOverdriveTunnel.fx",
    "Content\Effects\MinaIvorySanctum.fx",
    "Content\Effects\ScreenFlicker.fx",
    "Content\Effects\ScreenDuotone.fx",
    "Content\Effects\MinaGargantuaBlackHole.fx",
    "Content\Effects\ScreenTiltVortex.fx"
)

foreach ($relPath in $shaders) {
    if (-not (Test-Path $relPath)) {
        Write-Host "[SKIP] $relPath not found" -ForegroundColor DarkGray
        continue
    }

    $fullPath = (Resolve-Path $relPath).Path
    $outPath = [System.IO.Path]::ChangeExtension($fullPath, ".fxb")
    $codeBlob = [IntPtr]::Zero
    $errBlob = [IntPtr]::Zero

    $hr = [D3DCompiler47]::D3DCompileFromFile(
        $fullPath, [IntPtr]::Zero, [IntPtr]::Zero, $null, "fx_2_0", 32768, 0,
        [ref]$codeBlob, [ref]$errBlob
    )

    if ($hr -ne 0) {
        $errBytes = [D3DCompiler47]::ReadBlobAndRelease($errBlob)
        $errText = [System.Text.Encoding]::UTF8.GetString($errBytes)
        Write-Error "FAILED compiling $relPath (HR=0x$($hr.ToString('X8'))):`n$errText"
        exit 1
    }

    if ($errBlob -ne [IntPtr]::Zero) {
        $warnBytes = [D3DCompiler47]::ReadBlobAndRelease($errBlob)
        $warnText = [System.Text.Encoding]::UTF8.GetString($warnBytes).Trim()
        if ($warnText) { Write-Host "[WARN] $relPath`: $warnText" -ForegroundColor Yellow }
    }

    $bytecode = [D3DCompiler47]::ReadBlobAndRelease($codeBlob)
    [System.IO.File]::WriteAllBytes($outPath, $bytecode)
    Write-Host "[OK] Compiled $relPath -> $([System.IO.Path]::GetFileName($outPath)) ($($bytecode.Length) bytes)" -ForegroundColor Green
}

Write-Host "`nAll shaders compiled to .fxb successfully!" -ForegroundColor Cyan
