param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Output = "artifacts\publish\Dowloader",
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"

$workspace = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $workspace

if (-not (Test-Path ".dotnet-home")) {
    New-Item -ItemType Directory -Force -Path ".dotnet-home" | Out-Null
}

if (-not (Test-Path ".nuget-appdata")) {
    New-Item -ItemType Directory -Force -Path ".nuget-appdata" | Out-Null
}

if (-not (Test-Path ".nuget-localappdata")) {
    New-Item -ItemType Directory -Force -Path ".nuget-localappdata" | Out-Null
}

if (-not (Test-Path ".nuget-packages")) {
    New-Item -ItemType Directory -Force -Path ".nuget-packages" | Out-Null
}

$env:DOTNET_CLI_HOME = (Resolve-Path ".dotnet-home").Path
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:APPDATA = (Resolve-Path ".nuget-appdata").Path
$env:LOCALAPPDATA = (Resolve-Path ".nuget-localappdata").Path
$env:NUGET_PACKAGES = (Resolve-Path ".nuget-packages").Path

function Invoke-Checked {
    param([scriptblock]$Command)

    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "Command failed with exit code $LASTEXITCODE"
    }
}

Invoke-Checked { dotnet build "Dowloader.App.csproj" --configuration $Configuration --configfile "NuGet.Config" }
Invoke-Checked { dotnet run --project "Tests\Dowloader.Tests.csproj" --configuration $Configuration --configfile "NuGet.Config" }

$publishArgs = @(
    "publish", "Dowloader.App.csproj",
    "--configuration", $Configuration,
    "--runtime", $Runtime,
    "--self-contained", $SelfContained.IsPresent.ToString().ToLowerInvariant(),
    "--configfile", "NuGet.Config",
    "-p:PublishSingleFile=false",
    "-p:PublishReadyToRun=false",
    "-o", $Output
)

Invoke-Checked { dotnet @publishArgs }

function Get-ProjectVersion {
    [xml]$project = Get-Content "Dowloader.App.csproj"
    $version = $project.Project.PropertyGroup.Version | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($version)) {
        return "0.0.0"
    }

    return $version
}

function Write-ReleaseMetadata {
    param(
        [string]$PublishFolder,
        [string]$ConfigurationName,
        [string]$RuntimeName,
        [bool]$IsSelfContained
    )

    $resolvedPublishFolder = (Resolve-Path $PublishFolder).Path
    $version = Get-ProjectVersion
    $createdAt = Get-Date -Format "o"
    $versionPath = Join-Path $resolvedPublishFolder "VERSION.txt"
    $manifestPath = Join-Path $resolvedPublishFolder "RELEASE-MANIFEST.txt"
    $checksumsPath = Join-Path $resolvedPublishFolder "SHA256SUMS.txt"

    Set-Content -Path $versionPath -Value $version -Encoding UTF8

    $files = Get-ChildItem -Path $resolvedPublishFolder -Recurse -File |
        Where-Object { $_.Name -notin @("SHA256SUMS.txt", "RELEASE-MANIFEST.txt") } |
        Sort-Object FullName

    $manifest = New-Object System.Collections.Generic.List[string]
    $manifest.Add("Dowloader release manifest")
    $manifest.Add("Version: $version")
    $manifest.Add("Created: $createdAt")
    $manifest.Add("Configuration: $ConfigurationName")
    $manifest.Add("Runtime: $RuntimeName")
    $manifest.Add("Self-contained: $IsSelfContained")
    $manifest.Add("Publish folder: $resolvedPublishFolder")
    $manifest.Add("")
    $manifest.Add("Files:")

    $checksums = New-Object System.Collections.Generic.List[string]
    foreach ($file in $files) {
        $relativePath = $file.FullName.Substring($resolvedPublishFolder.Length).TrimStart('\', '/')
        $hash = Get-FileHash -Algorithm SHA256 -Path $file.FullName
        $manifest.Add("- $relativePath ($($file.Length) bytes)")
        $checksums.Add("$($hash.Hash.ToLowerInvariant())  $relativePath")
    }

    Set-Content -Path $manifestPath -Value $manifest -Encoding UTF8
    Set-Content -Path $checksumsPath -Value $checksums -Encoding UTF8
}

Write-ReleaseMetadata -PublishFolder $Output -ConfigurationName $Configuration -RuntimeName $Runtime -IsSelfContained $SelfContained.IsPresent

Write-Host "Published Dowloader to $Output"
