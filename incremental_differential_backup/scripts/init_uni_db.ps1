<#
.SYNOPSIS
    Creates database 'uni' and imports Member 1's sample dataset (01_setup.sql).
.DESCRIPTION
    Leaves existing 'postgres' database untouched. Creates 'uni' using template0
    (UTF8) if it does not exist, executes PostgreSQL\01_setup.sql, and verifies
    integrity using PostgreSQL\02_check.sql (asserting passed = t).
#>

[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "_common.ps1")
Initialize-PgEnvironment
Initialize-PgAuth

$repoRoot = Split-Path -Parent $Script:Member3Root
$setupSql = Join-Path $repoRoot "PostgreSQL\01_setup.sql"
$checkSql = Join-Path $repoRoot "PostgreSQL\02_check.sql"

if (-not (Test-Path $setupSql)) { throw "Missing Member 1 setup script: $setupSql" }
if (-not (Test-Path $checkSql)) { throw "Missing Member 1 check script: $checkSql" }

$dbExists = (Invoke-PsqlQuery -Sql "SELECT count(*) FROM pg_database WHERE datname = '$($Script:PgDb)';" -Database "postgres" | Select-Object -First 1).Trim()

if ([int]$dbExists -eq 0) {
    Write-Host "[INFO] Creating database '$($Script:PgDb)' (UTF8, template0)..." -ForegroundColor Cyan
    $null = Invoke-PsqlQuery -Sql "CREATE DATABASE $($Script:PgDb) ENCODING 'UTF8' TEMPLATE template0;" -Database "postgres"
    Write-Host "[INFO] Importing Member 1 schema & 1,000,000 sample rows from 01_setup.sql..." -ForegroundColor Cyan
    $logFile = Join-Path $Script:LogsDir ("init_uni_" + (Get-Date -Format "yyyyMMdd_HHmmss") + ".log")
    $null = Invoke-PsqlFile -FilePath $setupSql -Database $Script:PgDb -LogFile $logFile
    Write-Host "[OK] Imported 01_setup.sql into '$($Script:PgDb)'." -ForegroundColor Green
}
else {
    Write-Host "[INFO] Database '$($Script:PgDb)' already exists. Skipping 01_setup.sql import." -ForegroundColor Yellow
}

Write-Host "[INFO] Verifying dataset integrity with PostgreSQL\02_check.sql..." -ForegroundColor Cyan
$checkLines = Invoke-PgExecutable -ToolName "psql.exe" -Arguments @(
    "-U", $Script:PgUser, "-h", $Script:PgHost, "-p", $Script:PgPort.ToString(),
    "-d", $Script:PgDb, "-X", "-A", "-t", "-F", "|", "-v", "ON_ERROR_STOP=1", "-f", $checkSql
)
$resultRow = ($checkLines | Where-Object { $_ -match '\|' } | Select-Object -First 1)
Write-Host "02_check.sql output: $resultRow"
if (-not $resultRow -or -not $resultRow.EndsWith("|t")) {
    throw "Verification via 02_check.sql did not return passed=t! Output: $resultRow"
}

$counts = Get-TableCounts -Database $Script:PgDb
Write-Host "[PASS] Database '$($Script:PgDb)' ready: departments=$($counts.departments), courses=$($counts.courses), students=$($counts.students), enrollments=$($counts.enrollments), grades=$($counts.grades), total=$($counts.total_rows)." -ForegroundColor Green
