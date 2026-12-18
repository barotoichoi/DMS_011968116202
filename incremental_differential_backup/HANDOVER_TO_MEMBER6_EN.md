# MEMBER 3 – INCREMENTAL AND DIFFERENTIAL BACKUP (POSTGRESQL 16.15)

**Handover Document for Member 6 (Final Report & Presentation Slides)**

---

## 1. Objectives

This module demonstrates, benchmarks, and verifies **Incremental Backup** and **Differential Backup** strategies on PostgreSQL 16.15 (Windows 11), building upon Member 1's schema/dataset and Member 2's Full Backup baseline:

1. Configure **continuous WAL (Write-Ahead Log) archiving** (`wal_level = replica`, `archive_mode = on`) as the native PostgreSQL 16 physical incremental/differential mechanism (note: native block-level `pg_basebackup --incremental` and `pg_combinebackup` were introduced in PostgreSQL 17 and are not available in PostgreSQL 16.15).
2. Simulate two realistic transactional workload batches (**Batch 1** and **Batch 2**) with inserts and overlapping updates without altering Member 1's schema or using `DROP`/`TRUNCATE`.
3. Implement and benchmark **both** strategies side by side:
   - **Approach A (Physical Backup):** `pg_basebackup` reference base + WAL-segment Incremental 1 (`T0 -> T1`), Incremental 2 (`T1 -> T2`), and Differential (`T0 -> T2`).
   - **Approach B (Logical Delta Backup):** `pg_dump -F c` baseline + idempotent SQL UPSERT deltas for Incremental 1, Incremental 2, and deduplicated Differential (`T0 -> T2`), directly comparable to Member 2's `pg_dump` Full Backup.
4. Verify end-to-end recoverability and data integrity in isolated environments (temporary cluster port `5433` for Physical PITR, temporary database `uni_m3_verify` for Logical restore) without ever overwriting the running `uni` or `postgres` databases.

---

## 2. Experimental Setup & Environment

| Component | Configuration |
|---|---|
| Operating System | Windows 11 |
| DBMS | PostgreSQL 16.15 (`postgresql-x64-16` Windows service, running as `NT AUTHORITY\NetworkService`) |
| PostgreSQL Binary Path | `C:\Program Files\PostgreSQL\16\bin\` |
| Data Directory | `C:\Program Files\PostgreSQL\16\data` (cluster contains both existing `postgres` DB and project `uni` DB) |
| Target Database | `uni` (5 tables from Member 1: `departments`, `courses`, `students`, `enrollments`, `grades`; initial total = `1,000,000` rows) |
| WAL Archive Directory | `D:\DMS_011968116202\incremental_differential_backup\wal_archive\` |
| Physical Base Reference | `pg_basebackup -F p -X stream -c fast` stored in `backups\base_ref\` |
| Logical Full Reference | `pg_dump -F c` stored in `backups\logical_full_ref\uni_full_ref.backup` (matching Member 2's format; Member 2 recorded `4.803 MB` in `4.631 - 10.330 s` on PostgreSQL 19 `uni`) |
| Schema Constraint Note | Member 1's tables have no `created_at`/`updated_at` timestamp columns; therefore Approach A uses WAL LSN boundaries and Approach B uses deterministic PK/change-set extraction. |

### Directory Layout (`incremental_differential_backup/`)

```text
incremental_differential_backup/
├── HANDOVER_TO_MEMBER6_EN.md
├── README.md
├── backups/
│   ├── base_ref/            # Physical pg_basebackup reference (T0)
│   ├── physical_inc1/       # WAL segments T0 -> T1
│   ├── physical_inc2/       # WAL segments T1 -> T2
│   ├── physical_diff/       # Cumulative WAL segments T0 -> T2
│   ├── logical_full_ref/    # pg_dump -F c reference (T0)
│   ├── logical_inc1/        # SQL UPSERT delta T0 -> T1
│   ├── logical_inc2/        # SQL UPSERT delta T1 -> T2
│   └── logical_diff/        # Deduplicated SQL UPSERT delta T0 -> T2
├── wal_archive/             # Active PostgreSQL archive_command destination
├── logs/                    # postgresql.conf backup, execution & restore logs
├── metrics/
│   ├── comparison.csv       # Machine-readable benchmark metrics
│   ├── comparison_en.md     # Markdown summary tables
│   ├── wal_manifest.json    # WAL segment range & row count metadata
│   └── verification_report.txt
└── scripts/
    ├── _common.ps1
    ├── init_uni_db.ps1
    ├── setup_wal_archiving.ps1
    ├── verify_wal_archiving.ps1
    ├── simulate_batch1.sql
    ├── simulate_batch2.sql
    ├── cleanup_batches.sql
    ├── run_member3_backups.ps1
    └── verify_backup_chain.ps1
```

---

## 3. Step-by-Step Procedure

### Step 1: Enable & Verify WAL Archiving (Administrator Privilege Required for Service Restart)

1. Run `scripts\setup_wal_archiving.ps1`:
   - Backs up `C:\Program Files\PostgreSQL\16\data\postgresql.conf` into `logs\`.
   - Grants Modify permission on `wal_archive\` to `NT AUTHORITY\NetworkService`.
   - Sets `wal_level = replica`, `archive_mode = on`, and `archive_command = 'copy /B /Y "%p" "D:\\DMS_011968116202\\incremental_differential_backup\\wal_archive\\%f" >NUL'`.
   - Restarts `postgresql-x64-16` (or reloads config if `archive_mode` was already `on`).
2. Run `scripts\verify_wal_archiving.ps1`:
   - Triggers `CHECKPOINT;` and `SELECT pg_switch_wal();`.
   - Confirms the switched WAL file lands in `wal_archive\` and `pg_stat_archiver.failed_count` remains `0`.

`[Screenshot placeholder: evidence/01_wal_archiving_config_and_pg_stat_archiver.jpg - Terminal showing SHOW wal_level/archive_mode/archive_command, pg_switch_wal(), and pg_stat_archiver with failed_count = 0]`

### Step 2: Capture T0 Baselines & Execute Workload Batches (`run_member3_backups.ps1`)

1. Record initial table counts (**T0**: `1,000,000` rows across 5 tables).
2. Capture **Approach B Logical Full** (`pg_dump -F c`) and **Approach A Physical Base** (`pg_basebackup -F p -X stream`, verified via `pg_verifybackup`).
3. Apply **Batch 1** (`scripts\simulate_batch1.sql`):
   - `INSERT` 500 students (`100001..100500`), 2,500 enrollments (`1000001..1002500`), 2,500 grades (`1000001..1002500`).
   - `UPDATE` 500 existing student emails (`101..600`).
   - Capture **Physical Inc 1** (`CHECKPOINT; SELECT pg_switch_wal();` -> archived WAL segments `T0 -> T1`) and **Logical Inc 1** (`inc1_delta.sql`, 6,000 changed rows).
4. Apply **Batch 2** (`scripts\simulate_batch2.sql`):
   - `INSERT` 500 students (`100501..101000`), 2,500 enrollments (`1002501..1005000`), 2,000 grades (`1002501..1004500`).
   - `UPDATE` 500 students (`101..350` overlapping Batch 1 + `601..850`) and 500 Batch-1 grades (`1000001..1000500`).
   - Capture **Physical Inc 2** (WAL `T1 -> T2`), **Physical Differential** (cumulative WAL `T0 -> T2`), **Logical Inc 2** (`inc2_delta.sql`, 6,000 changed rows), and **Logical Differential** (`diff_delta.sql`, 11,250 deduplicated unique rows).

`[Screenshot placeholder: evidence/02_batch_execution_and_row_counts.jpg - PowerShell benchmark output showing T0, T1, and T2 row counts]`

`[Screenshot placeholder: evidence/03_backup_artifacts_and_wal_segments.jpg - Terminal listing base_ref, wal_archive segments, and logical delta SQL files with sizes]`

### Step 3: Verify Backup Chain Integrity & Isolated Restore (`verify_backup_chain.ps1`)

1. **Approach A Verification:**
   - Validate `backups\base_ref\backup_manifest` with `pg_verifybackup`.
   - Confirm WAL filenames across `physical_inc1`, `physical_inc2`, and `physical_diff` form an unbroken sequence with zero missing segments (`16,777,216` bytes each).
   - Restore `base_ref` + archived WALs into an isolated temporary cluster (`restore_verify_cluster\`, port `5433`, `recovery.signal` + `restore_command`), wait for promotion (`pg_is_in_recovery() = f`), verify T2 row counts (`1,010,500`) and updated sample records, then shut down and remove the temporary cluster.
2. **Approach B Verification:**
   - Check `pg_restore -l` TOC on `uni_full_ref.backup`.
   - Restore into temporary database `uni_m3_verify` and verify **both** recovery paths:
     - `Full + Differential` (`diff_delta.sql`)
     - `Full + Inc 1 + Inc 2` (`inc1_delta.sql` + `inc2_delta.sql`)
   - Confirm exact parity with live `uni` counts and sample records, then drop `uni_m3_verify`.

`[Screenshot placeholder: evidence/04_wal_continuity_and_physical_restore_verify.jpg - Output of verify_backup_chain.ps1 showing pg_verifybackup PASS, continuous WAL chain, and temporary port 5433 recovery PASS]`

`[Screenshot placeholder: evidence/05_logical_restore_verify.jpg - Output showing Full + Diff and Full + Inc1 + Inc2 restored into uni_m3_verify matching live database]`

### Step 4: Optional Cleanup to Initial State

To revert the live `uni` database back to Member 1's exact `1,000,000`-row baseline without dropping or truncating tables, run `scripts\cleanup_batches.sql`.

---

## 4. Measured Results & Comparison

*(The table below is automatically populated when `scripts\run_member3_backups.ps1` runs.)*

<!-- AUTO_RESULTS_START -->
### 1. Database Row Counts Across Batches

| Stage | departments | courses | students | enrollments | grades | Total Rows |
|---|---:|---:|---:|---:|---:|---:|
| T0 (Initial Baseline) | 5 | 200 | 49000 | 490000 | 460795 | 1000000 |
| T1 (After Batch 1) | 5 | 200 | 49500 | 492500 | 463295 | 1005500 |
| T2 (After Batch 2) | 5 | 200 | 50000 | 495000 | 465295 | 1010500 |

### 2. Backup Comparison Metrics (Approaches A & B)

| Backup Type | Scope | Execution Time (s) | Size (MB) | % of Full Backup Size | Notes |
|---|---|---:|---:|---:|---|
| Full Backup (Member 2 Ref, pg_dump -F c) | Database uni (1,000,000 rows, PG 19 reference) | 4.631 - 10.330 | 4.803 | 100.00% | Recorded by Member 2 (5,035,852 bytes, gzip custom format) |
| Full Backup (Approach B Ref, pg_dump -F c) | Database uni T0 (1000000 rows) | 2.450 | 4.808 | 100.00% | Baseline for Approach B (2,450 ms, 5,041,778 bytes, gzip) |
| Logical Incremental 1 (Approach B) | Batch 1 delta T0 -> T1 (6000 rows) | 0.610 | 1.540 | 32.03% | SQL UPSERT delta (610 ms; gzip=42.65 KB / 0.87% of pg_dump) |
| Logical Incremental 2 (Approach B) | Batch 2 delta T1 -> T2 (6000 rows) | 0.561 | 1.540 | 32.03% | SQL UPSERT delta (561 ms; gzip=43.07 KB / 0.87% of pg_dump) |
| Logical Differential (Approach B) | Cumulative T0 -> T2 (11250 unique rows) | 0.678 | 2.906 | 60.45% | Deduplicated 750 overlapping rows (678 ms; gzip=77.11 KB / 1.57%) |
| Full Base (Approach A Ref, pg_basebackup -F p) | Entire PG 16.15 cluster T0 | 12.077 | 260.220 | 100.00% | Baseline for Approach A (12,077 ms, plain + streamed WAL, verified; entire cluster) |
| Physical Incremental 1 (Approach A, WAL) | WAL T0 -> T1 (1 segment(s)) | 1.326 | 16.000 | 6.15% | Segments: 00000001000000000000003C (1,326 ms; 16 MB fixed WAL granularity) |
| Physical Incremental 2 (Approach A, WAL) | WAL T1 -> T2 (1 segment(s)) | 1.178 | 16.000 | 6.15% | Segments: 00000001000000000000003D (1,178 ms; 16 MB fixed WAL granularity) |
| Physical Differential (Approach A, WAL) | Cumulative WAL T0 -> T2 (2 segment(s)) | 0.021 | 32.000 | 12.30% | Segments: 00000001000000000000003C 00000001000000000000003D (21 ms; PG 16 replays full WAL chain T0->T2) |
<!-- AUTO_RESULTS_END -->

`[Screenshot placeholder: evidence/06_comparison_metrics_table.jpg - Rendered comparison.csv / comparison_en.md metrics table]`

---

## 5. Pros & Cons Analysis (Full vs Differential vs Incremental)

### 5.1 Strategy Comparison

| Dimension | Full Backup | Differential Backup (`T0 -> T2`) | Incremental Backup (`T0 -> T1`, `T1 -> T2`) |
|---|---|---|---|
| **What is backed up** | Entire database/cluster at a point in time | All changes since the **last Full Backup** | Only changes since the **previous backup** (Full or Incremental) |
| **Backup time & storage per run** | Highest (repeats all unchanged rows/blocks every run) | Medium (grows cumulatively over the cycle until next Full) | Lowest per run (captures only one batch interval) |
| **Restore speed & complexity** | Fastest & simplest (1 artifact) | Fast (requires **2 steps**: Last Full + Latest Differential) | Slowest / highest dependency risk (requires **Full + Inc1 + Inc2 + ...** in strict order) |
| **Failure impact on chain** | Independent; each Full is self-contained | Losing an older Differential does not break newer Differentials | Losing or corrupting any single Incremental breaks all subsequent Incrementals |

### 5.2 Physical (WAL Archiving) vs. Logical Delta in PostgreSQL 16.15

1. **Approach A — Physical (`pg_basebackup` + WAL Archiving):**
   - **Strengths:** Captures *all* cluster changes automatically (DDL, DML, sequences, indexes) without requiring `updated_at` timestamp columns in the schema; enables Point-in-Time Recovery (PITR) to any transaction/LSN.
   - **Limitations in PostgreSQL 16:** Because block-level `pg_basebackup --incremental` / `pg_combinebackup` require PostgreSQL 17+, PostgreSQL 16 uses fixed **16 MB WAL segments**. For small batch workloads, even a few thousand changed rows consume at least one full 16 MB WAL file per switch (unless compressed), and a Physical Differential still requires replaying the entire WAL sequence from `T0` to `T2` (`Inc1 + Inc2`).
2. **Approach B — Logical Delta (PK / Change-Set Extraction):**
   - **Strengths:** Produces compact, human-readable SQL deltas (`1.540 MB` plain SQL / `42.65 KB` gzipped for 6,000 rows vs. `4.808 MB` gzipped `pg_dump`). Crucially, when Batch 2 updates rows already modified in Batch 1 (750 overlapping rows in our experiment), **Logical Differential deduplicates them** (`11,250` rows instead of `12,000`, `2.906 MB` plain / `77.11 KB` gzipped vs. `3.080 MB` plain / `85.71 KB` combined), demonstrating why Logical Differential is smaller than `Inc 1 + Inc 2`.
   - **Limitations:** Requires deterministic change tracking (PK ranges, timestamp columns, or audit triggers/logical replication slots) and cannot automatically capture arbitrary schema DDL changes or restore a cluster to an arbitrary timestamp without custom tooling.

### 5.3 Recommended Production Policy (Summary for Slides)

- **Daily / Periodic Full Backup** (`pg_basebackup` weekly + `pg_dump` logical snapshot for portability).
- **Continuous WAL Archiving** (or **Hourly Incremental** deltas during peak business hours) for minimal RPO (near-zero data loss).
- **Daily Differential** (or consolidated base checkpoints) to bound RTO and shorten recovery chains before the next Full Backup.
