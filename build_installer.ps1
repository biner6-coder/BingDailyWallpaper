$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$env:DOTNET_CLI_HOME = Join-Path $root ".dotnet_home"
$env:APPDATA = Join-Path $root ".dotnet_home\AppData"
$env:LOCALAPPDATA = Join-Path $root ".dotnet_home\LocalAppData"
$env:DOTNET_NOLOGO = "1"

$stagingFull = Join-Path $root ".build_staging\full"
$stagingPayload = Join-Path $root ".build_staging\payload"
$payloadDir = Join-Path $root "src\BingDailyWallpaper.Setup\Payload"
$payloadZip = Join-Path $payloadDir "payload.zip"
$distDir = Join-Path $root "dist"

if (Test-Path (Join-Path $root ".build_staging")) { Remove-Item -Recurse -Force (Join-Path $root ".build_staging") }
if (Test-Path $payloadZip) { Remove-Item -Force $payloadZip }
if (Test-Path $distDir) { Remove-Item -Recurse -Force $distDir }

New-Item -ItemType Directory -Force -Path $stagingFull | Out-Null
New-Item -ItemType Directory -Force -Path $stagingPayload | Out-Null
New-Item -ItemType Directory -Force -Path $payloadDir | Out-Null
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

Write-Host "[1/4] Publishing BingDailyWallpaper (win-x64 self-contained)..."
dotnet publish "src/BingDailyWallpaper/BingDailyWallpaper.csproj" `
    -c Release -r win-x64 --self-contained true --no-restore `
    -p:DebugType=none -p:DebugSymbols=false `
    -o $stagingFull

Write-Host "[2/4] Publishing Uninstaller..."
dotnet publish "src/BingDailyWallpaper.Uninstaller/BingDailyWallpaper.Uninstaller.csproj" `
    -c Release -r win-x64 --self-contained true --no-restore `
    -p:DebugType=none -p:DebugSymbols=false `
    -o $stagingFull

# Managed framework assemblies are already bundled in Setup via IncludeAllContentForSelfExtract=true.
# Include app/uninstaller files + all native runtime DLLs (coreclr, hostfxr, hostpolicy, wpfgfx, etc.) in payload.zip
# so the installed folder is 100% complete and identical to full self-contained publish.
Get-ChildItem -Path $stagingFull -Recurse -File | Where-Object { $_.Extension -ne ".pdb" } | ForEach-Object {
    $file = $_
    $relPath = $file.FullName.Substring($stagingFull.Length).TrimStart('\', '/')
    $includeInPayload = $false

    if ($file.Name -like "BingDailyWallpaper.*" -or $file.Name -like "Uninstall.*") {
        $includeInPayload = $true
    } elseif ($file.Extension -ieq ".dll") {
        try {
            [void][System.Reflection.AssemblyName]::GetAssemblyName($file.FullName)
            # Pure managed assembly -> already extracted by Setup's IncludeAllContentForSelfExtract
        } catch {
            # Native DLL (coreclr.dll, hostfxr.dll, hostpolicy.dll, wpfgfx_cor3.dll, etc.) -> include in payload!
            $includeInPayload = $true
        }
    } else {
        $includeInPayload = $true
    }

    if ($includeInPayload) {
        $dst = Join-Path $stagingPayload $relPath
        $dstParent = Split-Path -Parent $dst
        if (-not (Test-Path $dstParent)) {
            New-Item -ItemType Directory -Force -Path $dstParent | Out-Null
        }
        Copy-Item -Force $file.FullName $dst
    }
}

Write-Host "[3/4] Compressing application + native runtime payload..."
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $stagingPayload,
    $payloadZip,
    [System.IO.Compression.CompressionLevel]::Optimal,
    $false
)
Write-Host "Payload size: $([Math]::Round((Get-Item $payloadZip).Length / 1MB, 2)) MB"

Write-Host "[4/4] Building single-file installer BingDailyWallpaper_v0.3-windows-x64.exe..."
dotnet publish "src/BingDailyWallpaper.Setup/BingDailyWallpaper.Setup.csproj" `
    -c Release -r win-x64 --self-contained true --no-restore `
    -p:PublishSingleFile=true `
    -p:IncludeAllContentForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false `
    -o $distDir

$installerName = "BingDailyWallpaper_v0.3-windows-x64.exe"
$builtInstaller = Join-Path $distDir $installerName
$rootInstaller = Join-Path $root $installerName
Copy-Item -Force $builtInstaller $rootInstaller

# Remove legacy root binaries if present
Get-ChildItem -Path $root -Filter "BingDailyWallpaper_v*.exe" | Where-Object { $_.Name -ne $installerName } | Remove-Item -Force

if (Test-Path (Join-Path $root ".build_staging")) {
    Remove-Item -Recurse -Force (Join-Path $root ".build_staging")
}

$finalSizeMb = [Math]::Round((Get-Item $rootInstaller).Length / 1MB, 2)
Write-Host "SUCCESS! Installer generated at: $rootInstaller ($finalSizeMb MB)"
