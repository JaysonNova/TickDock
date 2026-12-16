$ErrorActionPreference = 'Stop'
$version = ([xml](Get-Content -Raw TickDock.csproj)).Project.PropertyGroup.Version
$compiler = Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe'
& $compiler /V3 /INPUTCHARSET UTF8 "/DVERSION=$version" packaging\installer.nsi
if ($LASTEXITCODE) { throw "NSIS returned $LASTEXITCODE" }

$setup = "TickDock-$version-Setup.exe"
$files = @($setup, 'TickDock.exe')
$hashes = foreach ($file in $files) {
    (Get-FileHash "dist\$file").Hash.ToLower() + "  $file"
}
[IO.File]::WriteAllText("$pwd\dist\SHA256SUMS", ($hashes -join "`n") + "`n")

if ($env:GITHUB_ACTIONS -ne 'true') { return }
$homeDir = "$env:LOCALAPPDATA\Programs\TickDock"
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'TickDock.lnk'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\TickDock'
function Invoke-Checked([string]$exe, [string]$option) {
    $p = Start-Process $exe -WorkingDirectory $pwd.Path -ArgumentList $option -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "$exe failed with $($p.ExitCode)" }
}
Invoke-Checked "dist\$setup" '/S'
if (!(Test-Path $link) -or (Get-ItemProperty $key).DisplayVersion -ne $version) { throw 'Missing shortcut or uninstall entry' }
if ((Get-FileHash "$homeDir\TickDock.exe").Hash -ne (Get-FileHash dist\TickDock.exe).Hash) { throw 'Installed binary mismatch' }
Invoke-Checked "$homeDir\TickDock.exe" '--test'
Invoke-Checked "$homeDir\Uninstall.exe" '/S'
# NSIS can finish removal in a temporary child process.
$deadline = (Get-Date).AddSeconds(15)
while (((Test-Path $homeDir) -or (Test-Path $link) -or (Test-Path $key)) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 250
}
if (Test-Path $homeDir) { Get-ChildItem -Force $homeDir }
foreach ($path in @($homeDir, $link, $key)) {
    if (Test-Path $path) { throw "Uninstall left $path" }
}
