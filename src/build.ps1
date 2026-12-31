$ErrorActionPreference = 'Stop'

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $dir "QuickShot.cs"
$osdSrc = Join-Path $dir "ShotOsd.cs"
$uiSrc = Join-Path $dir "ShotConfigUi.cs"

$targets = @(
    @{ Out = "多模式截图_命令行版.exe";   Define = "DEFAULT_MODE_SNIP" },
    @{ Out = "自由截图_WinShiftS.exe";    Define = "DEFAULT_MODE_SNIP" },
    @{ Out = "游戏HDR截图_WinAltPrtSc.exe"; Define = "DEFAULT_MODE_HDR" },
    @{ Out = "全屏保存截图_WinPrtSc.exe"; Define = "DEFAULT_MODE_WINPRTSC" },
    @{ Out = "普通剪贴板截图_PrtSc.exe";  Define = "DEFAULT_MODE_PRTSC" },
    @{ Out = "防拦截静默直截_无按键.exe"; Define = "DEFAULT_MODE_DIRECT" }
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

$uiOut = Join-Path $dir "截屏提示设置.exe"
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$uiOut" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $uiSrc $osdSrc
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed for 截屏提示设置.exe"
}
$uiItem = Get-Item $uiOut
Write-Host ("已编译 {0,-26} ({1} 字节)" -f $uiItem.Name, $uiItem.Length)
