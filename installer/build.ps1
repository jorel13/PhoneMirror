# Builds dist\PhoneMirror-Setup-<version>.exe. Needs the .NET SDK and Inno Setup 6.7
# (winget install --id JRSoftware.InnoSetup --exact).
param([string]$ScrcpyUrl)   # test builds only
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version
$app = "$root\dist\PhoneMirror-$version"

$iscc = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall' |
    ForEach-Object { Get-ItemProperty "$_\Inno Setup 6_is1" -ErrorAction Ignore } |
    ForEach-Object { Join-Path $_.InstallLocation 'ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 is not installed.' }

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
dotnet publish "$root\src\PhoneMirror.App" -c Release -r win-x64 --self-contained -p:DebugType=none -o $app
if ($LASTEXITCODE) { throw 'Publish failed.' }

# License files for what the installer contains. The runtime's come from the exact version that was published.
$runtime = (Get-Content "$app\PhoneMirror.runtimeconfig.json" | ConvertFrom-Json).runtimeOptions.includedFrameworks |
    Where-Object name -eq 'Microsoft.NETCore.App'
$packages = (dotnet nuget locals global-packages --list) -replace '^global-packages: ', ''
$pack = Join-Path $packages "microsoft.netcore.app.runtime.win-x64\$($runtime.version)"
Copy-Item "$pack\LICENSE.TXT" "$app\dotnet-LICENSE.txt"
Copy-Item "$pack\THIRD-PARTY-NOTICES.TXT" "$app\dotnet-THIRD-PARTY-NOTICES.txt"
Copy-Item "$PSScriptRoot\THIRD-PARTY-NOTICES.txt", "$PSScriptRoot\QRCoder-LICENSE.txt" $app
Copy-Item "$root\LICENSE" "$app\LICENSE.txt"

$options = @("/DAppVersion=$version", "/DSourceDir=$app")
if ($ScrcpyUrl) { $options += "/DScrcpyUrl=$ScrcpyUrl", "/FPhoneMirror-Setup-$version-test" }
& $iscc /Q @options "$PSScriptRoot\PhoneMirror.iss"
if ($LASTEXITCODE) { throw 'Installer build failed.' }
Get-ChildItem "$root\dist\PhoneMirror-Setup-$version*.exe" | Select-Object Name, Length
