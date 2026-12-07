$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
if (!(Test-Path $csc)) { throw '.NET Framework 4.8 x64 is required' }
New-Item -ItemType Directory -Force dist | Out-Null
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','Microsoft.CSharp.dll','System.Security.dll') | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:app.ico /out:dist\MusicArchive.exe $refs Audio.cs Program.cs Editor.cs SelfTest.cs Services.cs Collection.cs
if ($LASTEXITCODE -ne 0) { throw 'App compilation failed' }
$test=Start-Process -FilePath (Join-Path $PWD 'dist\MusicArchive.exe') -ArgumentList '--self-test' -Wait -PassThru
if ($test.ExitCode -ne 0) { if(Test-Path "$env:TEMP\MusicArchive-test-error.txt"){Get-Content "$env:TEMP\MusicArchive-test-error.txt"}; throw 'App self-test failed' }
# Official, pinned Chromaprint release; verify the published asset digest.
$release=Invoke-RestMethod 'https://api.github.com/repos/acoustid/chromaprint/releases/tags/v1.6.2' -Headers @{'User-Agent'='MusicArchive-build'}
$asset=$release.assets | Where-Object name -eq 'chromaprint-fpcalc-1.6.2-windows-x86_64.zip' | Select-Object -First 1
if (!$asset -or $asset.digest -notmatch '^sha256:[0-9a-f]{64}$'){throw 'Verified Chromaprint asset unavailable'}
$zip=Join-Path $env:TEMP 'musicarchive-chromaprint-1.6.2.zip'
Invoke-WebRequest $asset.browser_download_url -OutFile $zip -UseBasicParsing
if ((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() -ne $asset.digest.Substring(7)){throw 'Chromaprint hash mismatch'}
$extract=Join-Path $env:TEMP ('musicarchive-fp-'+[guid]::NewGuid())
Expand-Archive $zip $extract
$fp=Get-ChildItem $extract -Recurse -Filter fpcalc.exe | Select-Object -First 1
if (!$fp){throw 'fpcalc missing'}
New-Item -ItemType Directory -Force dist\fingerprint | Out-Null
Copy-Item "$($fp.Directory.FullName)\*" dist\fingerprint -Recurse -Force
Set-Content -Encoding UTF8 dist\fingerprint\SOURCE.txt 'Chromaprint 1.6.2 (LGPL 2.1 or later); official binary and source: https://github.com/acoustid/chromaprint/releases/tag/v1.6.2 . Used as a separate replaceable command-line executable.'
# App runtime uses the original independent CLI, including upstream notices.
$iscc = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
if (!(Test-Path $iscc)) { $iscc = (Get-Command ISCC.exe -ErrorAction Stop).Source }
& $iscc installer.iss
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
# Exercise custom directory installation and real uninstall. User data must survive.
$testDir=Join-Path $env:TEMP ('MusicArchive Install Test '+[guid]::NewGuid())
New-Item -ItemType Directory -Force $testDir | Out-Null
Set-Content (Join-Path $testDir 'keep-user-file.txt') 'keep'
$setup=Start-Process -FilePath (Join-Path $PWD 'dist\MusicArchive-Setup.exe') -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',('/DIR="'+$testDir+'"')) -Wait -PassThru
if($setup.ExitCode -ne 0 -or !(Test-Path (Join-Path $testDir 'MusicArchive.exe'))) {throw 'Installer smoke test failed'}
$test=Start-Process -FilePath (Join-Path $testDir 'MusicArchive.exe') -ArgumentList '--self-test' -Wait -PassThru
if($test.ExitCode -ne 0){throw 'Installed executable self-test failed'}
$ui=Start-Process -FilePath (Join-Path $testDir 'MusicArchive.exe') -ArgumentList '--ui-test' -Wait -PassThru
if($ui.ExitCode -ne 0){if(Test-Path "$env:TEMP\MusicArchive-ui-error.txt"){Get-Content "$env:TEMP\MusicArchive-ui-error.txt"};throw 'UI smoke test failed'}
if(Test-Path "$env:TEMP\MusicArchive-preview.png"){Copy-Item "$env:TEMP\MusicArchive-preview.png" dist\MusicArchive-preview.png -Force}
$un=Get-ChildItem $testDir -Filter 'unins*.exe' | Select-Object -First 1
if (!$un){throw 'Uninstaller not created'}
$rm=Start-Process -FilePath $un.FullName -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -Wait -PassThru
Start-Sleep -Seconds 2
if($rm.ExitCode -ne 0 -or (Test-Path (Join-Path $testDir 'MusicArchive.exe')) -or !(Test-Path (Join-Path $testDir 'keep-user-file.txt'))){throw 'Uninstall smoke test failed'}
(Get-FileHash dist\MusicArchive-Setup.exe -Algorithm SHA256).Hash.ToLowerInvariant() | Set-Content -Encoding ascii dist\MusicArchive-Setup.exe.sha256
Write-Host 'Build, self-tests, custom folder install and uninstall passed.'
