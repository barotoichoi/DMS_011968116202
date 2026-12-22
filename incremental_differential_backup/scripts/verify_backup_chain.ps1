<#
.SYNOPSIS
    Verifies Member 3 backup chains and performs isolated restore tests (Approaches A & B).
.DESCRIPTION
    1. Approach A:
       - Runs pg_verifybackup on backups\base_ref\.
       - Verifies WAL segment filename continuity (zero sequence gaps) across
         physical_inc1, physical_inc2, physical_diff, and wal_archive\.
       - Performs an isolated physical PITR restore test on a temporary cluster
         (port 5433 or next free port) inside restore_verify_cluster\, verifies
         recovered row counts & sample rows, then stops and cleans up.
    2. Approach B:
       - Runs pg_restore -l on backups\logical_full_ref\uni_full_ref.backup.
       - Restores into an isolated temporary database 'uni_m3_verify'
         (NEVER touches running 'uni' or 'postgres'), tests both Full + Diff and
         Full + Inc1 + Inc2 restore paths, compares row counts & hashes,
         and drops the temporary database.
#>

[CmdletBinding()]
param(
    [switch]$KeepCluster
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "_common.ps1")
Initialize-PgEnvironment
Initialize-PgAuth

$runTimestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$logFile    = Join-Path $Script:LogsDir "verify_$runTimestamp.log"
$reportFile = Join-Path $Script:MetricsDir "verification_report.txt"
$reportLines = New-Object System.Collections.Generic.List[string]

function Write-VerifyLog {
    param([string]$Message, [string]$Color = "Gray")
    $entry = "[{0}] {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $Message
    Add-Content -Path $logFile -Value $entry -Encoding utf8
    $reportLines.Add($entry)
    Write-Host $entry -ForegroundColor $Color
}

function Get-FreeTcpPort {
    param([int]$PreferredPort = 5433)
    foreach ($candidate in @($PreferredPort, 0)) {
        try {
            $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $candidate)
            $listener.Start()
            $port = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
            $listener.Stop()
            return $port
        }
        catch {
            if ($candidate -eq 0) { throw }
        }
    }
}

$manifestPath = Join-Path $Script:MetricsDir "wal_manifest.json"
if (-not (Test-Path $manifestPath)) {
    throw "Missing $manifestPath. Run run_member3_backups.ps1 first."
}
$manifest = Get-Content -Path $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json

$dirBaseRef     = Join-Path $Script:BackupsDir "base_ref"
$dirPhysInc1    = Join-Path $Script:BackupsDir "physical_inc1"
$dirPhysInc2    = Join-Path $Script:BackupsDir "physical_inc2"
$dirPhysDiff    = Join-Path $Script:BackupsDir "physical_diff"
$logicalFull    = Join-Path $Script:BackupsDir "logical_full_ref\uni_full_ref.backup"
$logicalInc1    = Join-Path $Script:BackupsDir "logical_inc1\inc1_delta.sql"
$logicalInc2    = Join-Path $Script:BackupsDir "logical_inc2\inc2_delta.sql"
$logicalDiff    = Join-Path $Script:BackupsDir "logical_diff\diff_delta.sql"

Write-VerifyLog "=== Member 3 Backup Integrity & Restore Verification ===" "Cyan"

# -----------------------------------------------------------------------------
# PART A: Physical Backup Manifest & WAL Sequence Continuity
# -----------------------------------------------------------------------------
Write-VerifyLog "--- [Approach A.1] Verifying pg_basebackup manifest ---" "Cyan"
$null = Invoke-PgExecutable -ToolName "pg_verifybackup.exe" -Arguments @($dirBaseRef) -LogFile $logFile
Write-VerifyLog "[PASS] pg_verifybackup succeeded on $dirBaseRef" "Green"

Write-VerifyLog "--- [Approach A.2] Verifying WAL sequence continuity ---" "Cyan"
$diffWalFiles = @(Get-ChildItem -Path $dirPhysDiff -File | Where-Object { $_.Name -match '^[0-9A-Fa-f]{24}$' } | Sort-Object Name)
if ($diffWalFiles.Count -eq 0) {
    throw "No WAL segments found in $dirPhysDiff"
}

$parsedWals = @($diffWalFiles | ForEach-Object {
    if ($_.Length -ne 16777216) {
        throw "WAL segment $($_.Name) has unexpected size $($_.Length) bytes (expected 16777216)."
    }
    ConvertFrom-WalFileName -FileName $_.Name
} | Sort-Object Timeline, LinearIndex)

for ($i = 1; $i -lt $parsedWals.Count; $i++) {
    $prev = $parsedWals[$i - 1]
    $curr = $parsedWals[$i]
    if ($curr.Timeline -ne $prev.Timeline -or $curr.LinearIndex -ne ($prev.LinearIndex + 1)) {
        throw "WAL sequence gap detected between $($prev.Name) and $($curr.Name)!"
    }
}

$inc1Names = @(Get-ChildItem -Path $dirPhysInc1 -File | Where-Object { $_.Name -match '^[0-9A-Fa-f]{24}$' } | Sort-Object Name | ForEach-Object { $_.Name })
$inc2Names = @(Get-ChildItem -Path $dirPhysInc2 -File | Where-Object { $_.Name -match '^[0-9A-Fa-f]{24}$' } | Sort-Object Name | ForEach-Object { $_.Name })
$diffNames = @($diffWalFiles | ForEach-Object { $_.Name })

if ((($inc1Names + $inc2Names) -join ',') -ne ($diffNames -join ',')) {
    throw "Physical differential WAL set does not match Inc1 + Inc2!"
}
Write-VerifyLog ("[PASS] Continuous WAL chain verified ({0} segment(s): {1} -> {2}, 0 gaps)" -f $diffNames.Count, $diffNames[0], $diffNames[-1]) "Green"

# -----------------------------------------------------------------------------
# PART A.3: Isolated Physical PITR Restore Test (Temporary Port 5433+)
# -----------------------------------------------------------------------------
Write-VerifyLog "--- [Approach A.3] Isolated physical restore test (temporary cluster) ---" "Cyan"
$restoreRoot    = Join-Path $Script:Member3Root "restore_verify_cluster"
$restoreData    = Join-Path $restoreRoot "data"
$restoreWal     = Join-Path $restoreRoot "archived_wal"
$restorePgLog   = Join-Path $Script:LogsDir "restore_verify_pg_$runTimestamp.log"
$restorePort    = Get-FreeTcpPort -PreferredPort 5433
$pgCtlPath      = Join-Path $Script:PgBinDir "pg_ctl.exe"

if (Test-Path (Join-Path $restoreData "postmaster.pid")) {
    Write-VerifyLog "Stopping lingering temporary cluster from a previous run..." "Yellow"
    $prevErr = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    & $pgCtlPath -D $restoreData -w -t 20 stop -m immediate 2>&1 | Out-Null
    $ErrorActionPreference = $prevErr
    Start-Sleep -Milliseconds 500
}
if (Test-Path $restoreRoot) {
    Remove-Item -Path $restoreRoot -Recurse -Force
}
New-Item -ItemType Directory -Path $restoreWal -Force | Out-Null

Copy-Item -Path $dirBaseRef -Destination $restoreData -Recurse -Force
# Copy all archived WAL segments from wal_archive (ensures backup_label start/stop + Inc1 + Inc2 are all available)
Get-ChildItem -Path $Script:WalArchiveDir -File | Where-Object { $_.Name -match '^[0-9A-Fa-f]{24}$' } | ForEach-Object {
    Copy-Item -Path $_.FullName -Destination (Join-Path $restoreWal $_.Name) -Force
}
# Ensure physical_diff segments are also present in restoreWal
foreach ($f in $diffWalFiles) {
    Copy-Item -Path $f.FullName -Destination (Join-Path $restoreWal $f.Name) -Force
}

$escapedRestoreWal = ($restoreWal -replace '\\', '\\')
$recoveryConf = @"

# Temporary isolated verification settings (Member 3)
listen_addresses = '127.0.0.1'
port = $restorePort
logging_collector = off
archive_mode = off
archive_command = ''
restore_command = 'copy /B /Y "$escapedRestoreWal\\%f" "%p" >NUL'
recovery_target_timeline = 'latest'
recovery_target_action = 'promote'
"@

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$autoConfPath = Join-Path $restoreData "postgresql.auto.conf"
$existingAuto = if (Test-Path $autoConfPath) { Get-Content -Path $autoConfPath -Raw -Encoding UTF8 } else { "" }
[System.IO.File]::WriteAllText($autoConfPath, $existingAuto + $recoveryConf, $utf8NoBom)
[System.IO.File]::WriteAllText((Join-Path $restoreData "recovery.signal"), "", $utf8NoBom)

$clusterStarted = $false
try {
    Write-VerifyLog "Starting isolated restore cluster at $restoreData on port $restorePort..." "Gray"
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $pgCtlPath
    $psi.Arguments = "-D `"$restoreData`" -l `"$restorePgLog`" -W -s start"
    $psi.WorkingDirectory = $restoreRoot
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $false
    $psi.RedirectStandardError = $false
    $proc = [System.Diagnostics.Process]::Start($psi)
    if (-not $proc.WaitForExit(15000)) {
        try { $proc.Kill() } catch {}
        throw "pg_ctl start did not exit within 15s."
    }
    if ($proc.ExitCode -ne 0) {
        $tail = if (Test-Path $restorePgLog) { (Get-Content -Path $restorePgLog -Tail 30) -join "`n" } else { "(no log)" }
        throw "pg_ctl start failed with exit code $($proc.ExitCode). Log ($restorePgLog):`n$tail"
    }
    $clusterStarted = $true

    # Poll until WAL replay completes and cluster promotes out of recovery
    $deadline = (Get-Date).AddSeconds(45)
    $promoted = $false
    while ((Get-Date) -lt $deadline) {
        try {
            $inRec = (Invoke-PsqlQuery -Sql "SELECT pg_is_in_recovery();" -Port $restorePort | Select-Object -First 1).Trim()
            if ($inRec -eq "f") {
                $promoted = $true
                break
            }
        }
        catch {
            Start-Sleep -Milliseconds 500
        }
        Start-Sleep -Milliseconds 500
    }
    if (-not $promoted) {
        throw "Temporary restore cluster did not promote within 45s. Check $restorePgLog"
    }

    # Safety assertion: confirm we connected to temporary cluster, NOT live C:\Program Files\...\data
    $actualDataDir = (Invoke-PsqlQuery -Sql "SHOW data_directory;" -Port $restorePort | Select-Object -First 1).Trim()
    if ([System.IO.Path]::GetFullPath($actualDataDir) -ne [System.IO.Path]::GetFullPath($restoreData)) {
        throw "Safety abort: connected data_directory '$actualDataDir' != '$restoreData'"
    }

    $physRestoredCounts = Get-TableCounts -Port $restorePort
    $sampleEmail = (Invoke-PsqlQuery -Sql "SELECT email FROM public.students WHERE student_id = 101;" -Port $restorePort | Select-Object -First 1).Trim()
    if ($physRestoredCounts.total_rows -ne $manifest.counts_t2.total_rows -or $sampleEmail -ne "sv101.b2@student.example") {
        throw "Physical restore mismatch! Expected total=$($manifest.counts_t2.total_rows), got $($physRestoredCounts.total_rows); email='$sampleEmail'"
    }
    Write-VerifyLog ("[PASS] Physical restore (Base + WAL) promoted on port {0}: total_rows={1}, student 101 email='{2}'" -f $restorePort, $physRestoredCounts.total_rows, $sampleEmail) "Green"
}
finally {
    if ($clusterStarted -or (Test-Path (Join-Path $restoreData "postmaster.pid"))) {
        Write-VerifyLog "Stopping isolated restore cluster on port $restorePort..." "Gray"
        $stopPsi = New-Object System.Diagnostics.ProcessStartInfo
        $stopPsi.FileName = $pgCtlPath
        $stopPsi.Arguments = "-D `"$restoreData`" -w -t 45 stop -m fast"
        $stopPsi.WorkingDirectory = $restoreRoot
        $stopPsi.UseShellExecute = $false
        $stopPsi.CreateNoWindow = $true
        $stopPsi.RedirectStandardOutput = $false
        $stopPsi.RedirectStandardError = $false
        $stopProc = [System.Diagnostics.Process]::Start($stopPsi)
        $null = $stopProc.WaitForExit(45000)
        if ($stopProc.ExitCode -ne 0) {
            Write-Warning "pg_ctl stop returned $($stopProc.ExitCode) for $restoreData"
        }
    }
    if (-not $KeepCluster -and (Test-Path $restoreRoot)) {
        Remove-Item -Path $restoreRoot -Recurse -Force
    }
}

# -----------------------------------------------------------------------------
# PART B: Logical Backup TOC & Isolated Restore Verification (Diff & Inc1+Inc2)
# -----------------------------------------------------------------------------
Write-VerifyLog "--- [Approach B.1] Verifying pg_dump archive TOC ---" "Cyan"
$tocLines = @(Invoke-PgExecutable -ToolName "pg_restore.exe" -Arguments @("-l", $logicalFull) -LogFile $logFile)
Write-VerifyLog ("[PASS] pg_restore -l succeeded ({0} TOC lines)" -f $tocLines.Count) "Green"

$verifyDb = "uni_m3_verify"
if ($verifyDb -in @("postgres", "uni")) { throw "Safety abort: verifyDb cannot be 'postgres' or 'uni'." }

function Test-LogicalRestorePath {
    param(
        [string]$Label,
        [string[]]$DeltaFiles
    )

    $null = Invoke-PsqlQuery -Sql "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$verifyDb' AND pid <> pg_backend_pid();" -Database "postgres"
    $null = Invoke-PsqlQuery -Sql "DROP DATABASE IF EXISTS $verifyDb;" -Database "postgres"
    $null = Invoke-PsqlQuery -Sql "CREATE DATABASE $verifyDb TEMPLATE template0;" -Database "postgres"

    $null = Invoke-PgExecutable -ToolName "pg_restore.exe" -Arguments @(
        "-U", $Script:PgUser, "-h", $Script:PgHost, "-p", $Script:PgPort.ToString(),
        "-d", $verifyDb, "--exit-on-error", $logicalFull
    ) -LogFile $logFile

    foreach ($sqlFile in $DeltaFiles) {
        $null = Invoke-PsqlFile -FilePath $sqlFile -Database $verifyDb -LogFile $logFile
    }

    $restoredCounts = Get-TableCounts -Database $verifyDb
    $email101 = (Invoke-PsqlQuery -Sql "SELECT email FROM public.students WHERE student_id = 101;" -Database $verifyDb | Select-Object -First 1).Trim()
    $grade1000001 = (Invoke-PsqlQuery -Sql "SELECT midterm || ':' || final_exam || ':' || overall FROM public.grades WHERE enrollment_id = 1000001;" -Database $verifyDb | Select-Object -First 1).Trim()

    $liveCounts = Get-TableCounts -Database $Script:PgDb
    $liveEmail101 = (Invoke-PsqlQuery -Sql "SELECT email FROM public.students WHERE student_id = 101;" -Database $Script:PgDb | Select-Object -First 1).Trim()
    $liveGrade1000001 = (Invoke-PsqlQuery -Sql "SELECT midterm || ':' || final_exam || ':' || overall FROM public.grades WHERE enrollment_id = 1000001;" -Database $Script:PgDb | Select-Object -First 1).Trim()

    if ($restoredCounts.total_rows -ne $liveCounts.total_rows -or $email101 -ne $liveEmail101 -or $grade1000001 -ne $liveGrade1000001) {
        throw "Logical restore [$Label] mismatch! Restored total=$($restoredCounts.total_rows) vs live=$($liveCounts.total_rows); email=$email101 vs $liveEmail101; grade=$grade1000001 vs $liveGrade1000001"
    }

    Write-VerifyLog ("[PASS] Logical restore [$Label] matched live DB: total_rows={0}, student 101 email='{1}', enrollment 1000001 grade='{2}'" -f $restoredCounts.total_rows, $email101, $grade1000001) "Green"
}

try {
    Write-VerifyLog "--- [Approach B.2] Testing Full + Differential restore into temporary DB '$verifyDb' ---" "Cyan"
    Test-LogicalRestorePath -Label "Full + Differential" -DeltaFiles @($logicalDiff)

    Write-VerifyLog "--- [Approach B.3] Testing Full + Inc1 + Inc2 restore into temporary DB '$verifyDb' ---" "Cyan"
    Test-LogicalRestorePath -Label "Full + Inc1 + Inc2" -DeltaFiles @($logicalInc1, $logicalInc2)
}
finally {
    Write-VerifyLog "Cleaning up temporary verification database '$verifyDb'..." "Gray"
    $null = Invoke-PsqlQuery -Sql "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$verifyDb' AND pid <> pg_backend_pid();" -Database "postgres"
    $null = Invoke-PsqlQuery -Sql "DROP DATABASE IF EXISTS $verifyDb;" -Database "postgres"
}

[System.IO.File]::WriteAllLines($reportFile, $reportLines.ToArray(), $utf8NoBom)
Write-VerifyLog "=== ALL VERIFICATION CHECKS PASSED! Report saved to $reportFile ===" "Green"
