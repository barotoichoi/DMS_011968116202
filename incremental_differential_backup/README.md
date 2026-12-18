# Member 3 — Incremental & Differential Backup (`incremental_differential_backup`)

Quick guide to run Phase 2 scripts on **PostgreSQL 16.15 (Windows 11)** targeting database **`uni`** (leaving existing `postgres` untouched).

## Prerequisites
- PostgreSQL 16.15 tools at `C:\Program Files\PostgreSQL\16\bin\`.
- Set password in the current PowerShell session (never commit passwords to Git):
  ```powershell
  $sec = Read-Host "Nhap mat khau postgres" -AsSecureString
  $env:PGPASSWORD = [System.Net.NetworkCredential]::new("", $sec).Password
  ```
  *(Or simply omit setting `$env:PGPASSWORD` — each script will securely prompt you at runtime.)*

## Execution Order
1. **Configure WAL archiving** (run in **Administrator** PowerShell if `archive_mode` needs a service restart):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\setup_wal_archiving.ps1
   ```
2. **Verify WAL archiving (`pg_switch_wal()` & `pg_stat_archiver`)**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\verify_wal_archiving.ps1
   ```
3. **Create database `uni` & import Member 1 sample dataset (1,000,000 rows)**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\init_uni_db.ps1
   ```
4. **Run full benchmark (Approach A + Approach B, Batch 1 + Batch 2)**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\run_member3_backups.ps1
   ```
5. **Verify WAL chain continuity & isolated restore tests (port 5433 + `uni_m3_verify`)**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\verify_backup_chain.ps1
   ```
6. **(Optional) Revert `uni` back to Member 1's 1,000,000-row baseline**:
   ```powershell
   & "C:\Program Files\PostgreSQL\16\bin\psql.exe" -U postgres -h localhost -p 5432 -d uni -f .\scripts\cleanup_batches.sql
   ```
