<#
.SYNOPSIS
    Member 2: Performs a Custom-format Full Backup of the PostgreSQL 'uni' database and verifies the archive.
.DESCRIPTION
    Executes pg_dump (-F c) to create a milestone Full Backup, records execution time and file size,
    and verifies archive readability with pg_restore -l.
#>

[CmdletBinding()]
param(
    [string]$DbName = "uni",
    [string]$PgHost = "localhost",
    [int]$Port = 5432,
    [string]$PgUser = "postgres",
    [string]$PgBinDir = "C:\Program Files\PostgreSQL\19\bin",
    [string]$OutputDir = "C:\DB_Backup",
    [string]$BackupFileName = ""
)

$ErrorActionPreference = "Stop"

$pgDump = Join-Path $PgBinDir "pg_dump.exe"
$pgRestore = Join-Path $PgBinDir "pg_restore.exe"

if (-not (Test-Path $pgDump)) {
    throw "pg_dump.exe not found at: $pgDump"
}
if (-not (Test-Path $pgRestore)) {
    throw "pg_restore.exe not found at: $pgRestore"
}

if ([string]::IsNullOrWhiteSpace($BackupFileName)) {
    $dateStamp = Get-Date -Format "yyyyMMdd"
    $BackupFileName = "${DbName}_full_${dateStamp}.backup"
}

if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
}

$backupPath = Join-Path $OutputDir $BackupFileName

if ([string]::IsNullOrEmpty($env:PGPASSWORD)) {
    $securePwd = Read-Host -Prompt "Enter PostgreSQL password for user '$PgUser'" -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePwd)
    try {
        $env:PGPASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringAuto($bstr)
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }
}

Write-Host "Starting Full Backup of '$DbName' to '$backupPath'..." -ForegroundColor Cyan

$elapsed = Measure-Command {
    & $pgDump `
        -U $PgUser `
        -h $PgHost `
        -p $Port `
        -F c `
        -v `
        -f $backupPath `
        $DbName

    $script:dumpExitCode = $LASTEXITCODE
}

if ($script:dumpExitCode -ne 0) {
    throw "pg_dump failed with exit code $script:dumpExitCode"
}

$fileInfo = Get-Item $backupPath
$sizeMB = [math]::Round(($fileInfo.Length / 1MB), 2)

Write-Host "================================" -ForegroundColor Green
Write-Host "FULL BACKUP RESULT" -ForegroundColor Green
Write-Host "================================" -ForegroundColor Green
Write-Host "Backup file      : $($fileInfo.FullName)"
Write-Host "Backup exit code : $script:dumpExitCode"
Write-Host ("Backup time      : {0:N3} seconds" -f $elapsed.TotalSeconds)
Write-Host ("Backup size      : {0:N0} bytes ({1:N2} MB)" -f $fileInfo.Length, $sizeMB)

Write-Host "`nVerifying archive TOC with pg_restore -l..." -ForegroundColor Cyan
$toc = & $pgRestore -l $backupPath
$verifyExitCode = $LASTEXITCODE
if ($verifyExitCode -ne 0) {
    throw "pg_restore -l failed with exit code $verifyExitCode"
}

$tocCount = ($toc | Where-Object { $_ -and -not $_.StartsWith(";") }).Count
Write-Host "Archive verified successfully ($tocCount TOC entries)." -ForegroundColor Green
