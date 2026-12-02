# Builds dist\DeskHaven-Setup-<version>.exe (needs the .NET 8 SDK and Inno Setup 6).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root\DeskHaven.csproj")).Project.PropertyGroup.Version

# Build in a short temporary folder: deep checkouts run into the 260 character path limit.
$work = Join-Path $env:TEMP 'dh-build'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
robocopy $root $work /E /XD "$root\bin" "$root\obj" "$root\dist" "$root\.git" /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "copy failed" }

dotnet publish "$work\DeskHaven.csproj" -c Release -r win-x64 --self-contained true -p:DebugType=none -o "$work\dist\app" -nologo -v q
if ($LASTEXITCODE -ne 0) { throw "publish failed" }

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 not found" }
& $iscc /Qp "/DVersion=$version" "$work\installer\DeskHaven.iss"
if ($LASTEXITCODE -ne 0) { throw "installer build failed" }

New-Item -ItemType Directory -Force "$root\dist" | Out-Null
Copy-Item "$work\dist\DeskHaven-Setup-$version.exe" "$root\dist" -Force
Get-Item "$root\dist\DeskHaven-Setup-$version.exe" | Select-Object Name, @{n='MB';e={[math]::Round($_.Length/1MB,1)}}
