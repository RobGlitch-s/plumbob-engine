param(
    [Parameter(Mandatory)][string]$OutDir,
    [switch]$Stock
)

$ErrorActionPreference = "Stop"

$Version = "3.4.22"
$SourceHash = "60311d7eb782ba4db8dcf29c01c25e04071973a464a31dd96016dcdbe3ec9427"
$DevelHash = "8e2abf2c6a0d91593b1cc9af6da5368f916da7fc8defae1bb1921247ba30954b"

$Root = Split-Path -Parent $PSScriptRoot
$Patch = Join-Path $Root "native\SDL3\d3d12-descriptor-heaps.patch"
$Work = Join-Path ([IO.Path]::GetTempPath()) "plumbob-sdl-$([Guid]::NewGuid().ToString('N'))"

function Get-SdlArchive([string]$Name, [string]$Hash) {
    $Path = Join-Path $Work $Name
    Invoke-WebRequest -Uri "https://github.com/libsdl-org/SDL/releases/download/release-$Version/$Name" -OutFile $Path
    $Actual = (Get-FileHash $Path -Algorithm SHA256).Hash
    if ($Actual -ne $Hash) { throw "$Name has checksum $Actual, expected $Hash" }
    return $Path
}

if (Test-Path $OutDir) { throw "$OutDir already exists" }
New-Item -ItemType Directory -Path $Work | Out-Null

Expand-Archive (Get-SdlArchive "SDL3-devel-$Version-VC.zip" $DevelHash) (Join-Path $Work "devel")
$Devel = Join-Path $Work "devel\SDL3-$Version"

if (-not $Stock) {
    $Archive = Get-SdlArchive "SDL3-$Version.tar.gz" $SourceHash
    & "$env:SystemRoot\System32\tar.exe" -xzf $Archive -C $Work
    if ($LASTEXITCODE -ne 0) { throw "Could not extract $Archive" }
    $Source = Join-Path $Work "SDL3-$Version"

    & git -C $Source init -q
    & git -C $Source apply --verbose $Patch
    if ($LASTEXITCODE -ne 0) { throw "The SDL patch does not apply to $Version" }

    $Properties = Get-Content (Join-Path $Source "build-scripts\pkg-support\msvc\Directory.Build.props") -Raw
    $Properties.Replace("libsdl.org", "libsdl.org, modified by Plumbob Engine") |
        Set-Content (Join-Path $Source "VisualC\SDL\Directory.Build.props")

    $VsWhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
    $MsBuild = & $VsWhere -latest -products * -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
    if (-not $MsBuild) { throw "Visual Studio with Desktop development with C++ is required." }
    & $MsBuild (Join-Path $Source "VisualC\SDL\SDL.vcxproj") /m /v:minimal /p:BuildInParallel=true /p:Platform=x64 /p:Configuration=Release
    if ($LASTEXITCODE -ne 0) { throw "SDL build failed." }

    foreach ($Name in @("SDL3.dll", "SDL3.lib", "SDL3.pdb")) {
        Copy-Item (Join-Path $Source "VisualC\SDL\x64\Release\$Name") (Join-Path $Devel "lib\x64\$Name") -Force
    }
}

New-Item -ItemType Directory -Path (Split-Path -Parent $OutDir) -Force | Out-Null
Copy-Item $Devel $OutDir -Recurse
Write-Host "SDL $Version ready in $OutDir"
