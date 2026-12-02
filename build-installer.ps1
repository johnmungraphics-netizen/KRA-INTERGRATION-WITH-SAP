# build-installer.ps1
$ErrorActionPreference = "Stop"

# Set paths
$solutionDir = $PSScriptRoot
$setupDir = Join-Path $solutionDir "SAPS4HANA.TIMS.Setup"
$publishDir = Join-Path $setupDir "Published"

Write-Host "Building SAPS4HANA TIMS Installer..." -ForegroundColor Green

# Clean and create directories
Write-Host "Cleaning previous builds..." -ForegroundColor Yellow
if (Test-Path $publishDir) {
    Remove-Item $publishDir -Recurse -Force
}

Write-Host "Creating directory structure..." -ForegroundColor Yellow
New-Item -ItemType Directory -Force -Path @(
    "$publishDir\API",
    "$publishDir\Service",
    "$publishDir\Web",
    "$setupDir\Resources\Config"
) | Out-Null

# Build and publish API
Write-Host "Building API project..." -ForegroundColor Yellow
Push-Location (Join-Path $solutionDir "SAPS4HANA.TIMS.API")
dotnet publish -c Release -r win-x64 --self-contained true -o $publishDir\API
if ($LASTEXITCODE -ne 0) { throw "API build failed" }
Pop-Location

# Build and publish Service
Write-Host "Building Service project..." -ForegroundColor Yellow
Push-Location (Join-Path $solutionDir "SAPS4HANA.TIMS.Service")
dotnet publish -c Release -r win-x64 --self-contained true -o $publishDir\Service
if ($LASTEXITCODE -ne 0) { throw "Service build failed" }
Pop-Location

# Build frontend
Write-Host "Building Frontend..." -ForegroundColor Yellow
Push-Location (Join-Path $solutionDir "frontend")
npm install
if ($LASTEXITCODE -ne 0) { throw "npm install failed" }
npm run build
if ($LASTEXITCODE -ne 0) { throw "Frontend build failed" }
Copy-Item "dist\*" -Destination $publishDir\Web -Recurse
Pop-Location

# Copy configuration files
Write-Host "Copying configuration files..." -ForegroundColor Yellow
Copy-Item (Join-Path $solutionDir "SAPS4HANA.TIMS.API\appsettings.json") -Destination "$setupDir\Resources\Config\API.appsettings.json"
Copy-Item (Join-Path $solutionDir "SAPS4HANA.TIMS.Service\appsettings.json") -Destination "$setupDir\Resources\Config\Service.appsettings.json"

# Build installer
Write-Host "Building WiX installer..." -ForegroundColor Yellow
Push-Location $setupDir
& "candle.exe" Product.wxs -ext WixUtilExtension
if ($LASTEXITCODE -ne 0) { throw "WiX candle failed" }
& "light.exe" Product.wixobj -ext WixUtilExtension -out "bin\Release\SAPS4HANA.TIMS.Setup.msi"
if ($LASTEXITCODE -ne 0) { throw "WiX light failed" }
Pop-Location

Write-Host "Build completed successfully!" -ForegroundColor Green
Write-Host "Installer location: $setupDir\bin\Release\SAPS4HANA.TIMS.Setup.msi" -ForegroundColor Cyan