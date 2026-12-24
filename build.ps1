$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dir = $PSScriptRoot
$out = Join-Path $dir 'RandomCursor.exe'
$ico = Join-Path $dir 'app.ico'

$icoArg = if (Test-Path $ico) { "/win32icon:$ico" } else { "" }

& $csc /nologo /target:winexe /optimize+ /codepage:65001 $icoArg `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /reference:System.IO.Compression.dll `
    /out:$out `
    (Join-Path $dir 'AssemblyInfo.cs') `
    (Join-Path $dir 'Program.cs') `
    (Join-Path $dir 'ManagerForm.cs')

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}
Write-Host "Built successfully: $out" -ForegroundColor Green

