# Member 3 - Backup Performance & Size Comparison

Generated: 2026-12-18 19:15:06 (PostgreSQL 16.15, Windows 11, database `uni`)

## 1. Database Row Counts Across Batches

| Stage | departments | courses | students | enrollments | grades | Total Rows |
|---|---:|---:|---:|---:|---:|---:|
| T0 (Initial Baseline) | 5 | 200 | 49000 | 490000 | 460795 | 1000000 |
| T1 (After Batch 1) | 5 | 200 | 49500 | 492500 | 463295 | 1005500 |
| T2 (After Batch 2) | 5 | 200 | 50000 | 495000 | 465295 | 1010500 |

## 2. Backup Comparison Metrics (Approaches A & B)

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
