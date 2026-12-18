<#
.SYNOPSIS
    Verifies PostgreSQL 16.15 WAL archiving into incremental_differential_backup\wal_archive\.
.DESCRIPTION
    Checks wal_level, archive_mode, archive_command, executes SELECT pg_switch_wal(),
    waits for the switched WAL segment to land in wal_archive\, and validates
    pg_stat_archiver (archived_count increased, failed_count = 0).
#>

[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "_common.ps1")
Initialize-PgEnvironment
Initialize-PgAuth

Write-Host "=== 1. Active PostgreSQL WAL Archiving Parameters ===" -ForegroundColor Cyan
$walLevel      = (Invoke-PsqlQuery -Sql "SHOW wal_level;" -Database "postgres" | Select-Object -First 1).Trim()
$archiveMode   = (Invoke-PsqlQuery -Sql "SHOW archive_mode;" -Database "postgres" | Select-Object -First 1).Trim()
$archiveCmd    = (Invoke-PsqlQuery -Sql "SHOW archive_command;" -Database "postgres" | Select-Object -First 1).Trim()

Write-Host "wal_level       : $walLevel"
Write-Host "archive_mode    : $archiveMode"
Write-Host "archive_command : $archiveCmd"

if ($walLevel -notin @("replica", "logical")) {
    throw "wal_level must be 'replica' or 'logical' (found '$walLevel'). Restart PostgreSQL as Admin after running setup_wal_archiving.ps1."
}
if ($archiveMode -notin @("on", "always")) {
    throw "archive_mode is '$archiveMode'. Restart PostgreSQL service '$($Script:PgServiceName)' as Administrator so archive_mode = on takes effect."
}
if ($archiveCmd -notlike "*incremental_differential_backup*wal_archive*") {
    Write-Warning "archive_command does not appear to target incremental_differential_backup\wal_archive\. Consider running setup_wal_archiving.ps1 and reloading/restarting."
}

$statBefore = Invoke-PsqlQuery -Sql "SELECT archived_count, failed_count, coalesce(last_archived_wal,''), coalesce(last_failed_wal,'') FROM pg_stat_archiver;" -Database "postgres" | Select-Object -First 1
$bParts = $statBefore -split '\|'
$archivedBefore = [int64]$bParts[0]
$failedBefore   = [int64]$bParts[1]
Write-Host "pg_stat_archiver before switch -> archived_count=$archivedBefore, failed_count=$failedBefore, last_archived_wal=$($bParts[2])"

Write-Host ""
Write-Host "=== 2. Switching WAL Segment & Checking Archival ===" -ForegroundColor Cyan
$null = Invoke-PsqlQuery -Sql "CHECKPOINT;" -Database "postgres"
$walBefore = (Invoke-PsqlQuery -Sql "SELECT pg_walfile_name(pg_current_wal_lsn());" -Database "postgres" | Select-Object -First 1).Trim()
$switchLsn = (Invoke-PsqlQuery -Sql "SELECT pg_switch_wal();" -Database "postgres" | Select-Object -First 1).Trim()
Write-Host "Current WAL before switch : $walBefore"
Write-Host "pg_switch_wal() returned  : $switchLsn"

$expectedFile = Join-Path $Script:WalArchiveDir $walBefore
$deadline = (Get-Date).AddSeconds(20)
$archivedOk = $false

while ((Get-Date) -lt $deadline) {
    if (Test-Path $expectedFile) {
        $statNow = Invoke-PsqlQuery -Sql "SELECT archived_count, failed_count, coalesce(last_archived_wal,''), coalesce(last_failed_wal,'') FROM pg_stat_archiver;" -Database "postgres" | Select-Object -First 1
        $nParts = $statNow -split '\|'
        if ([int64]$nParts[0] -gt $archivedBefore) {
            $archivedOk = $true
            break
        }
    }
    Start-Sleep -Milliseconds 500
}

$statAfter = Invoke-PsqlQuery -Sql "SELECT archived_count, failed_count, coalesce(last_archived_wal,''), coalesce(last_failed_wal,'') FROM pg_stat_archiver;" -Database "postgres" | Select-Object -First 1
$aParts = $statAfter -split '\|'
$archivedAfter = [int64]$aParts[0]
$failedAfter   = [int64]$aParts[1]

Write-Host ""
Write-Host "=== 3. Verification Result ===" -ForegroundColor Cyan
Write-Host "archived_count : $archivedAfter (before: $archivedBefore)"
Write-Host "failed_count   : $failedAfter (before: $failedBefore)"
Write-Host "last_archived  : $($aParts[2])"
Write-Host "last_failed    : $($aParts[3])"
Write-Host "Archived file  : $expectedFile (Exists=$(Test-Path $expectedFile))"

if (-not $archivedOk -or $failedAfter -gt $failedBefore) {
    throw "WAL archiving verification FAILED. Check permissions on $($Script:WalArchiveDir) and PostgreSQL logs."
}

Write-Host "[PASS] WAL archiving verified successfully (failed_count unchanged, segment archived)." -ForegroundColor Green
