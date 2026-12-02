# Log function for debugging
function Write-Log {
    param($Message)
    $logFile = "C:\FBtemp\Logs\install.log"
    "$([DateTime]::Now): $Message" | Out-File -FilePath $logFile -Append
}

try {
    Write-Log "Starting service installation"
    
    # Install API Service
    $apiPath = Join-Path $env:ProgramFiles "SAP S4HANA TIMS\API\SAPS4HANA.TIMS.API.exe"
    New-Service -Name "SAPS4HANATIMS_API" `
                -DisplayName "SAP S/4HANA TIMS API" `
                -Description "Frontend Communication Service" `
                -BinaryPathName $apiPath `
                -StartupType Automatic
    Write-Log "API Service installed"

    # Install Main Service
    $servicePath = Join-Path $env:ProgramFiles "SAP S4HANA TIMS\Service\SAPS4HANA.TIMS.Service.exe"
    New-Service -Name "SAPS4HANATIMS_Service" `
                -DisplayName "SAP S/4HANA TIMS Service" `
                -Description "SAP Integration Service" `
                -BinaryPathName $servicePath `
                -StartupType Automatic
    Write-Log "Main Service installed"

    # Set Service Dependencies
    sc.exe config "SAPS4HANATIMS_API" depend= "SAPS4HANATIMS_Service"
    Write-Log "Service dependencies configured"
}
catch {
    Write-Log "Error during installation: $_"
    throw
}