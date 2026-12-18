# Shared helper utilities for Member 3 (Incremental / Differential Backup) scripts.
# Compatible with Windows PowerShell 5.1 and PostgreSQL 16.15.

Set-StrictMode -Version Latest

$Script:PgBinDir      = "C:\Program Files\PostgreSQL\16\bin"
$Script:PgDataDir     = "C:\Program Files\PostgreSQL\16\data"
$Script:PgServiceName = "postgresql-x64-16"
$Script:PgHost        = "localhost"
$Script:PgPort        = 5432
$Script:PgUser        = "postgres"
$Script:PgDb          = "uni"

$Script:Member3Root   = Split-Path -Parent $PSScriptRoot
$Script:ScriptsDir    = $PSScriptRoot
$Script:BackupsDir    = Join-Path $Script:Member3Root "backups"
$Script:WalArchiveDir = Join-Path $Script:Member3Root "wal_archive"
$Script:LogsDir       = Join-Path $Script:Member3Root "logs"
$Script:MetricsDir    = Join-Path $Script:Member3Root "metrics"

function Initialize-PgEnvironment {
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    $env:PGCLIENTENCODING = "UTF8"

    foreach ($dir in @($Script:BackupsDir, $Script:WalArchiveDir, $Script:LogsDir, $Script:MetricsDir)) {
        if (-not (Test-Path $dir)) {
            New-Item -ItemType Directory -Path $dir -Force | Out-Null
        }
    }

    foreach ($tool in @("psql.exe", "pg_basebackup.exe", "pg_dump.exe", "pg_restore.exe", "pg_verifybackup.exe", "pg_ctl.exe", "pg_isready.exe")) {
        $toolPath = Join-Path $Script:PgBinDir $tool
        if (-not (Test-Path $toolPath)) {
            throw "Required PostgreSQL 16 tool not found: $toolPath"
        }
    }
}

function Initialize-PgAuth {
    if ([string]::IsNullOrEmpty($env:PGPASSWORD)) {
        $securePwd = Read-Host -Prompt "Enter PostgreSQL password for user '$($Script:PgUser)'" -AsSecureString
        $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePwd)
        try {
            $env:PGPASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringAuto($bstr)
        }
        finally {
            [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
        }
    }
    if ([string]::IsNullOrEmpty($env:PGPASSWORD)) {
        throw "PGPASSWORD cannot be empty."
    }
}

function Invoke-PgExecutable {
    param(
        [Parameter(Mandatory = $true)][string]$ToolName,
        [Parameter(Mandatory = $true)][string[]]$Arguments,
        [string]$LogFile = ""
    )

    $exePath = Join-Path $Script:PgBinDir $ToolName
    $prevErrorAction = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        $output = & $exePath @Arguments 2>&1
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $prevErrorAction
    }

    $lines = @($output | ForEach-Object { $_.ToString() })
    if (-not [string]::IsNullOrEmpty($LogFile)) {
        $lines | Out-File -FilePath $LogFile -Encoding utf8 -Append
    }

    if ($exitCode -ne 0) {
        $msg = ($lines -join "`n")
        throw "$ToolName exited with code $exitCode.`n$msg"
    }

    return $lines
}

function Invoke-PsqlQuery {
    param(
        [Parameter(Mandatory = $true)][string]$Sql,
        [string]$Database = $Script:PgDb,
        [int]$Port = $Script:PgPort
    )

    $args = @(
        "-U", $Script:PgUser,
        "-h", $Script:PgHost,
        "-p", $Port.ToString(),
        "-d", $Database,
        "-X",
        "-A",
        "-t",
        "-F", "|",
        "-v", "ON_ERROR_STOP=1",
        "-c", $Sql
    )
    return Invoke-PgExecutable -ToolName "psql.exe" -Arguments $args
}

function Invoke-PsqlFile {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string]$Database = $Script:PgDb,
        [int]$Port = $Script:PgPort,
        [string]$LogFile = ""
    )

    $args = @(
        "-U", $Script:PgUser,
        "-h", $Script:PgHost,
        "-p", $Port.ToString(),
        "-d", $Database,
        "-X",
        "-v", "ON_ERROR_STOP=1",
        "-f", $FilePath
    )
    return Invoke-PgExecutable -ToolName "psql.exe" -Arguments $args -LogFile $LogFile
}

function Get-TableCounts {
    param(
        [string]$Database = $Script:PgDb,
        [int]$Port = $Script:PgPort
    )

    $sql = @"
SELECT
    (SELECT count(*) FROM public.departments),
    (SELECT count(*) FROM public.courses),
    (SELECT count(*) FROM public.students),
    (SELECT count(*) FROM public.enrollments),
    (SELECT count(*) FROM public.grades);
"@
    $lines = Invoke-PsqlQuery -Sql $sql -Database $Database -Port $Port
    $row = ($lines | Where-Object { $_ -match '\|' } | Select-Object -First 1)
    if (-not $row) {
        throw "Failed to retrieve table row counts from database '$Database' on port $Port."
    }
    $parts = $row -split '\|'
    $d = [int64]$parts[0]
    $c = [int64]$parts[1]
    $s = [int64]$parts[2]
    $e = [int64]$parts[3]
    $g = [int64]$parts[4]
    return [PSCustomObject]@{
        departments = $d
        courses     = $c
        students    = $s
        enrollments = $e
        grades      = $g
        total_rows  = ($d + $c + $s + $e + $g)
    }
}

function Get-DirectorySizeBytes {
    param([Parameter(Mandatory = $true)][string]$Path)
    if (-not (Test-Path $Path)) { return [int64]0 }
    $sum = (Get-ChildItem -Path $Path -Recurse -File -ErrorAction SilentlyContinue | Measure-Object -Property Length -Sum).Sum
    if ($null -eq $sum) { return [int64]0 }
    return [int64]$sum
}

function ConvertTo-SizeMB {
    param([int64]$Bytes)
    return [math]::Round(($Bytes / 1MB), 3)
}

function Reset-DirectoryClean {
    param([Parameter(Mandatory = $true)][string]$Path)
    if (Test-Path $Path) {
        Remove-Item -Path $Path -Recurse -Force
    }
    New-Item -ItemType Directory -Path $Path -Force | Out-Null
}

function ConvertFrom-WalFileName {
    param([Parameter(Mandatory = $true)][string]$FileName)
    if ($FileName -notmatch '^[0-9A-Fa-f]{24}$') {
        return $null
    }
    $timeline = [Convert]::ToUInt32($FileName.Substring(0, 8), 16)
    $logId    = [Convert]::ToUInt64($FileName.Substring(8, 8), 16)
    $segId    = [Convert]::ToUInt64($FileName.Substring(16, 8), 16)
    return [PSCustomObject]@{
        Name        = $FileName.ToUpperInvariant()
        Timeline    = $timeline
        LogId       = $logId
        SegId       = $segId
        LinearIndex = ($logId * [uint64]256) + $segId
    }
}

function Format-WalFileName {
    param(
        [uint32]$Timeline,
        [uint64]$LinearIndex
    )
    $logId = [uint64][math]::Floor($LinearIndex / 256)
    $segId = $LinearIndex % 256
    return ("{0:X8}{1:X8}{2:X8}" -f $Timeline, $logId, $segId)
}

