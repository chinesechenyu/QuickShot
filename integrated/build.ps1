$ErrorActionPreference = 'Stop'

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"

$common = @(
    (Join-Path $src "Config.cs"),
    (Join-Path $src "Sound.cs"),
    (Join-Path $src "Osd.cs"),
    (Join-Path $src "HotkeySupport.cs")
)

$runnerOut = Join-Path $root "一键截屏.exe"
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$runnerOut" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ($common + @((Join-Path $src "CaptureEngine.cs"), (Join-Path $src "RunnerMain.cs")))
if ($LASTEXITCODE -ne 0) { throw "Failed to build 一键截屏.exe" }
Write-Host ("已编译 一键截屏.exe     ({0} 字节)" -f (Get-Item $runnerOut).Length)

$uiOut = Join-Path $root "一键截屏配置.exe"
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$uiOut" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ($common + @((Join-Path $src "ConfigUi.cs")))
if ($LASTEXITCODE -ne 0) { throw "Failed to build 一键截屏配置.exe" }
Write-Host ("已编译 一键截屏配置.exe ({0} 字节)" -f (Get-Item $uiOut).Length)
