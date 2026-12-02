try {
    Write-Log "Starting uninstallation cleanup"
    
    # Stop and remove services
    $services = @("SAPS4HANATIMS_Service", "SAPS4HANATIMS_API")
    foreach ($service in $services) {
        if (Get-Service $service -ErrorAction SilentlyContinue) {
            Stop-Service $service -Force
            sc.exe delete $service
            Write-Log "Removed service: $service"
        }
    }
    
    # Remove scheduled task
    Unregister-ScheduledTask -TaskName "Launch TIMS Frontend" -Confirm:$false
    Write-Log "Removed startup task"
    
    # Note: We don't delete FBtemp directory to preserve data
    Write-Log "Uninstallation cleanup completed"
}
catch {
    Write-Log "Error during uninstallation: $_"
    throw
}