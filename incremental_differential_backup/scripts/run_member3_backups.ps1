<#
.SYNOPSIS
    Runs Member 3 Incremental & Differential Backup experiments (Approach A + Approach B).
.DESCRIPTION
    Executes on database 'postgres' (PostgreSQL 16.15 on Windows):
      - Approach A (Physical): pg_basebackup base_ref + WAL Archiving Inc1, Inc2, Diff
      - Approach B (Logical) : pg_dump -F c baseline + idempotent SQL Delta Inc1, Inc2, Diff
    Records table counts before Batch 1, after Batch 1, and after Batch 2.
    Measures exact execution time and sizes, exports metrics\comparison.csv,
    metrics\comparison_en.md, metrics\wal_manifest.json, and updates
    HANDOVER_TO_MEMBER6_EN.md results block if present.
#>

[CmdletBinding()]
param(
    [switch]$AutoCleanup
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "_common.ps1")
Initialize-PgEnvironment
Initialize-PgAuth

$runTimestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$logFile = Join-Path $Script:LogsDir "benchmark_$runTimestamp.log"

function Write-Log {
    param([string]$Message, [string]$Color = "Gray")
    $entry = "[{0}] {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $Message
    Add-Content -Path $logFile -Value $entry -Encoding utf8
    Write-Host $entry -ForegroundColor $Color
}

function Wait-WalRangeArchived {
    param(
        [string]$StartWalName,
        [string]$EndWalInclusiveName,
        [int]$TimeoutSeconds = 30
    )

    $startInfo = ConvertFrom-WalFileName -FileName $StartWalName
    $endInfo   = ConvertFrom-WalFileName -FileName $EndWalInclusiveName
    if ($null -eq $startInfo -or $null -eq $endInfo) {
        throw "Invalid WAL names: start='$StartWalName', end='$EndWalInclusiveName'"
    }
    if ($startInfo.Timeline -ne $endInfo.Timeline) {
        throw "Timeline mismatch between $StartWalName and $EndWalInclusiveName"
    }
    if ($endInfo.LinearIndex -lt $startInfo.LinearIndex) {
        throw "End WAL ($EndWalInclusiveName) precedes Start WAL ($StartWalName)."
    }

    $expected = New-Object System.Collections.Generic.List[string]
    for ($idx = $startInfo.LinearIndex; $idx -le $endInfo.LinearIndex; $idx++) {
        $expected.Add((Format-WalFileName -Timeline $startInfo.Timeline -LinearIndex $idx))
    }

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $allReady = $true
        foreach ($seg in $expected) {
            $p = Join-Path $Script:WalArchiveDir $seg
            if (-not (Test-Path $p)) {
                $allReady = $false
                break
            }
            $fi = Get-Item $p
            if ($fi.Length -lt 16777216) {
                $allReady = $false
                break
            }
        }
        if ($allReady) {
            return $expected.ToArray()
        }
        Start-Sleep -Milliseconds 500
    }

    throw "Timed out waiting for WAL segments ($($expected -join ', ')) in $($Script:WalArchiveDir)"
}

function Export-LogicalDelta {
    param(
        [Parameter(Mandatory = $true)][string]$OutputSqlPath,
        [Parameter(Mandatory = $true)][string]$StudentFilterSql,
        [Parameter(Mandatory = $true)][string]$EnrollmentFilterSql,
        [Parameter(Mandatory = $true)][string]$GradeFilterSql
    )

    $lines = Invoke-PsqlQuery -Sql @"
SELECT '-- Member 3 Logical Delta Export (' || to_char(clock_timestamp(), 'YYYY-MM-DD HH24:MI:SS') || ')'
UNION ALL SELECT '\set ON_ERROR_STOP on'
UNION ALL SELECT 'BEGIN;';
"@
    $bodyLines = Invoke-PsqlQuery -Sql @"
SELECT line FROM (
    SELECT 1 AS ord, s.student_id AS sort_id,
        format(
            'INSERT INTO public.students (student_id, full_name, email, admission_year, department_id) VALUES (%s, %L, %L, %s, %s) ON CONFLICT (student_id) DO UPDATE SET full_name = EXCLUDED.full_name, email = EXCLUDED.email, admission_year = EXCLUDED.admission_year, department_id = EXCLUDED.department_id;',
            s.student_id, s.full_name, s.email, s.admission_year, s.department_id
        ) AS line
    FROM public.students s
    WHERE $StudentFilterSql
    UNION ALL
    SELECT 2 AS ord, e.enrollment_id AS sort_id,
        format(
            'INSERT INTO public.enrollments (enrollment_id, student_id, course_id, academic_year, semester) VALUES (%s, %s, %s, %s, %s) ON CONFLICT (enrollment_id) DO UPDATE SET student_id = EXCLUDED.student_id, course_id = EXCLUDED.course_id, academic_year = EXCLUDED.academic_year, semester = EXCLUDED.semester;',
            e.enrollment_id, e.student_id, e.course_id, e.academic_year, e.semester
        ) AS line
    FROM public.enrollments e
    WHERE $EnrollmentFilterSql
    UNION ALL
    SELECT 3 AS ord, g.enrollment_id AS sort_id,
        format(
            'INSERT INTO public.grades (enrollment_id, midterm, final_exam) VALUES (%s, %s, %s) ON CONFLICT (enrollment_id) DO UPDATE SET midterm = EXCLUDED.midterm, final_exam = EXCLUDED.final_exam;',
            g.enrollment_id, g.midterm, g.final_exam
        ) AS line
    FROM public.grades g
    WHERE $GradeFilterSql
) d
ORDER BY ord, sort_id;
"@

    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $allLines = New-Object System.Collections.Generic.List[string]
    foreach ($l in $lines) { $allLines.Add($l) }
    foreach ($l in $bodyLines) { if (-not [string]::IsNullOrWhiteSpace($l)) { $allLines.Add($l) } }
    $allLines.Add("COMMIT;")
    [System.IO.File]::WriteAllLines($OutputSqlPath, $allLines.ToArray(), $utf8NoBom)

    # Also compute compressed gzip size for reference alongside pg_dump -F c
    $gzPath = "$OutputSqlPath.gz"
    $inStream = [System.IO.File]::OpenRead($OutputSqlPath)
    try {
        $outStream = [System.IO.File]::Create($gzPath)
        try {
            $gzStream = New-Object System.IO.Compression.GZipStream($outStream, [System.IO.Compression.CompressionLevel]::Optimal)
            try {
                $inStream.CopyTo($gzStream)
            }
            finally { $gzStream.Dispose() }
        }
        finally { $outStream.Dispose() }
    }
    finally { $inStream.Dispose() }

    return [PSCustomObject]@{
        SqlBytes  = (Get-Item $OutputSqlPath).Length
        GzipBytes = (Get-Item $gzPath).Length
        RowCount  = @($bodyLines | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }).Count
    }
}

Write-Log "=== Member 3 Backup Benchmark Starting (Approaches A & B) ===" "Cyan"

# 1. Verify WAL archiving preconditions
$walLevel    = (Invoke-PsqlQuery -Sql "SHOW wal_level;" | Select-Object -First 1).Trim()
$archiveMode = (Invoke-PsqlQuery -Sql "SHOW archive_mode;" | Select-Object -First 1).Trim()
$archiveCmd  = (Invoke-PsqlQuery -Sql "SHOW archive_command;" | Select-Object -First 1).Trim()
if ($walLevel -notin @("replica", "logical") -or $archiveMode -notin @("on", "always") -or $archiveCmd -notlike "*incremental_differential_backup*wal_archive*") {
    throw "WAL archiving is not active for incremental_differential_backup\wal_archive\. Run setup_wal_archiving.ps1 (restart/reload PostgreSQL) and verify_wal_archiving.ps1 first."
}

# 2. Check clean initial state
$existingBatch = [int64](Invoke-PsqlQuery -Sql "SELECT count(*) FROM public.students WHERE student_id BETWEEN 100001 AND 101000;" | Select-Object -First 1)
if ($existingBatch -gt 0) {
    if ($AutoCleanup) {
        Write-Log "Existing Batch 1/2 test rows detected ($existingBatch). Running cleanup_batches.sql..." "Yellow"
        $null = Invoke-PsqlFile -FilePath (Join-Path $Script:ScriptsDir "cleanup_batches.sql") -LogFile $logFile
    }
    else {
        throw "Batch 1/2 rows already exist ($existingBatch students in 100001..101000). Run cleanup_batches.sql or pass -AutoCleanup."
    }
}

$countsT0 = Get-TableCounts
Write-Log "Baseline T0 counts: dept=$($countsT0.departments), courses=$($countsT0.courses), students=$($countsT0.students), enrollments=$($countsT0.enrollments), grades=$($countsT0.grades), total=$($countsT0.total_rows)" "Green"

# Prepare backup subdirectories
$dirBaseRef     = Join-Path $Script:BackupsDir "base_ref"
$dirPhysInc1    = Join-Path $Script:BackupsDir "physical_inc1"
$dirPhysInc2    = Join-Path $Script:BackupsDir "physical_inc2"
$dirPhysDiff    = Join-Path $Script:BackupsDir "physical_diff"
$dirLogFullRef  = Join-Path $Script:BackupsDir "logical_full_ref"
$dirLogInc1     = Join-Path $Script:BackupsDir "logical_inc1"
$dirLogInc2     = Join-Path $Script:BackupsDir "logical_inc2"
$dirLogDiff     = Join-Path $Script:BackupsDir "logical_diff"

foreach ($d in @($dirBaseRef, $dirPhysInc1, $dirPhysInc2, $dirPhysDiff, $dirLogFullRef, $dirLogInc1, $dirLogInc2, $dirLogDiff)) {
    Reset-DirectoryClean -Path $d
}

# 3. T0 Baselines
# 3a. Logical Full Reference (pg_dump -F c)
$logicalFullFile = Join-Path $dirLogFullRef "uni_full_ref.backup"
Write-Log "Running Approach B Logical Full baseline (pg_dump -F c)..." "Cyan"
$timeLogFull = Measure-Command {
    $null = Invoke-PgExecutable -ToolName "pg_dump.exe" -Arguments @(
        "-U", $Script:PgUser, "-h", $Script:PgHost, "-p", $Script:PgPort.ToString(),
        "-F", "c", "-v", "-f", $logicalFullFile, $Script:PgDb
    ) -LogFile $logFile
}
$sizeLogFullBytes = (Get-Item $logicalFullFile).Length
$sizeLogFullMB    = ConvertTo-SizeMB -Bytes $sizeLogFullBytes
Write-Log ("Logical Full completed in {0:N3} s ({1:N0} ms), Size = {2:N3} MB" -f $timeLogFull.TotalSeconds, $timeLogFull.TotalMilliseconds, $sizeLogFullMB) "Green"

# 3b. Physical Full Base Reference (pg_basebackup -F p -X stream)
Write-Log "Running Approach A Physical Base reference (pg_basebackup -F p -X stream)..." "Cyan"
$timePhysBase = Measure-Command {
    $null = Invoke-PgExecutable -ToolName "pg_basebackup.exe" -Arguments @(
        "-U", $Script:PgUser, "-h", $Script:PgHost, "-p", $Script:PgPort.ToString(),
        "-D", $dirBaseRef, "-F", "p", "-X", "stream", "-c", "fast", "-v"
    ) -LogFile $logFile
}
$null = Invoke-PgExecutable -ToolName "pg_verifybackup.exe" -Arguments @($dirBaseRef) -LogFile $logFile
$sizePhysBaseBytes = Get-DirectorySizeBytes -Path $dirBaseRef
$sizePhysBaseMB    = ConvertTo-SizeMB -Bytes $sizePhysBaseBytes
Write-Log ("Physical Base completed & verified in {0:N3} s ({1:N0} ms), Size = {2:N3} MB" -f $timePhysBase.TotalSeconds, $timePhysBase.TotalMilliseconds, $sizePhysBaseMB) "Green"

$null = Invoke-PsqlQuery -Sql "CHECKPOINT;"
$baseEndSwitchWal = (Invoke-PsqlQuery -Sql "SELECT pg_walfile_name(pg_switch_wal());" | Select-Object -First 1).Trim()
$baseEndInfo = ConvertFrom-WalFileName -FileName $baseEndSwitchWal
$walT0 = Format-WalFileName -Timeline $baseEndInfo.Timeline -LinearIndex ($baseEndInfo.LinearIndex + 1)
Write-Log "WAL boundary T0 start = $walT0 (base ended at $baseEndSwitchWal)" "Gray"

# 4. Batch 1 (T0 -> T1)
Write-Log "Executing simulate_batch1.sql..." "Cyan"
$null = Invoke-PsqlFile -FilePath (Join-Path $Script:ScriptsDir "simulate_batch1.sql") -LogFile $logFile
$countsT1 = Get-TableCounts
Write-Log "After Batch 1 (T1) counts: dept=$($countsT1.departments), courses=$($countsT1.courses), students=$($countsT1.students), enrollments=$($countsT1.enrollments), grades=$($countsT1.grades), total=$($countsT1.total_rows)" "Green"

# 4a. Approach A - Physical Incremental 1 (WAL T0 -> T1)
$walT1End = $null
$segsInc1 = @()
$timePhysInc1 = Measure-Command {
    $null = Invoke-PsqlQuery -Sql "CHECKPOINT;"
    $walT1End = (Invoke-PsqlQuery -Sql "SELECT pg_walfile_name(pg_switch_wal());" | Select-Object -First 1).Trim()
    $segsInc1 = @(Wait-WalRangeArchived -StartWalName $walT0 -EndWalInclusiveName $walT1End)
    foreach ($seg in $segsInc1) {
        Copy-Item -Path (Join-Path $Script:WalArchiveDir $seg) -Destination (Join-Path $dirPhysInc1 $seg) -Force
    }
}
$t1EndInfo = ConvertFrom-WalFileName -FileName $walT1End
$walT1 = Format-WalFileName -Timeline $t1EndInfo.Timeline -LinearIndex ($t1EndInfo.LinearIndex + 1)
$sizePhysInc1Bytes = Get-DirectorySizeBytes -Path $dirPhysInc1
$sizePhysInc1MB    = ConvertTo-SizeMB -Bytes $sizePhysInc1Bytes
Write-Log ("Physical Inc 1 (WAL {0}) in {1:N3} s, Size = {2:N3} MB" -f ($segsInc1 -join ', '), $timePhysInc1.TotalSeconds, $sizePhysInc1MB) "Green"

# 4b. Approach B - Logical Incremental 1 (Delta T0 -> T1)
$inc1SqlPath = Join-Path $dirLogInc1 "inc1_delta.sql"
$logInc1Meta = $null
$timeLogInc1 = Measure-Command {
    $logInc1Meta = Export-LogicalDelta -OutputSqlPath $inc1SqlPath `
        -StudentFilterSql "(student_id BETWEEN 101 AND 600) OR (student_id BETWEEN 100001 AND 100500)" `
        -EnrollmentFilterSql "(enrollment_id BETWEEN 1000001 AND 1002500)" `
        -GradeFilterSql "(enrollment_id BETWEEN 1000001 AND 1002500)"
}
$sizeLogInc1MB   = ConvertTo-SizeMB -Bytes $logInc1Meta.SqlBytes
$sizeLogInc1GzKB = [math]::Round($logInc1Meta.GzipBytes / 1KB, 2)
Write-Log ("Logical Inc 1 ({0} rows) in {1:N3} s, Size = {2:N3} MB (gzip: {3} KB)" -f $logInc1Meta.RowCount, $timeLogInc1.TotalSeconds, $sizeLogInc1MB, $sizeLogInc1GzKB) "Green"

# 5. Batch 2 (T1 -> T2)
Write-Log "Executing simulate_batch2.sql..." "Cyan"
$null = Invoke-PsqlFile -FilePath (Join-Path $Script:ScriptsDir "simulate_batch2.sql") -LogFile $logFile
$countsT2 = Get-TableCounts
Write-Log "After Batch 2 (T2) counts: dept=$($countsT2.departments), courses=$($countsT2.courses), students=$($countsT2.students), enrollments=$($countsT2.enrollments), grades=$($countsT2.grades), total=$($countsT2.total_rows)" "Green"

# 5a. Approach A - Physical Incremental 2 (WAL T1 -> T2)
$walT2 = $null
$segsInc2 = @()
$timePhysInc2 = Measure-Command {
    $null = Invoke-PsqlQuery -Sql "CHECKPOINT;"
    $walT2 = (Invoke-PsqlQuery -Sql "SELECT pg_walfile_name(pg_switch_wal());" | Select-Object -First 1).Trim()
    $segsInc2 = @(Wait-WalRangeArchived -StartWalName $walT1 -EndWalInclusiveName $walT2)
    foreach ($seg in $segsInc2) {
        Copy-Item -Path (Join-Path $Script:WalArchiveDir $seg) -Destination (Join-Path $dirPhysInc2 $seg) -Force
    }
}
$sizePhysInc2Bytes = Get-DirectorySizeBytes -Path $dirPhysInc2
$sizePhysInc2MB    = ConvertTo-SizeMB -Bytes $sizePhysInc2Bytes
Write-Log ("Physical Inc 2 (WAL {0}) in {1:N3} s, Size = {2:N3} MB" -f ($segsInc2 -join ', '), $timePhysInc2.TotalSeconds, $sizePhysInc2MB) "Green"

# 5b. Approach A - Physical Differential (Cumulative WAL T0 -> T2)
$segsDiff = @()
$timePhysDiff = Measure-Command {
    $segsDiff = @(Wait-WalRangeArchived -StartWalName $walT0 -EndWalInclusiveName $walT2)
    foreach ($seg in $segsDiff) {
        Copy-Item -Path (Join-Path $Script:WalArchiveDir $seg) -Destination (Join-Path $dirPhysDiff $seg) -Force
    }
}
$sizePhysDiffBytes = Get-DirectorySizeBytes -Path $dirPhysDiff
$sizePhysDiffMB    = ConvertTo-SizeMB -Bytes $sizePhysDiffBytes
Write-Log ("Physical Differential (WAL {0}) in {1:N3} s, Size = {2:N3} MB" -f ($segsDiff -join ', '), $timePhysDiff.TotalSeconds, $sizePhysDiffMB) "Green"

# 5c. Approach B - Logical Incremental 2 (Delta T1 -> T2)
$inc2SqlPath = Join-Path $dirLogInc2 "inc2_delta.sql"
$logInc2Meta = $null
$timeLogInc2 = Measure-Command {
    $logInc2Meta = Export-LogicalDelta -OutputSqlPath $inc2SqlPath `
        -StudentFilterSql "(student_id BETWEEN 101 AND 350) OR (student_id BETWEEN 601 AND 850) OR (student_id BETWEEN 100501 AND 101000)" `
        -EnrollmentFilterSql "(enrollment_id BETWEEN 1002501 AND 1005000)" `
        -GradeFilterSql "(enrollment_id BETWEEN 1000001 AND 1000500) OR (enrollment_id BETWEEN 1002501 AND 1004500)"
}
$sizeLogInc2MB   = ConvertTo-SizeMB -Bytes $logInc2Meta.SqlBytes
$sizeLogInc2GzKB = [math]::Round($logInc2Meta.GzipBytes / 1KB, 2)
Write-Log ("Logical Inc 2 ({0} rows) in {1:N3} s, Size = {2:N3} MB (gzip: {3} KB)" -f $logInc2Meta.RowCount, $timeLogInc2.TotalSeconds, $sizeLogInc2MB, $sizeLogInc2GzKB) "Green"

# 5d. Approach B - Logical Differential (Cumulative deduplicated Delta T0 -> T2)
$diffSqlPath = Join-Path $dirLogDiff "diff_delta.sql"
$logDiffMeta = $null
$timeLogDiff = Measure-Command {
    $logDiffMeta = Export-LogicalDelta -OutputSqlPath $diffSqlPath `
        -StudentFilterSql "(student_id BETWEEN 101 AND 850) OR (student_id BETWEEN 100001 AND 101000)" `
        -EnrollmentFilterSql "(enrollment_id BETWEEN 1000001 AND 1005000)" `
        -GradeFilterSql "(enrollment_id BETWEEN 1000001 AND 1004500)"
}
$sizeLogDiffMB   = ConvertTo-SizeMB -Bytes $logDiffMeta.SqlBytes
$sizeLogDiffGzKB = [math]::Round($logDiffMeta.GzipBytes / 1KB, 2)
Write-Log ("Logical Differential ({0} deduplicated rows) in {1:N3} s, Size = {2:N3} MB (gzip: {3} KB)" -f $logDiffMeta.RowCount, $timeLogDiff.TotalSeconds, $sizeLogDiffMB, $sizeLogDiffGzKB) "Green"

# 6. Export comparison.csv & comparison_en.md & wal_manifest.json
$rows = @(
    [PSCustomObject]@{
        "Backup Type"            = "Full Backup (Member 2 Ref, pg_dump -F c)"
        "Scope"                  = "Database uni (1,000,000 rows, PG 19 reference)"
        "Execution Time (s)"     = "4.631 - 10.330"
        "Size (MB)"              = "4.803"
        "% of Full Backup Size"  = "100.00%"
        "Notes"                  = "Recorded by Member 2 (5,035,852 bytes, gzip custom format)"
    },
    [PSCustomObject]@{
        "Backup Type"            = "Full Backup (Approach B Ref, pg_dump -F c)"
        "Scope"                  = "Database $($Script:PgDb) T0 ($($countsT0.total_rows) rows)"
        "Execution Time (s)"     = "{0:N3}" -f $timeLogFull.TotalSeconds
        "Size (MB)"              = "{0:N3}" -f $sizeLogFullMB
        "% of Full Backup Size"  = "100.00%"
        "Notes"                  = ("Baseline for Approach B ({0:N0} ms, {1:N0} bytes, gzip)" -f $timeLogFull.TotalMilliseconds, $sizeLogFullBytes)
    },
    [PSCustomObject]@{
        "Backup Type"            = "Logical Incremental 1 (Approach B)"
        "Scope"                  = "Batch 1 delta T0 -> T1 ($($logInc1Meta.RowCount) rows)"
        "Execution Time (s)"     = "{0:N3}" -f $timeLogInc1.TotalSeconds
        "Size (MB)"              = "{0:N3}" -f $sizeLogInc1MB
        "% of Full Backup Size"  = "{0:N2}%" -f (($logInc1Meta.SqlBytes / $sizeLogFullBytes) * 100)
        "Notes"                  = ("SQL UPSERT delta ({0:N0} ms; gzip={1} KB / {2:N2}% of pg_dump)" -f $timeLogInc1.TotalMilliseconds, $sizeLogInc1GzKB, (($logInc1Meta.GzipBytes / $sizeLogFullBytes) * 100))
    },
    [PSCustomObject]@{
        "Backup Type"            = "Logical Incremental 2 (Approach B)"
        "Scope"                  = "Batch 2 delta T1 -> T2 ($($logInc2Meta.RowCount) rows)"
        "Execution Time (s)"     = "{0:N3}" -f $timeLogInc2.TotalSeconds
        "Size (MB)"              = "{0:N3}" -f $sizeLogInc2MB
        "% of Full Backup Size"  = "{0:N2}%" -f (($logInc2Meta.SqlBytes / $sizeLogFullBytes) * 100)
        "Notes"                  = ("SQL UPSERT delta ({0:N0} ms; gzip={1} KB / {2:N2}% of pg_dump)" -f $timeLogInc2.TotalMilliseconds, $sizeLogInc2GzKB, (($logInc2Meta.GzipBytes / $sizeLogFullBytes) * 100))
    },
    [PSCustomObject]@{
        "Backup Type"            = "Logical Differential (Approach B)"
        "Scope"                  = "Cumulative T0 -> T2 ($($logDiffMeta.RowCount) unique rows)"
        "Execution Time (s)"     = "{0:N3}" -f $timeLogDiff.TotalSeconds
        "Size (MB)"              = "{0:N3}" -f $sizeLogDiffMB
        "% of Full Backup Size"  = "{0:N2}%" -f (($logDiffMeta.SqlBytes / $sizeLogFullBytes) * 100)
        "Notes"                  = ("Deduplicated 750 overlapping rows ({0:N0} ms; gzip={1} KB / {2:N2}%)" -f $timeLogDiff.TotalMilliseconds, $sizeLogDiffGzKB, (($logDiffMeta.GzipBytes / $sizeLogFullBytes) * 100))
    },
    [PSCustomObject]@{
        "Backup Type"            = "Full Base (Approach A Ref, pg_basebackup -F p)"
        "Scope"                  = "Entire PG 16.15 cluster T0"
        "Execution Time (s)"     = "{0:N3}" -f $timePhysBase.TotalSeconds
        "Size (MB)"              = "{0:N3}" -f $sizePhysBaseMB
        "% of Full Backup Size"  = "100.00%"
        "Notes"                  = ("Baseline for Approach A ({0:N0} ms, plain + streamed WAL, verified; entire cluster)" -f $timePhysBase.TotalMilliseconds)
    },
    [PSCustomObject]@{
        "Backup Type"            = "Physical Incremental 1 (Approach A, WAL)"
        "Scope"                  = "WAL T0 -> T1 ($($segsInc1.Count) segment(s))"
        "Execution Time (s)"     = "{0:N3}" -f $timePhysInc1.TotalSeconds
        "Size (MB)"              = "{0:N3}" -f $sizePhysInc1MB
        "% of Full Backup Size"  = "{0:N2}%" -f (($sizePhysInc1Bytes / $sizePhysBaseBytes) * 100)
        "Notes"                  = ("Segments: {0} ({1:N0} ms; 16 MB fixed WAL granularity)" -f ($segsInc1 -join ' '), $timePhysInc1.TotalMilliseconds)
    },
    [PSCustomObject]@{
        "Backup Type"            = "Physical Incremental 2 (Approach A, WAL)"
        "Scope"                  = "WAL T1 -> T2 ($($segsInc2.Count) segment(s))"
        "Execution Time (s)"     = "{0:N3}" -f $timePhysInc2.TotalSeconds
        "Size (MB)"              = "{0:N3}" -f $sizePhysInc2MB
        "% of Full Backup Size"  = "{0:N2}%" -f (($sizePhysInc2Bytes / $sizePhysBaseBytes) * 100)
        "Notes"                  = ("Segments: {0} ({1:N0} ms; 16 MB fixed WAL granularity)" -f ($segsInc2 -join ' '), $timePhysInc2.TotalMilliseconds)
    },
    [PSCustomObject]@{
        "Backup Type"            = "Physical Differential (Approach A, WAL)"
        "Scope"                  = "Cumulative WAL T0 -> T2 ($($segsDiff.Count) segment(s))"
        "Execution Time (s)"     = "{0:N3}" -f $timePhysDiff.TotalSeconds
        "Size (MB)"              = "{0:N3}" -f $sizePhysDiffMB
        "% of Full Backup Size"  = "{0:N2}%" -f (($sizePhysDiffBytes / $sizePhysBaseBytes) * 100)
        "Notes"                  = ("Segments: {0} ({1:N0} ms; PG 16 replays full WAL chain T0->T2)" -f ($segsDiff -join ' '), $timePhysDiff.TotalMilliseconds)
    }
)

$csvPath = Join-Path $Script:MetricsDir "comparison.csv"
$rows | Export-Csv -Path $csvPath -NoTypeInformation -Encoding utf8

# Build comparison_en.md
$mdLines = New-Object System.Collections.Generic.List[string]
$mdLines.Add("# Member 3 - Backup Performance & Size Comparison")
$mdLines.Add("")
$mdLines.Add("Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') (PostgreSQL 16.15, Windows 11, database ``$($Script:PgDb)``)")
$mdLines.Add("")
$mdLines.Add("## 1. Database Row Counts Across Batches")
$mdLines.Add("")
$mdLines.Add("| Stage | departments | courses | students | enrollments | grades | Total Rows |")
$mdLines.Add("|---|---:|---:|---:|---:|---:|---:|")
$mdLines.Add("| T0 (Initial Baseline) | $($countsT0.departments) | $($countsT0.courses) | $($countsT0.students) | $($countsT0.enrollments) | $($countsT0.grades) | $($countsT0.total_rows) |")
$mdLines.Add("| T1 (After Batch 1) | $($countsT1.departments) | $($countsT1.courses) | $($countsT1.students) | $($countsT1.enrollments) | $($countsT1.grades) | $($countsT1.total_rows) |")
$mdLines.Add("| T2 (After Batch 2) | $($countsT2.departments) | $($countsT2.courses) | $($countsT2.students) | $($countsT2.enrollments) | $($countsT2.grades) | $($countsT2.total_rows) |")
$mdLines.Add("")
$mdLines.Add("## 2. Backup Comparison Metrics (Approaches A & B)")
$mdLines.Add("")
$mdLines.Add("| Backup Type | Scope | Execution Time (s) | Size (MB) | % of Full Backup Size | Notes |")
$mdLines.Add("|---|---|---:|---:|---:|---|")
foreach ($r in $rows) {
    $mdLines.Add("| $($r.'Backup Type') | $($r.'Scope') | $($r.'Execution Time (s)') | $($r.'Size (MB)') | $($r.'% of Full Backup Size') | $($r.'Notes') |")
}

$compMdPath = Join-Path $Script:MetricsDir "comparison_en.md"
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($compMdPath, $mdLines.ToArray(), $utf8NoBom)

# Save row counts summary
$rowSummaryPath = Join-Path $Script:MetricsDir "row_counts_summary.txt"
[System.IO.File]::WriteAllLines($rowSummaryPath, @(
    "T0: dept=$($countsT0.departments), courses=$($countsT0.courses), students=$($countsT0.students), enrollments=$($countsT0.enrollments), grades=$($countsT0.grades), total=$($countsT0.total_rows)"
    "T1: dept=$($countsT1.departments), courses=$($countsT1.courses), students=$($countsT1.students), enrollments=$($countsT1.enrollments), grades=$($countsT1.grades), total=$($countsT1.total_rows)"
    "T2: dept=$($countsT2.departments), courses=$($countsT2.courses), students=$($countsT2.students), enrollments=$($countsT2.enrollments), grades=$($countsT2.grades), total=$($countsT2.total_rows)"
), $utf8NoBom)

# Save WAL manifest for verify_backup_chain.ps1
$manifestObj = [PSCustomObject]@{
    generated_at = (Get-Date -Format "o")
    wal_t0       = $walT0
    wal_t1       = $walT1
    wal_t2       = $walT2
    inc1_wals    = $segsInc1
    inc2_wals    = $segsInc2
    diff_wals    = $segsDiff
    counts_t0    = $countsT0
    counts_t1    = $countsT1
    counts_t2    = $countsT2
}
$manifestPath = Join-Path $Script:MetricsDir "wal_manifest.json"
$manifestObj | ConvertTo-Json -Depth 5 | Out-File -FilePath $manifestPath -Encoding utf8

# Auto-inject measured tables into HANDOVER_TO_MEMBER6_EN.md if markers exist
$handoverPath = Join-Path $Script:Member3Root "HANDOVER_TO_MEMBER6_EN.md"
if (Test-Path $handoverPath) {
    $handoverContent = Get-Content -Path $handoverPath -Raw -Encoding UTF8
    $startMarker = "<!-- AUTO_RESULTS_START -->"
    $endMarker   = "<!-- AUTO_RESULTS_END -->"
    if ($handoverContent.Contains($startMarker) -and $handoverContent.Contains($endMarker)) {
        $subSectionLines = $mdLines[4..($mdLines.Count - 1)] | ForEach-Object { $_ -replace '^## ', '### ' }
        $injected = $startMarker + "`r`n" + ($subSectionLines -join "`r`n") + "`r`n" + $endMarker
        $regex = [regex]::new("$([regex]::Escape($startMarker))[\s\S]*?$([regex]::Escape($endMarker))")
        $updatedContent = $regex.Replace($handoverContent, $injected)
        [System.IO.File]::WriteAllText($handoverPath, $updatedContent, $utf8NoBom)
        Write-Log "Updated measured results block inside HANDOVER_TO_MEMBER6_EN.md" "Green"
    }
}

Write-Log "Benchmark complete! Outputs written to:" "Cyan"
Write-Log "  - $csvPath" "Gray"
Write-Log "  - $compMdPath" "Gray"
Write-Log "  - $manifestPath" "Gray"
