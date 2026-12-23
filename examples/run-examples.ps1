# Script: run-examples.ps1
# Description: Build CqlSdkExamples and run each of its examples, one by one, with --no-explorer.
#              The examples are the codes in the switch of CqlSdkExamples/Program.cs, except 000,
#              which runs them all and waits for Enter after each. An example fails when it exits
#              with a non-zero code; the script runs the rest, then exits 1 if any failed.
# Usage: ./run-examples.ps1 [-Configuration <Release|Debug>] [-NoBuild] [-Code <code>[,<code>...]]

[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [switch]$NoBuild,
    [string[]]$Code = @()
)

$ErrorActionPreference = "Stop"

$projectDir = Join-Path $PSScriptRoot "CqlSdkExamples"
$project = Join-Path $projectDir "CqlSdkExamples.csproj"

if (-not $NoBuild) {
    dotnet build $project --configuration $Configuration
    if ($LASTEXITCODE -ne 0) { Write-Error "Building $project failed"; exit 1 }
}

$dll = Get-ChildItem -Path (Join-Path $projectDir "bin/$Configuration") -Filter "CqlSdkExamples.dll" -Recurse |
    Select-Object -First 1
if (-not $dll) { Write-Error "CqlSdkExamples.dll not found under $projectDir/bin/$Configuration"; exit 1 }

$programCs = Get-Content (Join-Path $projectDir "Program.cs") -Raw
$examples = @([regex]::Matches($programCs, 'case "(\d{3})"') |
    ForEach-Object { $_.Groups[1].Value } |
    Where-Object { $_ -ne "000" })
if ($examples.Count -eq 0) { Write-Error "No example codes found in $projectDir/Program.cs"; exit 1 }

# pwsh -File passes "310,400" as one string, so split it here.
$Code = @($Code | ForEach-Object { $_ -split "," } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
if ($Code.Count -eq 0) {
    $Code = $examples
}
else {
    # The program does nothing for a code it does not know, and exits 0.
    $unknown = @($Code | Where-Object { $examples -notcontains $_ })
    if ($unknown.Count -gt 0) { Write-Error "Not an example code: $($unknown -join ', ')"; exit 1 }
}

# Examples that cannot run here, each with its reason, as "<code>" = "<reason>". None, at present.
$skip = @{}

$failed = @()
Push-Location $dll.DirectoryName
try {
    foreach ($c in $Code) {
        if ($skip.ContainsKey($c)) {
            Write-Host "===== Example $c skipped: $($skip[$c]) ====="
            continue
        }
        Write-Host "===== Example $c ====="
        dotnet $dll.FullName $c --no-explorer
        if ($LASTEXITCODE -ne 0) {
            Write-Host "===== Example $c failed with exit code $LASTEXITCODE ====="
            $failed += $c
        }
    }
}
finally {
    Pop-Location
}

if ($failed.Count -gt 0) {
    Write-Error "$($failed.Count) of $($Code.Count) examples failed: $($failed -join ', ')"
    exit 1
}
Write-Host "All $($Code.Count) examples ran: $($Code -join ', ')"
