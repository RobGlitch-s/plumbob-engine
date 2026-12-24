param(
    [Parameter(Mandatory)][string]$SdlDir,
    [Parameter(Mandatory)][string]$Dxc,
    [switch]$DebugLayer
)

$ErrorActionPreference = "Stop"

$Source = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) "native\SDL3"
$Build = Join-Path ([IO.Path]::GetTempPath()) "plumbob-sdl-check-$([Guid]::NewGuid().ToString('N'))"

& cmake -S $Source -B $Build -A x64 "-DSDL3_DIR=$SdlDir"
if ($LASTEXITCODE -ne 0) { throw "Descriptor heap test configuration failed." }
& cmake --build $Build --config Release
if ($LASTEXITCODE -ne 0) { throw "Descriptor heap test build failed." }

$Output = Join-Path $Build "Release"
foreach ($Stage in @("vert", "frag")) {
    $Target = if ($Stage -eq "vert") { "vs_6_0" } else { "ps_6_0" }
    & $Dxc -T $Target -E main -Fo (Join-Path $Output "$Stage.dxil") (Join-Path $Source "DescriptorHeapTest.$Stage.hlsl")
    if ($LASTEXITCODE -ne 0) { throw "Descriptor heap test shader build failed." }
}
Copy-Item (Join-Path $SdlDir "lib\x64\SDL3.dll") $Output

$Arguments = @((Join-Path $Output "vert.dxil"), (Join-Path $Output "frag.dxil"))
if ($DebugLayer) { $Arguments += "--debug" }
& (Join-Path $Output "DescriptorHeapTest.exe") @Arguments
if ($LASTEXITCODE -ne 0) { throw "Descriptor heap test failed with exit code $LASTEXITCODE" }
