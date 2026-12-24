$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dir = $PSScriptRoot
$appOut = Join-Path $dir 'RandomCursor.exe'
$setupOut = Join-Path $dir 'RandomCursor-Setup.exe'
$ico = Join-Path $dir 'app.ico'

$icoArg = if (Test-Path $ico) { "/win32icon:$ico" } else { "" }

# 1. Build main application (RandomCursor.exe)
& $csc /nologo /target:winexe /optimize+ /codepage:65001 $icoArg `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /reference:System.IO.Compression.dll `
    /out:$appOut `
    (Join-Path $dir 'AssemblyInfo.cs') `
    (Join-Path $dir 'Program.cs') `
    (Join-Path $dir 'ManagerForm.cs')

if ($LASTEXITCODE -ne 0) {
    throw "RandomCursor.exe compilation failed with exit code $LASTEXITCODE"
}
Write-Host "Built successfully: $appOut" -ForegroundColor Green

# 2. Build standalone GUI installer (RandomCursor-Setup.exe) embedding RandomCursor.exe & LICENSE
$lic = Join-Path $dir 'LICENSE'
$licArg = if (Test-Path $lic) { "/resource:$lic,LICENSE" } else { "" }

& $csc /nologo /target:winexe /optimize+ /codepage:65001 $icoArg `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    "/resource:$appOut,RandomCursor.exe" `
    $licArg `
    /out:$setupOut `
    (Join-Path $dir 'InstallerAssemblyInfo.cs') `
    (Join-Path $dir 'Installer.cs')

if ($LASTEXITCODE -ne 0) {
    throw "RandomCursor-Setup.exe compilation failed with exit code $LASTEXITCODE"
}
Write-Host "Built successfully: $setupOut" -ForegroundColor Green
