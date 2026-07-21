$ErrorActionPreference = 'Stop'

$driverSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\..\driver\PortPair.c') -Raw
$mainWindowSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\vspgui\MainWindow.xaml.cs') -Raw

if ($driverSource -notmatch 'Pair->Enabled\s*=\s*FALSE;') {
    throw 'Driver startup default is not disabled.'
}

if ($mainWindowSource -match 'TryDisableForwardingOnStartup') {
    throw 'GUI still changes forwarding state automatically at startup.'
}

if ($mainWindowSource -notmatch 'MessageText\.Text\s*=\s*enabled\s*\?') {
    throw 'GUI does not set a dedicated enable protection message.'
}

if ($mainWindowSource -notmatch 'if\s*\(!status\.IsConnected\)\s*\{[\s\S]*?return;') {
    throw 'GUI does not stop the enable command when the driver is disconnected.'
}

Write-Output 'PASS: Manual forwarding defaults and disconnected enable guard.'
