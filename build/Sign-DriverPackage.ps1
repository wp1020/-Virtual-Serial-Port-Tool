param(
    [string]$DriverPackageDirectory = "driver\x64\Debug\VspDriver",
    [string]$DriverBinaryPath = "driver\x64\Debug\VspDriver.sys",
    [string]$PrimaryPublishDirectory = "tools\vspgui\publish\win-x64-self\driver",
    [string]$SecondaryPublishDirectory = "tools\vspgui\publish\win-x64-self-20260716\driver",
    [string]$CertificateSubject = "CN=VspDriver Test Certificate",
    [string]$CertificateFileName = "VspDriverTest.cer"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Resolve-ExistingPath {
    param([string]$PathValue)

    $resolved = Resolve-Path -LiteralPath $PathValue -ErrorAction Stop
    return $resolved.Path
}

function Ensure-Directory {
    param([string]$PathValue)

    if (-not (Test-Path -LiteralPath $PathValue)) {
        New-Item -ItemType Directory -Path $PathValue | Out-Null
    }
}

function Get-LatestSignTool {
    $tool = Get-ChildItem -LiteralPath "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" |
        Sort-Object FullName -Descending |
        Select-Object -First 1

    if ($null -eq $tool) {
        throw "signtool.exe was not found under Windows Kits."
    }

    return $tool.FullName
}

function Get-OrCreateCodeSigningCertificate {
    param([string]$Subject)

    $existing = Get-ChildItem -Path Cert:\CurrentUser\My |
        Where-Object { $_.Subject -eq $Subject } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if ($null -ne $existing) {
        return $existing
    }

    return New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject $Subject `
        -CertStoreLocation "Cert:\CurrentUser\My" `
        -HashAlgorithm "SHA256" `
        -KeyAlgorithm "RSA" `
        -KeyLength 2048 `
        -KeyExportPolicy Exportable `
        -NotAfter (Get-Date).AddYears(5)
}

function Invoke-SignTool {
    param(
        [string]$SignToolPath,
        [string]$Thumbprint,
        [string]$FilePath
    )

    & $SignToolPath sign /v /fd SHA256 /sha1 $Thumbprint $FilePath
    if ($LASTEXITCODE -ne 0) {
        throw "signtool failed for $FilePath with exit code $LASTEXITCODE."
    }
}

function Copy-Artifact {
    param(
        [string]$SourcePath,
        [string]$DestinationDirectory
    )

    Ensure-Directory -PathValue $DestinationDirectory
    Copy-Item -LiteralPath $SourcePath -Destination (Join-Path $DestinationDirectory (Split-Path $SourcePath -Leaf)) -Force
}

$driverPackageDirectoryPath = Resolve-ExistingPath $DriverPackageDirectory
$driverBinaryFullPath = Resolve-ExistingPath $DriverBinaryPath
$catalogPath = Join-Path $driverPackageDirectoryPath "vspdriver.cat"
$infPath = Join-Path $driverPackageDirectoryPath "vsp.inf"

if (-not (Test-Path -LiteralPath $catalogPath)) {
    throw "Catalog file was not found: $catalogPath"
}

if (-not (Test-Path -LiteralPath $infPath)) {
    throw "INF file was not found: $infPath"
}

$signToolPath = Get-LatestSignTool
$certificate = Get-OrCreateCodeSigningCertificate -Subject $CertificateSubject
$certificateExportPath = Join-Path $driverPackageDirectoryPath $CertificateFileName

Export-Certificate -Cert $certificate -FilePath $certificateExportPath -Force | Out-Null

Invoke-SignTool -SignToolPath $signToolPath -Thumbprint $certificate.Thumbprint -FilePath $driverBinaryFullPath
Invoke-SignTool -SignToolPath $signToolPath -Thumbprint $certificate.Thumbprint -FilePath $catalogPath

$verification = Get-AuthenticodeSignature -LiteralPath $driverBinaryFullPath
$acceptableStatuses = @("Valid", "UnknownError", "NotTrusted")
if ($acceptableStatuses -notcontains $verification.Status.ToString()) {
    throw "Driver signature verification failed. Status: $($verification.Status)"
}

foreach ($publishDirectory in @($PrimaryPublishDirectory, $SecondaryPublishDirectory)) {
    if ([string]::IsNullOrWhiteSpace($publishDirectory)) {
        continue
    }

    $publishDirectoryPath = Join-Path (Get-Location) $publishDirectory
    Copy-Artifact -SourcePath $driverBinaryFullPath -DestinationDirectory $publishDirectoryPath
    Copy-Artifact -SourcePath $catalogPath -DestinationDirectory $publishDirectoryPath
    Copy-Artifact -SourcePath $infPath -DestinationDirectory $publishDirectoryPath
    Copy-Artifact -SourcePath $certificateExportPath -DestinationDirectory $publishDirectoryPath
}

Write-Host "Signed driver binary: $driverBinaryFullPath"
Write-Host "Signed catalog: $catalogPath"
Write-Host "Exported certificate: $certificateExportPath"
