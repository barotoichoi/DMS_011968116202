
$ErrorActionPreference = "Stop"

# MySQL configuration
$MySQLDump = "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysqldump.exe"
$Database = "uni"
$Username = "root"
$HostName = "localhost"
$Port = 3306

# Backup configuration
$BackupDirectory = "C:\MySQL_Backup"
$Timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$BackupFile = Join-Path $BackupDirectory "uni_full_$Timestamp.sql"

# Log configuration
$LogDirectory = Join-Path $PSScriptRoot "..\logs"
$LogFile = Join-Path $LogDirectory "full_backup.log"
$ErrorFile = Join-Path $LogDirectory "backup_error.log"

New-Item -ItemType Directory -Force -Path $BackupDirectory | Out-Null
New-Item -ItemType Directory -Force -Path $LogDirectory | Out-Null

if (!(Test-Path $MySQLDump)) {
    throw "Cannot find mysqldump.exe"
}

$StartTime = Get-Date

Write-Host "Starting Full Backup..."
Write-Host "Database: $Database"
Write-Host "Backup file: $BackupFile"

$Arguments = @(
    "--user=$Username"
    "--host=$HostName"
    "--port=$Port"
    "--password"
    "--single-transaction"
    "--routines"
    "--triggers"
    "--events"
    "--hex-blob"
    "--default-character-set=utf8mb4"
    "--set-gtid-purged=OFF"
    "--result-file=$BackupFile"
    "--databases"
    $Database
)

& $MySQLDump @Arguments 2> $ErrorFile
$ExitCode = $LASTEXITCODE

if ($ExitCode -ne 0) {
    if (Test-Path $BackupFile) {
        Remove-Item $BackupFile -Force
    }
    throw "Full Backup failed. Exit code: $ExitCode. Check backup_error.log"
}

$EndTime = Get-Date
$Elapsed = ($EndTime - $StartTime).TotalSeconds

if (!(Test-Path $BackupFile)) {
    throw "Backup file was not created."
}

$File = Get-Item $BackupFile

if ($File.Length -eq 0) {
    throw "Backup file is empty."
}

$Hash = (Get-FileHash $BackupFile -Algorithm SHA256).Hash

$Result = @"
FULL BACKUP RESULT
Database: $Database
MySQL Version: 8.0.46
Backup File: $BackupFile
Backup Size: $($File.Length) bytes
Backup Time: $Elapsed seconds
SHA256: $Hash
Status: SUCCESS
Date: $EndTime
"@

$Result | Tee-Object -FilePath $LogFile -Append

Write-Host "Full Backup completed successfully."
