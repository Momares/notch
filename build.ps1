$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$netDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpfDir = Join-Path $netDir "WPF"
$winmdDir = "C:\Windows\System32\WinMetadata"
$rootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$outExe = Join-Path $rootDir "Notch.exe"

if (!(Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$refs = @(
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Security.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll",
    "/r:System.Xaml.dll",
    "/r:$netDir\System.Runtime.dll",
    "/r:$netDir\System.Runtime.InteropServices.WindowsRuntime.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$winmdDir\Windows.Foundation.winmd",
    "/r:$winmdDir\Windows.Media.winmd",
    "/r:$winmdDir\Windows.Storage.winmd"
)

$sources = @(
    (Join-Path $rootDir "NativeNotch\Program.cs"),
    (Join-Path $rootDir "NativeNotch\Services\AppLogger.cs"),
    (Join-Path $rootDir "NativeNotch\Services\SafeStorage.cs"),
    (Join-Path $rootDir "NativeNotch\Services\FullscreenService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\JalaliHelper.cs"),
    (Join-Path $rootDir "NativeNotch\Services\ShellIconHelper.cs"),
    (Join-Path $rootDir "NativeNotch\Services\NotificationService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\MediaService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\AudioService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\SpectrumService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\SystemService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\ProductivityService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\FileDropService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\ClipboardService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\LauncherService.cs"),
    (Join-Path $rootDir "NativeNotch\Services\UpdateService.cs"),
    (Join-Path $rootDir "NativeNotch\UI\UiFactory.cs"),
    (Join-Path $rootDir "NativeNotch\UI\CompactNotchView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\MediaTabView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\AudioTabView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\TimeTabView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\TasksTabView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\FileDropView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\ClipboardView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\LauncherView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\ToolsTabView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\SystemTabView.cs"),
    (Join-Path $rootDir "NativeNotch\UI\NotchWindow.cs")
)

$fontDir = Join-Path $rootDir "NativeNotch\Fonts"
$resources = @(
    "/resource:$fontDir\Vazirmatn-Regular.ttf,Vazirmatn-Regular.ttf",
    "/resource:$fontDir\Vazirmatn-Medium.ttf,Vazirmatn-Medium.ttf",
    "/resource:$fontDir\Vazirmatn-SemiBold.ttf,Vazirmatn-SemiBold.ttf",
    "/resource:$fontDir\Vazirmatn-Bold.ttf,Vazirmatn-Bold.ttf"
)

& $csc /nologo /optimize+ /platform:x64 /target:winexe /out:$outExe @refs @resources @sources
if ($LASTEXITCODE -ne 0) {
    throw "Native Notch compilation failed with exit code $LASTEXITCODE"
}

$sizeKb = [math]::Round((Get-Item $outExe).Length / 1KB, 1)
Write-Host "Built pure native Windows executable: $outExe ($sizeKb KB)"
