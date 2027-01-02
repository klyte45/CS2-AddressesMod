# Run in a fresh PowerShell 7 process, no game or mod SDK required.
$ErrorActionPreference = "Stop"
Add-Type -Path (Join-Path $PSScriptRoot "../BelzontAdr/Junctions/JunctionGraph.cs"),
    (Join-Path $PSScriptRoot "../BelzontAdr/Junctions/JunctionLabelStyle.cs"),
    (Join-Path $PSScriptRoot "JunctionTests.cs")
Write-Output "$([JunctionTests]::Run()) junction checks passed."
