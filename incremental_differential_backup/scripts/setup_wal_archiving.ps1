<#
.SYNOPSIS
    Configures PostgreSQL 16.15 WAL archiving on Windows for Member 3.
.DESCRIPTION
    1. Backs up C:\Program Files\PostgreSQL\16\data\postgresql.conf to logs\.
    2. Grants write permissions on wal_archive\ to NT AUTHORITY\NetworkService.
    3. Ensures wal_level = replica, archive_mode = on, and archive_command copies
       completed WAL segments to incremental_differential_backup\wal_archive\.
    4. Restarts service postgresql-x64-16 if running elevated (or reloads if
       archive_mode is already active).
#>

[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "_common.ps1")
Initialize-PgEnvironment

$confPath = Join-Path $Script:PgDataDir "postgresql.conf"
if (-not (Test-Path $confPath)) {
    throw "postgresql.conf not found at: $confPath"
}

$timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$backupConf = Join-Path $Script:LogsDir "postgresql.conf.bak_$timestamp"
Copy-Item -Path $confPath -Destination $backupConf -Force
Write-Host "[OK] Backed up postgresql.conf to: $backupConf" -ForegroundColor Green

# Grant write permission to PostgreSQL service account (NT AUTHORITY\NetworkService)
Write-Host "[INFO] Checking/granting permissions on $($Script:WalArchiveDir) for NT AUTHORITY\NetworkService..."
$prevErr = $ErrorActionPreference
$ErrorActionPreference = "Continue"
$icaclsOut = & icacls $Script:WalArchiveDir /grant "NT AUTHORITY\NetworkService:(OI)(CI)M" 2>&1
$icaclsCode = $LASTEXITCODE
$ErrorActionPreference = $prevErr
if ($icaclsCode -ne 0) {
    throw "Failed to set ACL on $($Script:WalArchiveDir):`n$($icaclsOut -join "`n")"
}
Write-Host "[OK] Write permissions verified for NT AUTHORITY\NetworkService." -ForegroundColor Green

$escapedArchiveDir = ($Script:WalArchiveDir -replace '\\', '\\')
$targetArchiveCommand = "'copy /B /Y `"%p`" `"$escapedArchiveDir\\%f`" >NUL'"

function Set-PgConfParameter {
    param(
        [string[]]$Lines,
        [string]$ParamName,
        [string]$ParamValue
    )

    $pattern = "^\s*#?\s*$([regex]::Escape($ParamName))\s*="
    $updated = $false
    $result = New-Object System.Collections.Generic.List[string]

    foreach ($line in $Lines) {
        if (-not $updated -and $line -match $pattern) {
            $result.Add("$ParamName = $ParamValue`t# configured by Member 3")
            $updated = $true
        }
        else {
            $result.Add($line)
        }
    }

    if (-not $updated) {
        $result.Add("$ParamName = $ParamValue`t# configured by Member 3")
    }

    return $result.ToArray()
}

$confLines = Get-Content -Path $confPath -Encoding UTF8
$confLines = Set-PgConfParameter -Lines $confLines -ParamName "wal_level" -ParamValue "replica"
$confLines = Set-PgConfParameter -Lines $confLines -ParamName "archive_mode" -ParamValue "on"
$confLines = Set-PgConfParameter -Lines $confLines -ParamName "archive_command" -ParamValue $targetArchiveCommand

# Write without UTF-8 BOM so PostgreSQL config parser reads cleanly
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($confPath, $confLines, $utf8NoBom)
Write-Host "[OK] Updated postgresql.conf:" -ForegroundColor Green
Write-Host "     wal_level       = replica"
Write-Host "     archive_mode    = on"
Write-Host "     archive_command = $targetArchiveCommand"

$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if ($isAdmin) {
    Write-Host "[INFO] Running as Administrator. Restarting service $($Script:PgServiceName)..."
    Restart-Service -Name $Script:PgServiceName -Force
    $svc = Get-Service -Name $Script:PgServiceName
    $svc.WaitForStatus("Running", [TimeSpan]::FromSeconds(30))
    Write-Host "[OK] Service $($Script:PgServiceName) restarted and Running." -ForegroundColor Green
}
else {
    Write-Host ""
    Write-Warning "Current PowerShell session is NOT elevated (Administrator)."
    Write-Host "If archive_mode was previously OFF, restart the service from an elevated PowerShell (Run as Administrator):" -ForegroundColor Yellow
    Write-Host "    Restart-Service -Name $($Script:PgServiceName) -Force" -ForegroundColor Cyan
    Write-Host "If archive_mode was ALREADY ON (only archive_command changed), reloading config via SQL is sufficient:" -ForegroundColor Yellow
    Write-Host "    SELECT pg_reload_conf();" -ForegroundColor Cyan
}
