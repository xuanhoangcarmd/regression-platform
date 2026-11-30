<#
.SYNOPSIS
  Publishes the Execution Agent as one self-contained RegressionAgent.exe with the server URL baked in.

.DESCRIPTION
  The URL is embedded in the exe and the Server URL field is hidden from users; they only enter their token.
  Bump <Version> in RegressionPlatform.Agent\RegressionPlatform.Agent.csproj before each release.

.EXAMPLE
  .\publish.ps1 -ServerUrl https://dev-service6.innova.com/regression-platform-api
#>
param(
    [Parameter(Mandatory = $true)]
    [string] $ServerUrl,

    # Where to put RegressionAgent.exe (default: .\dist next to this script).
    [string] $OutputDir = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'

$uri = $null
if (-not [Uri]::TryCreate($ServerUrl.Trim(), [UriKind]::Absolute, [ref] $uri) -or ($uri.Scheme -notin @('https', 'http'))) {
    throw "ServerUrl must be an absolute http(s) URL, e.g. https://<server>/regression-platform-api"
}
$url = $ServerUrl.Trim().TrimEnd('/')

$project = Join-Path $PSScriptRoot 'RegressionPlatform.Agent\RegressionPlatform.Agent.csproj'
dotnet publish $project -c Release "-p:AgentServerUrl=$url" "-p:PublishDir=$OutputDir\"
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)." }

$exe = Join-Path $OutputDir 'RegressionAgent.exe'
Write-Host ""
Write-Host "Published: $exe" -ForegroundColor Green
Write-Host "Server   : $url (baked in, hidden from users)"
