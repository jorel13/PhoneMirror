<#
Step 1 spike: can this PC find, pair with and reconnect to the phone over Wi-Fi?

  .\Test-Connection.ps1 Status    What adb can see right now
  .\Test-Connection.ps1 Pair      Find the phone's pairing screen, then ask for its 6-digit code
  .\Test-Connection.ps1 Connect   Find the paired phone, connect, and time it
  .\Test-Connection.ps1 Mirror    Connect, then open the scrcpy window

Every wait is limited by -TimeoutSec. Results go to spike\logs (not committed).
#>
[CmdletBinding()]
param(
    [ValidateSet('Status', 'Pair', 'Connect', 'Mirror')]
    [string]$Action = 'Status',
    [ValidateRange(1, 300)]
    [int]$TimeoutSec = 45
)

$ErrorActionPreference = 'Stop'

$packages = Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages'
$scrcpy = Get-ChildItem $packages -Filter 'Genymobile.scrcpy*' -ErrorAction SilentlyContinue |
    Get-ChildItem -Recurse -Filter 'scrcpy.exe' | Select-Object -First 1 -ExpandProperty FullName
if (-not $scrcpy) { throw 'scrcpy is not installed. Run: winget install --id Genymobile.scrcpy --exact' }
$adb = Join-Path (Split-Path $scrcpy) 'adb.exe'

$logDir = Join-Path $PSScriptRoot 'logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
$log = Join-Path $logDir 'connection.log'

function Write-Result([string]$Text) {
    Write-Host $Text
    Add-Content -Path $log -Value "$(Get-Date -Format s)  $Action  $Text"
}

# Lines look like: <name> <type> <ip>:<port>
function Get-Service([string]$Type) {
    & $adb mdns services | ForEach-Object {
        if ($_ -match '^(?<name>.+?)\s+(?<type>_adb[\w-]*\._tcp)\.?\s+(?<address>\S+:\d+)\s*$' -and $Matches.type -eq $Type) {
            [pscustomobject]@{ Name = $Matches.name.Trim(); Address = $Matches.address }
        }
    }
}

function Wait-Service([string]$Type) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ($timer.Elapsed.TotalSeconds -lt $TimeoutSec) {
        $found = @(Get-Service $Type)
        if ($found.Count -gt 0) {
            Write-Result ('Found {0} phone(s) after {1:n1}s' -f $found.Count, $timer.Elapsed.TotalSeconds)
            return $found
        }
        Start-Sleep -Milliseconds 500
    }
    Write-Result "No phone advertising $Type within ${TimeoutSec}s"
    return @()
}

function Select-One($Services) {
    $list = @($Services)
    if ($list.Count -le 1) { return $list | Select-Object -First 1 }
    for ($i = 0; $i -lt $list.Count; $i++) { Write-Host "  $($i + 1). $($list[$i].Name)  $($list[$i].Address)" }
    $pick = 0
    while ($pick -lt 1 -or $pick -gt $list.Count) { [void][int]::TryParse((Read-Host 'Which phone?'), [ref]$pick) }
    return $list[$pick - 1]
}

# adb may connect to a paired phone by itself, under its service name instead of its address.
function Get-ReadySerial($Service) {
    foreach ($line in & $adb devices) {
        if ($line -match '^(?<serial>.+?)\s+device$') {
            $serial = $Matches.serial
            if ($serial -eq $Service.Address -or $serial.StartsWith($Service.Name)) { return $serial }
        }
    }
}

function Connect-Phone {
    Write-Host 'Looking for the phone. Wireless debugging must be on.'
    $service = Select-One (Wait-Service '_adb-tls-connect._tcp')
    if (-not $service) {
        Write-Host 'Check: Wireless debugging is on, and the phone is on the same network as this PC.'
        return
    }
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $serial = Get-ReadySerial $service
    if ($serial) {
        Write-Result 'Already connected: adb did it automatically'
        return $serial
    }
    $reply = (& $adb connect $service.Address) -join ' '
    while ($timer.Elapsed.TotalSeconds -lt 15) {
        $serial = Get-ReadySerial $service
        if ($serial) {
            Write-Result ('Connected in {0:n1}s' -f $timer.Elapsed.TotalSeconds)
            return $serial
        }
        Start-Sleep -Milliseconds 300
    }
    Write-Result "Found the phone but could not connect: $reply"
    Write-Host 'If this PC has never been paired with the phone, run the Pair action first.'
}

switch ($Action) {
    'Status' {
        & $adb version
        & $adb mdns check
        & $adb mdns services
        & $adb devices -l
    }
    'Pair' {
        Write-Host 'On the phone: Developer options > Wireless debugging > Pair device with pairing code.'
        Write-Host 'Leave that screen open.'
        $service = Select-One (Wait-Service '_adb-tls-pairing._tcp')
        if (-not $service) { exit 1 }
        & $adb pair $service.Address   # adb asks for the code itself, so it is never stored or logged
        if ($LASTEXITCODE -ne 0) { Write-Result 'Pairing failed'; exit 1 }
        Write-Result 'Pairing finished'
    }
    'Connect' {
        if (-not (Connect-Phone)) { exit 1 }
    }
    'Mirror' {
        $serial = Connect-Phone
        if (-not $serial) { exit 1 }
        & $scrcpy "--serial=$serial" --turn-screen-off --no-audio --keyboard=uhid
        Write-Result "scrcpy closed with exit code $LASTEXITCODE"
    }
}
