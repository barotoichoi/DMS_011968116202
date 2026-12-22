# MEMBER 2 – FULL BACKUP AND DATA INTEGRITY VERIFICATION

## 1. Overview

This document describes the Full Backup and Data Integrity Verification tasks completed by Member 2 for the PostgreSQL Database Backup and Recovery project.

The main objectives are:

- Perform a Full Backup of the `uni` database before data-changing transactions.
- Record the backup execution time and backup file size.
- Verify that the backup archive is valid and readable.
- Restore the backup into a separate test database.
- Simulate a data-changing transaction and recover the original data from the backup.
- Verify the restored database by checking row counts and data relationships.

**Important:** All backup and recovery experiments described in this document were performed using separate test databases where appropriate. The original `uni` database was not modified during the milestone recovery experiment.

## 2. System Environment

| Item | Configuration |
|---|---|
| Operating System | Windows 11 |
| DBMS | PostgreSQL 19 |
| Database | `uni` |
| Database Host | `localhost` |
| Port | `5432` |
| PostgreSQL User | `postgres` |
| Backup Format | Custom (`-F c`) |
| Backup Compression | gzip |
| Backup Tool | `pg_dump` |
| Restore Tool | `pg_restore` |

### PostgreSQL Installation Path

```text
C:\Program Files\PostgreSQL\19\bin\
```

### Backup Location

```text
C:\DB_Backup\uni_full_20261218.backup
```

The backup file is stored locally and is not included in this GitHub folder because it is a database backup file. If another member needs to perform a restore, the actual `.backup` file must be shared separately.

## 3. Initial Database State

Before performing the Full Backup, the original database was checked to record its initial state.

### Initial Row Counts

| Table | Number of Rows |
|---|---:|
| departments | 5 |
| courses | 200 |
| students | 49,000 |
| enrollments | 490,000 |
| grades | 460,795 |
| **Total** | **1,000,000** |

Additional validation results:

- Pending grades: 29,205
- Invalid references in the checked relationships: 0
- Initial validation result: Passed

The original student record used in the milestone experiment was:

```text
student_id = 1
email = sv1@student.example
```

These values represent the database state before the recovery experiment.

## 4. Full Backup Strategy and Execution

### 4.1 Backup Strategy

A milestone-based Full Backup strategy was used.

The Full Backup was performed before executing the data-changing transaction. This ensured that a backup of the original database state was available for the recovery experiment.

The backup was created using PostgreSQL's `pg_dump` utility in Custom format.

### 4.2 Backup Command

A reusable PowerShell script implementing this procedure (including `ddMMyy_HHmm` filenames saved to `full_backup\backup_file`, `pg_restore -l` archive verification, size/time logging, and retention keeping only the 5 most recent backups) is provided in [`full_backup.ps1`](full_backup.ps1). Run it from PowerShell with `.\full_backup\full_backup.ps1` (use `-KeepCount` to change how many backups to keep, or `0` to disable cleanup; use `-OutputDir` to save elsewhere).

Or open PowerShell and execute manually:

```powershell
$backupPath = "C:\DB_Backup\uni_full_20261218.backup"

$elapsed = Measure-Command {
    & "C:\Program Files\PostgreSQL\19\bin\pg_dump.exe" `
        -U postgres `
        -h localhost `
        -p 5432 `
        -F c `
        -v `
        -f $backupPath `
        uni

    $dumpExitCode = $LASTEXITCODE
}

Write-Host "================================"
Write-Host "FULL BACKUP RESULT"
Write-Host "================================"
Write-Host "Backup exit code: $dumpExitCode"
Write-Host "Backup time: $($elapsed.TotalSeconds) seconds"
```

If the backup directory does not exist, create it first:

```powershell
New-Item -ItemType Directory -Force -Path "C:\DB_Backup"
```

The command parameters are:

| Parameter | Description |
|---|---|
| `-U postgres` | PostgreSQL username |
| `-h localhost` | Database server address |
| `-p 5432` | PostgreSQL port |
| `-F c` | Create a Custom-format backup |
| `-v` | Display detailed backup information |
| `-f` | Specify the output backup file |
| `uni` | Source database name |

### 4.3 Recorded Backup Results

The backup operation was executed successfully.

| Measurement | Recorded Result |
|---|---:|
| First backup execution time | 10.3304653 seconds |
| Second backup execution time | 4.630721 seconds |
| Backup file size | 5,035,852 bytes |
| Approximate file size | 4.80 MB |
| Backup exit code | 0 |

**Note:** The two execution times were recorded from separate backup runs. Execution time may vary depending on system load, disk activity, and operating system cache.

An exit code of `0` indicates that the backup command completed successfully.

## 5. Backup Archive Verification

After creating the backup, the archive was checked using `pg_restore -l`.

### Verification Command

```powershell
& "C:\Program Files\PostgreSQL\19\bin\pg_restore.exe" `
    -l "C:\DB_Backup\uni_full_20261218.backup"
```

### Verification Results

The archive was successfully opened and its contents were listed.

| Property | Result |
|---|---|
| Archive Format | CUSTOM |
| Compression | gzip |
| TOC Entries | 32 |
| Archive Format Version | 1.16-0 |
| Dumped by PostgreSQL | 19.0 |

The archive contains database objects and data entries, including:

- Five tables
- Five table data entries
- The `bang_diem` view
- Constraints
- Foreign keys
- Indexes

This confirms that the backup archive is readable and contains the expected database objects.

However, listing the archive alone does not prove that the database can be restored. A separate restore test is required.

## 6. Initial Restore Test

To verify that the backup can be used, it was restored into a separate database named `uni_restore_test`.

**Important:** The target database must exist before using the restore command below. It should also be empty to avoid conflicts with existing objects.

### Step 1: Create the Test Database

Run this command only if `uni_restore_test` does not already exist:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\createdb.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    uni_restore_test
```

### Step 2: Restore the Backup

```powershell
$restorePath = "C:\DB_Backup\uni_full_20261218.backup"

$restoreTime = Measure-Command {
    & "C:\Program Files\PostgreSQL\19\bin\pg_restore.exe" `
        -U postgres `
        -h localhost `
        -p 5432 `
        -d uni_restore_test `
        -v `
        $restorePath

    $restoreExitCode = $LASTEXITCODE
}

Write-Host "Restore exit code: $restoreExitCode"
Write-Host "Restore time: $($restoreTime.TotalSeconds) seconds"
```

### Step 3: Recorded Restore Results

| Measurement | Result |
|---|---:|
| Restore exit code | 0 |
| Restore execution time | 6.934736 seconds |

The restore operation completed successfully.

The restored database can then be checked using pgAdmin or `psql`.

## 7. Milestone Recovery Experiment

This experiment demonstrates how the Full Backup can be used to recover the database after a data-changing transaction.

### 7.1 Prepare a Separate Recovery Test Database

A separate database named `uni_milestone_test` was created for this experiment.

The Full Backup was restored into this database before executing the test transaction.

If the database does not exist, create it first:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\createdb.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    uni_milestone_test
```

Restore the backup:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\pg_restore.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    -d uni_milestone_test `
    -v `
    "C:\DB_Backup\uni_full_20261218.backup"
```

The restore completed successfully.

Recorded restore time: 6.2888414 seconds.

### 7.2 Simulate a Data-Changing Transaction

The following SQL statement was executed in `uni_milestone_test`:

```sql
UPDATE students
SET email = 'milestone_test@example.com'
WHERE student_id = 1;
```

The result was:

```text
UPDATE 1
```

The record was checked after the update:

```sql
SELECT student_id, email
FROM students
WHERE student_id = 1;
```

The email had changed to:

```text
milestone_test@example.com
```

This confirmed that the test transaction had modified the data.

### 7.3 Recover the Original Data

To simulate recovery, the test database was recreated and the original Full Backup was restored again.

**Warning:** The following operation deletes the existing `uni_milestone_test` database. Do not execute it against the original `uni` database.

First, connect to another database such as `postgres` and remove the test database:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\dropdb.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    uni_milestone_test
```

Create the empty test database again:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\createdb.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    uni_milestone_test
```

Restore the original backup:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\pg_restore.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    -d uni_milestone_test `
    -v `
    "C:\DB_Backup\uni_full_20261218.backup"
```

### 7.4 Verify the Recovered Record

Execute:

```sql
SELECT student_id, email
FROM students
WHERE student_id = 1;
```

The recovered result was:

```text
student_id = 1
email = sv1@student.example
```

The original email was restored successfully.

This demonstrates that the Full Backup can recover the database state captured before the data-changing transaction.

## 8. Data Integrity Verification After Recovery

After restoring the backup, the database was checked to ensure that the recovered data matched the original database state.

### 8.1 Verify Table Row Counts

Execute the following SQL statements in the restored database:

```sql
SELECT COUNT(*) AS departments_count FROM departments;

SELECT COUNT(*) AS courses_count FROM courses;

SELECT COUNT(*) AS students_count FROM students;

SELECT COUNT(*) AS enrollments_count FROM enrollments;

SELECT COUNT(*) AS grades_count FROM grades;
```

Expected results:

| Table | Expected Rows |
|---|---:|
| departments | 5 |
| courses | 200 |
| students | 49,000 |
| enrollments | 490,000 |
| grades | 460,795 |

### 8.2 Verify Pending Grades

The following query counts enrollments that do not have an associated grade:

```sql
SELECT COUNT(*) AS pending_grades
FROM enrollments e
WHERE NOT EXISTS (
    SELECT 1
    FROM grades g
    WHERE g.enrollment_id = e.enrollment_id
);
```

Expected result:

```text
pending_grades = 29205
```

### 8.3 Verify Invalid References

The following query checks the selected relationships in the database:

```sql
SELECT
    'courses -> departments' AS relationship,
    COUNT(*) AS invalid_count
FROM courses c
LEFT JOIN departments d
    ON c.department_id = d.department_id
WHERE d.department_id IS NULL

UNION ALL

SELECT
    'students -> departments',
    COUNT(*)
FROM students s
LEFT JOIN departments d
    ON s.department_id = d.department_id
WHERE d.department_id IS NULL

UNION ALL

SELECT
    'enrollments -> students',
    COUNT(*)
FROM enrollments e
LEFT JOIN students s
    ON e.student_id = s.student_id
WHERE s.student_id IS NULL

UNION ALL

SELECT
    'enrollments -> courses',
    COUNT(*)
FROM enrollments e
LEFT JOIN courses c
    ON e.course_id = c.course_id
WHERE c.course_id IS NULL

UNION ALL

SELECT
    'grades -> enrollments',
    COUNT(*)
FROM grades g
LEFT JOIN enrollments e
    ON g.enrollment_id = e.enrollment_id
WHERE e.enrollment_id IS NULL;
```

Expected result: all checked relationships should have an `invalid_count` of `0`.

### 8.4 Final Verification Results

| Check | Expected Result |
|---|---|
| departments | 5 rows |
| courses | 200 rows |
| students | 49,000 rows |
| enrollments | 490,000 rows |
| grades | 460,795 rows |
| Pending grades | 29,205 |
| Invalid references in checked relationships | 0 |
| Recovered student email | `sv1@student.example` |

The verification results matched the recorded initial database state.

## 9. Evidence Screenshots

The following screenshots document the backup, archive verification, restore, and recovery process.

| No. | Screenshot | Description |
|---|---|---|
| 01 | `01_original_database_check.jpg` | Initial database state and row counts |
| 02 | `02_full_backup_command.jpg` | Full Backup command |
| 03 | `03_full_backup_result.jpg` | Backup execution result and time |
| 04 | `04_backup_file_properties.jpg` | Backup file properties and size |
| 05 | `05_backup_archive_verification.jpg` | Backup archive listing |
| 06 | `06_restore_result.jpg` | Initial restore result |
| 07 | `07_restored_row_counts.jpg` | Row counts after restoration |
| 08 | `08_restore_integrity_check.jpg` | Data integrity verification |
| 09 | `09_milestone_restore.jpg` | Restore before the milestone experiment |
| 10 | `10_milestone_update.jpg` | Data-changing UPDATE transaction |
| 11 | `11_milestone_recovery.jpg` | Recovery of the original student record |
| 12 | `12_milestone_integrity.jpg` | Final integrity verification |

### Directory Structure

```text
full_backup/
│
├── README.md
├── full_backup.ps1
├── verification.sql
│
└── evidence/
    ├── 01_original_database_check.jpg
    ├── 02_full_backup_command.jpg
    ├── 03_full_backup_result.jpg
    ├── 04_backup_file_properties.jpg
    ├── 05_backup_archive_verification.jpg
    ├── 06_restore_result.jpg
    ├── 07_restored_row_counts.jpg
    ├── 08_restore_integrity_check.jpg
    ├── 09_milestone_restore.jpg
    ├── 10_milestone_update.jpg
    ├── 11_milestone_recovery.jpg
    └── 12_milestone_integrity.jpg
```

## 10. Handover Instructions for Other Members

This section explains how other team members can use Member 2's work.

### 10.1 What Other Members Can Reuse

Other members can refer to this folder for:

- The Full Backup strategy and execution procedure.
- The backup file location and format.
- The recorded backup time and file size.
- The archive verification procedure.
- The restore procedure.
- The milestone recovery experiment.
- The SQL queries used for checking restored data.

### 10.2 What Is Required Before Repeating the Restore

If another member wants to repeat the restore experiment, they need:

1. PostgreSQL installed and running.
2. Access to the PostgreSQL server with a suitable account.
3. The actual backup file `uni_full_20261218.backup`.
4. The PostgreSQL `pg_restore` and `createdb` utilities.
5. A separate, empty target database for restoration.

The backup file is stored locally at:

```text
C:\DB_Backup\uni_full_20261218.backup
```

It is not included in this GitHub folder. Therefore, cloning the repository alone is not sufficient to perform the restore. The backup file must be obtained separately from the member who created it or from the team's shared storage (for example, Member 4 places this file into `PITR/Backup/` before running the PITR experiment).

### 10.3 Important Database Safety Notes

- Do not restore experimental data into the original `uni` database.
- Use a separate test database for recovery experiments.
- Make sure the target database is empty before restoring.
- Do not drop or recreate the original database when following the milestone recovery experiment.
- The recorded execution times and file size are reference results from the original test environment. Other computers may produce different results.
- If the original database schema or data changes later, create a new backup before using it for a new recovery experiment.

### 10.4 Relationship with Other Members' Tasks

Member 2 provides the Full Backup and restore-verification procedure as a reference for the group.

Other members can use the backup and the recorded initial database state when their tasks require a database backup or recovery reference.

They do not need to repeat Member 2's entire experiment unless their own task requires it or they need to verify the backup independently.

## 11. Conclusion

Member 2 successfully performed a Full Backup of the PostgreSQL `uni` database using the Custom format.

The backup archive was verified using `pg_restore -l` and successfully restored into separate test databases.

A data-changing transaction was simulated by updating a student's email address. After restoring the original Full Backup, the original email was recovered successfully.

The final row counts and selected relationship checks matched the recorded initial database state.

Therefore, the experiment demonstrates that the created Full Backup can be used to restore the captured database state and that the restored data passed the documented integrity checks.

**Note:** This task uses `pg_dump` to create a logical backup of the `uni` database. It does not represent a physical backup of the entire PostgreSQL server or cluster.
