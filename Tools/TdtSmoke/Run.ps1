param(
    [Parameter(Mandatory = $true)][string]$MapDll,
    [string]$Bve = "$env:ProgramFiles\mackoy\BveTs6",
    [string]$Ex = "$env:PUBLIC\Documents\BveEx\2.0"
)
$ErrorActionPreference = 'Stop'
$compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$models = (Resolve-Path -LiteralPath "$PSScriptRoot\..\..\Samples\Signals\TDT").Path
$Bve = (Resolve-Path -LiteralPath $Bve).Path
$Ex = (Resolve-Path -LiteralPath $Ex).Path
$temp = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("TdtSmoke-" + [guid]::NewGuid()))
Copy-Item -LiteralPath $MapDll -Destination "$temp\CASCO_Urbalis888_Map.dll"
Copy-Item -LiteralPath "$Bve\SlimDX.dll" -Destination $temp.FullName
Push-Location $temp.FullName
try {
    & $compiler /nologo /platform:x64 /r:System.Drawing.dll /out:Smoke.exe "$PSScriptRoot\Smoke.cs"
    if ($LASTEXITCODE) { throw 'Smoke test compilation failed' }
    .\Smoke.exe $temp.FullName $Bve $Ex
    if ($LASTEXITCODE) { throw 'TDT checks failed' }
    & $compiler /nologo /platform:x64 /r:System.Windows.Forms.dll /r:SlimDX.dll /out:MeshCheck.exe "$PSScriptRoot\MeshCheck.cs"
    if ($LASTEXITCODE) { throw 'Mesh check compilation failed' }
    .\MeshCheck.exe $models
    if ($LASTEXITCODE) { throw 'TDT model checks failed' }
    Write-Output "Preview images: $temp"
} finally { Pop-Location }
