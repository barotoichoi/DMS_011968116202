# TV4 · PostgreSQL 19 PITR with .NET 10

This Windows console project uses Member 2's PostgreSQL custom archive of the **uni** database to prepare an isolated test cluster. It captures a new physical base backup and WAL history for a point-in-time recovery experiment. It cannot replay changes made on the original server after the logical dump.

## Run

From the repository root, open the `PITR` folder. The [Vietnamese guide](HUONG_DAN.html) covers the demo and pgAdmin checks.

1. Install the PostgreSQL 19 server tools and the .NET 10 SDK. Use a writable local folder. Restore Npgsql 11.0.0 from the local cache or NuGet.
2. Put exactly one trusted custom-format dump from Member 2 in `Backup/`. The documented name is `uni_full_20261218.backup`.
3. Double-click `CHAY_NHANH.cmd` for an automatic run or `CHAY_TUNG_BUOC.cmd` for a guided run.
4. Review `KetQua/<run>/bao-cao.html`, `minh-chung.txt`, `source.log`, `restored.log` and `recovery.conf.txt`.

The team shares the database archive separately. Place it in `PITR/Backup/` on your machine. The repository-level `Backup/` folder contains Member 2’s documentation.

## Experiment

- Import into a fresh localhost cluster via pg_restore. The tools check for table definitions and data entries for five tables in public and expect student_id 1 and the join keys described in the team's Backup README.
- Create a physical base backup using pg_basebackup, verify it with pg_verifybackup, and keep completed WAL segments in a separate directory.
- Commit a valid email update for student 1. Capture the target using the source server's UTC clock. Commit a second, incorrect update.
- Switch WAL, wait for archival and start a separate cluster with recovery.signal, restore_command, recovery_target_time and recovery_target_action set to promote.
- Confirm that the recovered email is the first updated value. Check the digest of all student rows, row counts in five tables, pending grades and missing references. The source must still contain the second value.

## Command line

Run one of the following commands from the `PITR` directory.

```powershell
dotnet run
dotnet run -- --step
dotnet run -- --file "D:\Backups\uni_full_20261218.backup" --bin "C:\Program Files\PostgreSQL\19\bin"
```

Use `--keep` only when you need the stopped test clusters and WAL for inspection. The default keeps evidence and deletes the generated temporary working directory. Do not commit credentials, backup files, database directories or private logs. Only restore files you trust.

[Member 2 handover](https://github.com/barotoichoi/DMS_011968116202/tree/main/Backup) · [PostgreSQL PITR](https://www.postgresql.org/docs/19/continuous-archiving.html)
