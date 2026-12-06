param(
    [int]$Port = 8080
)

$ErrorActionPreference = 'Stop'
$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ServerCsPath = Join-Path $RootDir 'src\Server.cs'
$Source = Get-Content -Path $ServerCsPath -Raw -Encoding UTF8

Add-Type -TypeDefinition $Source -ReferencedAssemblies @(
    'System.Web.Extensions',
    'System.Xml',
    'System.Core'
)

$app = New-Object TechPulseLK.HttpServerApp($RootDir)
Write-Host ""
Write-Host "=====================================================" -ForegroundColor Cyan
Write-Host "  TechPulse LK - Sri Lanka & Global Tech Hub" -ForegroundColor Green
Write-Host "  URL: http://localhost:$Port/" -ForegroundColor Yellow
Write-Host "  Default Admin: admin@techpulselk.dev / Admin@TechLK2026" -ForegroundColor Gray
Write-Host "  Press Ctrl+C to stop server." -ForegroundColor DarkGray
Write-Host "=====================================================" -ForegroundColor Cyan
Write-Host ""

try {
    $app.Start($Port)
}
finally {
    $app.Stop()
}
