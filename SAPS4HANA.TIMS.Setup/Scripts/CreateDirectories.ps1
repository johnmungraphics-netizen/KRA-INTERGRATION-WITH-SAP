try {
    $dirs = @(
        "C:\FBtemp\DB",
        "C:\FBtemp\QRCodes",
        "C:\FBtemp\Ticket",
        "C:\FBtemp\Ticket\Sent",
        "C:\FBtemp\Ticket\Fail",
        "C:\FBtemp\Logs"
    )

    foreach ($dir in $dirs) {
        if (!(Test-Path $dir)) {
            New-Item -ItemType Directory -Path $dir -Force
            
            # Set permissions
            $acl = Get-Acl $dir
            $rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
                "Users",
                "FullControl",
                "ContainerInherit,ObjectInherit",
                "None",
                "Allow"
            )
            $acl.AddAccessRule($rule)
            Set-Acl $dir $acl
            
            Write-Log "Created directory with permissions: $dir"
        }
    }
}
catch {
    Write-Log "Error creating directories: $_"
    throw
}