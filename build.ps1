$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
if (!(Test-Path $csc)) { $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'; $csc=Join-Path $framework 'csc.exe' }
if (!(Test-Path $csc)) { throw '.NET Framework 4.8 is required' }
New-Item -ItemType Directory -Force dist | Out-Null
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','Microsoft.CSharp.dll') | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /out:dist\MusicArchive.exe $refs Audio.cs Program.cs Editor.cs SelfTest.cs
if ($LASTEXITCODE -ne 0) { throw 'App compilation failed' }
$test=Start-Process -FilePath (Join-Path $PWD 'dist\MusicArchive.exe') -ArgumentList '--self-test' -Wait -PassThru
if ($test.ExitCode -ne 0) { if(Test-Path "$env:TEMP\MusicArchive-test-error.txt"){Get-Content "$env:TEMP\MusicArchive-test-error.txt"}; throw 'App self-test failed' }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /out:dist\MusicArchive-Setup.exe /resource:dist\MusicArchive.exe,MusicArchive.exe $refs Setup.cs
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
(Get-FileHash dist\MusicArchive-Setup.exe -Algorithm SHA256).Hash.ToLowerInvariant() | Set-Content -Encoding ascii dist\MusicArchive-Setup.exe.sha256
Write-Host 'Build and self-tests passed.'
