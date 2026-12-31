$ErrorActionPreference = 'Stop'

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $dir "HdrDirectShot.cs"
$osdSrc = Join-Path (Split-Path -Parent $dir) "ShotOsd.cs"

$targets = @(
    @{ Out = "HDR静默直截_仅PNG.exe";    Define = "DEFAULT_SAVE_PNG_ONLY" },
    @{ Out = "HDR静默直截_PNG加JXR.exe"; Define = "DEFAULT_SAVE_JXR" }
)

foreach ($t in $targets) {
    $outPath = Join-Path $dir $t.Out
    & $csc /nologo /target:winexe /platform:x64 /optimize+ "/define:$($t.Define)" "/out:$outPath" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $src $osdSrc
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed for $($t.Out)"
    }
    $item = Get-Item $outPath
    Write-Host ("已编译 {0,-26} ({1} 字节)" -f $item.Name, $item.Length)
}
