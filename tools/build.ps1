<#
  NETCOLLECT - build everything on Windows

    powershell -ExecutionPolicy Bypass -File tools\build.ps1            # page + program + installer
    powershell -ExecutionPolicy Bypass -File tools\build.ps1 -NoSetup   # without the Inno Setup installer

  Needs: Python 3 (builds the single-file page), .NET Framework 4.x csc.exe (part of Windows),
         Inno Setup 6 for the installer (installed with Chocolatey when missing and -InstallInno is given).
  Output: build\ (program files)  and  dist\NETCOLLECT-Setup-<version>.exe, NETCOLLECT-<version>-portable.zip, SHA256SUMS.txt
#>
param([switch]$NoSetup, [switch]$InstallInno)
$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $Root
$Version = (Get-Content "$Root\VERSION" -Raw).Trim()
Write-Host "NETCOLLECT $Version" -ForegroundColor Cyan

# the program reports its own version - keep it in step with VERSION
$cs = Get-Content "$Root\src\NETCOLLECT.cs" -Raw
if ($cs -notmatch "public const string Version = `"$([regex]::Escape($Version))`"") { throw "src\NETCOLLECT.cs: App.Version does not match VERSION ($Version)" }

Remove-Item -Recurse -Force "$Root\build", "$Root\dist" -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path "$Root\build\app", "$Root\dist" | Out-Null

# ---- page --------------------------------------------------------------------------------------
$py = Get-Command python -ErrorAction SilentlyContinue
if (-not $py) { $py = Get-Command py -ErrorAction SilentlyContinue }
if (-not $py) { throw 'Python 3 is needed to build the page (web\build.py).' }
Push-Location "$Root\web"
& $py.Source build.py "$Root\build\app\index.html"; if ($LASTEXITCODE) { throw 'page build failed' }
Pop-Location
Write-Host '[ok] page'

# ---- program -----------------------------------------------------------------------------------
$csc = @("$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe", "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw 'csc.exe (.NET Framework 4.x) not found' }
& $csc /nologo /target:winexe /platform:anycpu /optimize+ "/out:$Root\build\NETCOLLECT.exe" "/win32icon:$Root\assets\NETCOLLECT.ico" `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Security.dll `
  "$Root\src\NETCOLLECT.cs"
if ($LASTEXITCODE) { throw 'compiling NETCOLLECT.exe failed' }
& $csc /nologo /target:exe /platform:anycpu /optimize+ "/out:$Root\build\NETCOLLECT-Askpass.exe" "/win32icon:$Root\assets\NETCOLLECT.ico" /r:System.Security.dll "$Root\src\Askpass.cs"
if ($LASTEXITCODE) { throw 'compiling NETCOLLECT-Askpass.exe failed' }
Copy-Item "$Root\assets\NETCOLLECT.ico" "$Root\build\"
Write-Host '[ok] program'

# ---- installer ---------------------------------------------------------------------------------
if (-not $NoSetup) {
  $iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
  if (-not $iscc -and $InstallInno) {
    choco install innosetup -y --no-progress | Out-Host
    $iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
  }
  if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) not found - install it from https://jrsoftware.org or run with -InstallInno, or use -NoSetup' }
  & $iscc /Q "/DAppVer=$Version" "$Root\installer\NETCOLLECT.iss"
  if ($LASTEXITCODE) { throw 'Inno Setup failed' }
  Write-Host '[ok] installer'
  # the same installer inside a .zip, for networks/browsers that block .exe downloads
  Compress-Archive -Path "$Root\dist\NETCOLLECT-Setup-$Version.exe" -DestinationPath "$Root\dist\NETCOLLECT-Setup-$Version.zip" -CompressionLevel Optimal -Force
  Write-Host '[ok] installer zip'
}

# ---- portable zip (no installation) -------------------------------------------------------------
$pz = Join-Path $Root 'build\portable\NETCOLLECT'
New-Item -ItemType Directory -Force -Path "$pz\app" | Out-Null
Copy-Item "$Root\build\NETCOLLECT.exe", "$Root\build\NETCOLLECT-Askpass.exe", "$Root\assets\NETCOLLECT.ico", "$Root\README.md" $pz
Copy-Item "$Root\build\app\index.html" "$pz\app\"
@"
NETCOLLECT $Version - portable

1. Unzip this folder anywhere you like (not into a OneDrive/SharePoint-synced folder, the data is sensitive).
2. Right-click the zip first > Properties > Unblock, or Windows may block the programs.
3. Start NETCOLLECT.exe. No installation or administrator rights are needed.

Data (projects, collected output, scans, logs):  %USERPROFILE%\NETCOLLECT
Saved logins (DPAPI-encrypted):                  %LOCALAPPDATA%\NETCOLLECT
To remove: quit NETCOLLECT from its tray icon and delete this folder (and the two folders above if you want the data gone).
The installer (NETCOLLECT-Setup-$Version.exe) adds Start menu/desktop shortcuts and an uninstaller instead.
"@ | Set-Content "$pz\README-portable.txt" -Encoding utf8
Compress-Archive -Path $pz -DestinationPath "$Root\dist\NETCOLLECT-$Version-portable.zip" -CompressionLevel Optimal -Force
Write-Host '[ok] portable zip'

Get-ChildItem "$Root\dist" -File | Where-Object Name -ne 'SHA256SUMS.txt' | ForEach-Object {
  "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.Name
} | Set-Content "$Root\dist\SHA256SUMS.txt" -Encoding ascii
Get-ChildItem "$Root\dist" | Format-Table Name, Length -AutoSize
