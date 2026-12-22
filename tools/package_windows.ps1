param(
    [string]$Version = "0.9.11",
    [string]$SdlDir = $env:SDL3_DIR,
    [string]$GameDir = $env:SIMS_GAME_DIR
)

$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $PSScriptRoot
$Dist = Join-Path $Root "dist"
$StageRoot = Join-Path $Root ".package-staging\windows-x64"
$Stage = Join-Path $StageRoot "Plumbob Engine"
$ZipPath = Join-Path $Dist "Plumbob-Engine-Windows-x64.zip"

if ([string]::IsNullOrWhiteSpace($SdlDir) -or -not (Test-Path $SdlDir)) {
    throw "SDL3 directory not found. Pass -SdlDir or set SDL3_DIR (got '$SdlDir')."
}

$SdlDll = @(
    (Join-Path $SdlDir "lib\x64\SDL3.dll"),
    (Join-Path $SdlDir "bin\SDL3.dll"),
    (Join-Path $SdlDir "lib\SDL3.dll"),
    (Join-Path $SdlDir "SDL3.dll")
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $SdlDll) {
    $FoundDll = Get-ChildItem -Path $SdlDir -Recurse -Filter "SDL3.dll" -File -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch 'arm64|x86' } |
        Select-Object -First 1
    if (-not $FoundDll) {
        $FoundDll = Get-ChildItem -Path $SdlDir -Recurse -Filter "SDL3.dll" -File -ErrorAction SilentlyContinue | Select-Object -First 1
    }
    if ($FoundDll) {
        $SdlDll = $FoundDll.FullName
    }
}
if (-not $SdlDll) {
    throw "SDL3.dll not found under $SdlDir"
}

if (Test-Path $Stage) { Remove-Item $Stage -Recurse -Force }
New-Item -ItemType Directory -Path $Dist -Force | Out-Null
New-Item -ItemType Directory -Path $Stage -Force | Out-Null

$NativeBuild = Join-Path $StageRoot "Direct3D11"
& cmake -S (Join-Path $Root "native\Direct3D11") -B $NativeBuild -A x64 "-DSDL3_DIR=$SdlDir"
if ($LASTEXITCODE -ne 0) { throw "Direct3D 11 configuration failed. Use the SDL3 VC development package." }
& cmake --build $NativeBuild --config Release
if ($LASTEXITCODE -ne 0) { throw "Direct3D 11 build failed." }

$DxcExe = (Get-Command dxc.exe -ErrorAction SilentlyContinue)?.Source
if (-not $DxcExe) {
    $KitsBin = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
    $DxcExe = Get-ChildItem -Path $KitsBin -Filter "dxc.exe" -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\dxc\.exe$' } |
        Sort-Object FullName -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $DxcExe) { throw "Could not find dxc.exe in the Windows SDK." }

function Build-Direct3DShaders([string]$Source, [string]$Output) {
    Write-Host "Compiling Direct3D 11 and 12 shaders in $Source"
    & (Join-Path $Stage "SimsSDL.exe") --compile-dxbc $Source $Output | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "DXBC compilation failed for $Source" }
    foreach ($File in Get-ChildItem -Path $Source -Filter "*.hlsl" -File) {
        $Profile = if ($File.BaseName.EndsWith(".vert")) { "vs_6_0" } else { "ps_6_0" }
        $DxilOut = Join-Path $Output "$($File.BaseName).dxil"
        & $DxcExe -T $Profile -E main -O3 -Fo $DxilOut $File.FullName
        if ($LASTEXITCODE -ne 0) { throw "DXIL compilation failed for $($File.Name)" }
    }
}

Write-Host "Publishing self-contained Windows SimsSDL client + simulation engine ($Version)..."
$Project = Join-Path $Root "native\SimsSDL\SimsSDL.csproj"
& dotnet restore $Project -r win-x64 -p:EnableWindowsTargeting=true -p:NuGetAudit=false --disable-build-servers -nologo
if ($LASTEXITCODE -ne 0) {
    throw "dotnet restore failed with exit code $LASTEXITCODE"
}
& dotnet clean $Project -c Release -p:EnableWindowsTargeting=true --disable-build-servers -nologo | Out-Null
& dotnet publish $Project `
    -c Release `
    -r win-x64 `
    --self-contained true `
    --no-restore `
    -p:Version="$Version" `
    -p:InformationalVersion="$Version" `
    -p:EnableWindowsTargeting=true `
    -p:NuGetAudit=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -p:Deterministic=true `
    -p:PathMap="$Root=/src" `
    --disable-build-servers `
    -o $Stage
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

Get-ChildItem -Path $Stage -Recurse -File -Filter "*.pdb" -ErrorAction SilentlyContinue | Remove-Item -Force

Copy-Item $SdlDll (Join-Path $Stage "SDL3.dll") -Force

Copy-Item (Join-Path $NativeBuild "Release\PlumbobD3D11.dll") $Stage -Force
Build-Direct3DShaders (Join-Path $Root "native\SimsSDL\Shaders\hlsl") (Join-Path $Stage "Shaders")

$IconPng = Join-Path $Root "dist\sims1-icon.png"
if (Test-Path $IconPng) {
    Copy-Item $IconPng (Join-Path $Stage "sims1-icon.png") -Force
}

$PacksDestRoot = Join-Path $Stage "Packs"
New-Item -ItemType Directory -Path $PacksDestRoot -Force | Out-Null
foreach ($PackName in @("lighting", "seasons", "cc-browser", "smart-free-will")) {
    $PackSrc = Join-Path $Root "packs\$PackName"
    if (-not (Test-Path (Join-Path $PackSrc "pack.json"))) {
        throw "Missing bundled pack at $PackSrc"
    }
    $PackDst = Join-Path $PacksDestRoot $PackName
    Copy-Item -Path $PackSrc -Destination $PackDst -Recurse -Force
    Get-ChildItem -Path $PackDst -Recurse -Force -Filter ".DS_Store" -ErrorAction SilentlyContinue | Remove-Item -Force
    $PackHlsl = Join-Path $PackDst "shaders-hlsl"
    $PackShadersOut = Join-Path $PackDst "files\Downloads\local.$PackName\shaders"
    if (Test-Path $PackHlsl) {
        Build-Direct3DShaders $PackHlsl $PackShadersOut
        & python (Join-Path $Root "tools\seal_pack_resources.py") $PackDst
        if ($LASTEXITCODE -ne 0) {
            throw "seal_pack_resources.py failed for $PackName with exit code $LASTEXITCODE"
        }
        Remove-Item $PackHlsl -Recurse -Force
    }
}

$GameArgs = @("--platform", "windows")
if (-not [string]::IsNullOrWhiteSpace($GameDir) -and (Test-Path $GameDir)) {
    $GameArgs += @("--game", $GameDir)
}
$LocalGame = Join-Path $Root "runtime\game"
if (Test-Path $LocalGame) {
    $GameArgs += @("--game", $LocalGame)
}

& python (Join-Path $Root "tools\checks\check_release_bundle.py") $Stage @GameArgs
if ($LASTEXITCODE -ne 0) {
    throw "check_release_bundle.py failed with exit code $LASTEXITCODE"
}

if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
Compress-Archive -Path $Stage -DestinationPath $ZipPath -Force
Write-Host "Built $Stage and $ZipPath ($Version)"
