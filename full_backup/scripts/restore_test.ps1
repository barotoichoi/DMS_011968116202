$ErrorActionPreference = "Stop"

# MySQL configuration
$MySQL = "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe"
$Username = "root"
$HostName = "localhost"
$Port = 3306

# Restore configuration
$RestoreFile = "C:\MySQL_Backup\uni_restore_test.sql"
$TargetDatabase = "uni_restore_test"

# Log configuration
$LogDirectory = Join-Path $PSScriptRoot "..\logs"
$LogFile = Join-Path $LogDirectory "restore_test.log"
$ErrorFile = Join-Path $LogDirectory "restore_error.log"

New-Item -ItemType Directory -Force -Path $LogDirectory |
    Out-Null

if (!(Test-Path $MySQL)) {
    throw "Cannot find mysql.exe"
}

if (!(Test-Path $RestoreFile)) {
    throw "Cannot find restore SQL file."
}

Write-Host "Starting Restore..."
Write-Host "Target Database: $TargetDatabase"
Write-Host "Restore File: $RestoreFile"

$StartTime = Get-Date

$Command = "`"$MySQL`" --user=$Username --host=$HostName --port=$Port --password < `"$RestoreFile`""

cmd.exe /d /c $Command 2> $ErrorFile

$ExitCode = $LASTEXITCODE

if ($ExitCode -ne 0) {
    $Result = @"
RESTORE RESULT
Target Database: $TargetDatabase
Restore File: $RestoreFile
Exit Code: $ExitCode
Status: FAILED
Date: $(Get-Date)
"@

    $Result | Tee-Object -FilePath $LogFile -Append

    throw "Restore failed. Check restore_error.log"
}

$EndTime = Get-Date
$Elapsed = ($EndTime - $StartTime).TotalSeconds

$Result = @"
RESTORE RESULT
Target Database: $TargetDatabase
Restore File: $RestoreFile
Restore Time: $Elapsed seconds
Exit Code: $ExitCode
Status: SUCCESS
Date: $EndTime
"@

$Result | Tee-Object -FilePath $LogFile -Append

Write-Host "Restore completed successfully."