$ErrorActionPreference = 'Stop'
$version = ([xml](Get-Content -Raw WinUI/TickDock.csproj)).Project.PropertyGroup.Version
$compiler = Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe'
$app = (Resolve-Path dist/app).Path
if (!(Test-Path "$app\TickDock.exe")) { throw 'Publish the WinUI project first' }
# Only remove files that this package installed. Preserve any user additions.
$commands = foreach ($item in (Get-ChildItem $app -Recurse -File)) {
    'Delete "$INSTDIR\' + [IO.Path]::GetRelativePath($app,$item.FullName) + '"'
}
$commands += foreach ($dir in (Get-ChildItem $app -Recurse -Directory | Sort-Object FullName -Descending)) {
    'RMDir "$INSTDIR\' + [IO.Path]::GetRelativePath($app,$dir.FullName) + '"'
}
$commands | Set-Content -Encoding utf8BOM dist/remove-winui.nsh
& $compiler /V2 /INPUTCHARSET UTF8 "/DVERSION=$version" packaging\winui.nsi
if ($LASTEXITCODE) { throw "NSIS returned $LASTEXITCODE" }
$setup = "TickDock-WinUI-$version-x64-Setup.exe"
(Get-FileHash "dist\$setup").Hash.ToLower() + "  $setup" | Set-Content -Encoding ascii dist/SHA256SUMS
if ($env:GITHUB_ACTIONS -ne 'true') { return }

function Invoke-Verified([string]$exe,[string]$arg) {
    $p = Start-Process $exe -WorkingDirectory $pwd.Path -ArgumentList $arg -PassThru
    if (!$p.WaitForExit(90000) -or $p.ExitCode -ne 0) { throw "$exe failed with $($p.ExitCode)" }
}
$folder = "$env:LOCALAPPDATA\Programs\TickDock.WinUI"
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'TickDock WinUI.lnk'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\TickDock.WinUI'
Invoke-Verified "dist\$setup" '/S'
if (!(Test-Path $link) -or (Get-ItemProperty $key).DisplayVersion -ne $version) { throw 'Missing WinUI registration' }
if ((Get-FileHash "$folder\TickDock.exe").Hash -ne (Get-FileHash "$app\TickDock.exe").Hash) { throw 'Binary mismatch' }
Invoke-Verified "$folder\TickDock.exe" '--test'
Invoke-Verified "$folder\Uninstall.exe" '/S'
$deadline = (Get-Date).AddSeconds(20)
while (((Test-Path $folder) -or (Test-Path $link) -or (Test-Path $key)) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 250
}
foreach ($path in @($folder,$link,$key)) {
    if (Test-Path $path) { throw "Uninstall left $path" }
}
