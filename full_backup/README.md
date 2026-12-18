# MEMBER 2 – FULL BACKUP AND DATA INTEGRITY VERIFICATION

## 1. Overview

This section is responsible for implementing and testing the PostgreSQL Full Backup procedure.

The Full Backup is performed at a defined milestone before executing data-changing transactions.

The main objectives are:

- Create a complete database backup.
- Record backup execution time and file size.
- Verify that the backup archive is readable.
- Restore the database from the backup.
- Simulate a data-changing transaction.
- Recover the database to its previous state.
- Verify data integrity after recovery.

**Important:** The original database must remain unchanged during the recovery experiments. All testing operations are performed on separate test databases.

---

## 2. System Environment

| Item | Configuration |
|---|---|
| DBMS | PostgreSQL 19 |
| Operating System | Windows 11 |
| Host | localhost |
| Port | 5432 |
| PostgreSQL user | postgres |
| Original database | uni |
| First restore database | uni_restore_test |
| Milestone test database | uni_milestone_test |
| Backup format | Custom |
| Backup directory | C:\DB_Backup |
| Backup filename | uni_full_20261218.backup |

PostgreSQL executable directory:

```text
C:\Program Files\PostgreSQL\19\bin\
```

---

## 3. Database Initial State

Before creating the Full Backup, the original database was checked to establish its initial state.

The database contains five main tables.

| Table | Number of records |
|---|---:|
| departments | 5 |
| courses | 200 |
| students | 49,000 |
| enrollments | 490,000 |
| grades | 460,795 |
| **Total** | **1,000,000** |

Additional information:

- Pending grades: 29,205
- Invalid references: 0

This initial state is used as the reference for subsequent backup and recovery tests.

---

## 4. Full Backup Strategy

### 4.1. Backup Milestone

The backup is performed at a defined milestone before data-changing transactions.

The procedure is:

1. Initialize the original database.
2. Verify the initial database contents.
3. Perform a Full Backup.
4. Record backup time and file size.
5. Verify the backup archive.
6. Execute data-changing transactions in a separate test database.
7. Restore the database from the Full Backup.
8. Verify that the original state has been recovered.

This approach allows the team to demonstrate recovery to a known state before subsequent transactions.

### 4.2. Backup Command

Open PowerShell and execute:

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

Command explanation:

| Parameter | Description |
|---|---|
| `-U postgres` | PostgreSQL username |
| `-h localhost` | Database server address |
| `-p 5432` | PostgreSQL port |
| `-F c` | Custom backup format |
| `-v` | Verbose output |
| `-f` | Output backup file |
| `uni` | Source database |

An exit code of `0` indicates successful execution.

### 4.3. Backup Performance Results

Recorded experimental results:

| Measurement | Result |
|---|---:|
| First backup execution | 10.3304653 seconds |
| Second backup execution | 4.630721 seconds |
| Initial backup file size | 5,035,852 bytes |
| Initial backup file size (approximately) | 4.80 MB |
| Backup exit code | 0 |

The execution time may vary between runs because of operating system and disk caching.

The two execution times are separate measurements and should not be treated as identical conditions.

---

## 5. Backup Archive Verification

After creating the backup, verify that PostgreSQL can read its archive structure.

Execute:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\pg_restore.exe" `
    -l "C:\DB_Backup\uni_full_20261218.backup"
```

The archive listing should contain:

- Database tables
- Table data
- Views
- Primary keys
- Foreign keys
- Unique constraints
- Indexes

The verification result showed:

- Archive format: CUSTOM
- Compression: gzip
- TOC entries: 32
- PostgreSQL dump version: 19.0

The archive listing command completed successfully.

**Note:** `pg_restore -l` verifies that the archive catalog can be read. A successful actual restore is also required to demonstrate that the backup is usable.

---

## 6. Initial Restore Test

A separate database named `uni_restore_test` was used for the first restore test.

Restore command:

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

Recorded results:

| Measurement | Result |
|---|---:|
| Restore exit code | 0 |
| Restore time | 6.934736 seconds |

The tables, data, views, constraints, foreign keys, and indexes were successfully restored.

### 6.1. Verify Restored Record Counts

Execute:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\psql.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    -d uni_restore_test `
    -c "SELECT 'departments' AS table_name, COUNT(*) AS total FROM departments UNION ALL SELECT 'students', COUNT(*) FROM students UNION ALL SELECT 'courses', COUNT(*) FROM courses UNION ALL SELECT 'enrollments', COUNT(*) FROM enrollments UNION ALL SELECT 'grades', COUNT(*) FROM grades;"
```

Expected results:

| Table | Expected records |
|---|---:|
| departments | 5 |
| students | 49,000 |
| courses | 200 |
| enrollments | 490,000 |
| grades | 460,795 |

---

## 7. Milestone Recovery Experiment

A second test database named `uni_milestone_test` was used to demonstrate recovery after a data-changing transaction.

### 7.1. Create the Test Database

```powershell
& "C:\Program Files\PostgreSQL\19\bin\createdb.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    uni_milestone_test
```

### 7.2. Restore the Full Backup

```powershell
$restorePath = "C:\DB_Backup\uni_full_20261218.backup"

$restoreTime = Measure-Command {
    & "C:\Program Files\PostgreSQL\19\bin\pg_restore.exe" `
        -U postgres `
        -h localhost `
        -p 5432 `
        -d uni_milestone_test `
        -v `
        $restorePath

    $restoreExitCode = $LASTEXITCODE
}

Write-Host "Restore exit code: $restoreExitCode"
Write-Host "Restore time: $($restoreTime.TotalSeconds) seconds"
```

The first milestone restore completed successfully.

Recorded result:

- Restore exit code: 0
- Restore time: 6.2888414 seconds

### 7.3. Verify the Original Email

Before performing the UPDATE, the original email was checked.

```sql
SELECT student_id, email
FROM students
WHERE student_id = 1;
```

Original result:

```text
student_id | email
-----------+---------------------
1          | sv1@student.example
```

### 7.4. Simulate a Data-Changing Transaction

Execute the following UPDATE in `uni_milestone_test`:

```sql
UPDATE students
SET email = 'milestone_test@example.com'
WHERE student_id = 1;
```

Expected result:

```text
UPDATE 1
```

Verify the changed data:

```sql
SELECT student_id, email
FROM students
WHERE student_id = 1;
```

Expected result:

```text
student_id | email
-----------+-----------------------------
1          | milestone_test@example.com
```

The test database now contains a change made after the backup milestone.

### 7.5. Recover the Database

To simulate recovery, recreate the test database.

**Warning:** The following command deletes the test database and all its contents. Never execute it against the original database `uni`.

Delete the test database:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\dropdb.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    uni_milestone_test
```

Create it again:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\createdb.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    uni_milestone_test
```

Restore the original Full Backup:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\pg_restore.exe" `
    -U postgres `
    -h localhost `
    -p 5432 `
    -d uni_milestone_test `
    -v `
    "C:\DB_Backup\uni_full_20261218.backup"
```

The recovery operation completed successfully with exit code `0`.

### 7.6. Verify Recovered Data

Execute:

```sql
SELECT student_id, email
FROM students
WHERE student_id = 1;
```

Recovered result:

```text
student_id | email
-----------+---------------------
1          | sv1@student.example
```

The email returned to its original value.

This confirms that the Full Backup can recover the database to the state captured before the UPDATE transaction.

---

## 8. Data Integrity Verification After Recovery

After recovery, the record counts were checked again.

### 8.1. Verify Table Record Counts

Execute:

```sql
SELECT
    (SELECT COUNT(*) FROM departments) AS departments,
    (SELECT COUNT(*) FROM courses) AS courses,
    (SELECT COUNT(*) FROM students) AS students,
    (SELECT COUNT(*) FROM enrollments) AS enrollments,
    (SELECT COUNT(*) FROM grades) AS grades,
    (SELECT COUNT(*)
        FROM enrollments e
        WHERE NOT EXISTS (
            SELECT 1
            FROM grades g
            WHERE g.enrollment_id = e.enrollment_id
        )
    ) AS pending_grades;
```

Actual results:

| Metric | Result |
|---|---:|
| departments | 5 |
| courses | 200 |
| students | 49,000 |
| enrollments | 490,000 |
| grades | 460,795 |
| pending_grades | 29,205 |

Total records: 1,000,000.

### 8.2. Verify Invalid References

Execute:

```sql
SELECT
    (SELECT COUNT(*)
     FROM courses c
     LEFT JOIN departments d
       ON c.department_id = d.department_id
     WHERE d.department_id IS NULL)
    +
    (SELECT COUNT(*)
     FROM students s
     LEFT JOIN departments d
       ON s.department_id = d.department_id
     WHERE d.department_id IS NULL)
    +
    (SELECT COUNT(*)
     FROM enrollments e
     LEFT JOIN students s
       ON e.student_id = s.student_id
     WHERE s.student_id IS NULL)
    +
    (SELECT COUNT(*)
     FROM enrollments e
     LEFT JOIN courses c
       ON e.course_id = c.course_id
     WHERE c.course_id IS NULL)
    +
    (SELECT COUNT(*)
     FROM grades g
     LEFT JOIN enrollments e
       ON g.enrollment_id = e.enrollment_id
     WHERE e.enrollment_id IS NULL)
    AS invalid_references;
```

Actual result:

```text
invalid_references
------------------
0
```

No invalid references were found in the checked relationships.

---

## 9. Evidence Screenshots

All experimental screenshots are stored in the `Evidence` directory.

| No. | Filename | Description |
|---:|---|---|
| 01 | `01_original_database_check.png` | Original database validation |
| 02 | `02_full_backup_command.png` | Full Backup command |
| 03 | `03_full_backup_result.png` | Backup execution result |
| 04 | `04_backup_file_properties.png` | Backup file size |
| 05 | `05_backup_archive_verification.png` | Archive verification |
| 06 | `06_restore_result.png` | Initial restore result |
| 07 | `07_restored_row_counts.png` | Restored record counts |
| 08 | `08_restore_integrity_check.png` | Initial integrity check |
| 09 | `09_milestone_restore.png` | Milestone restore |
| 10 | `10_milestone_update.png` | Data-changing UPDATE |
| 11 | `11_milestone_recovery.png` | Recovery after UPDATE |
| 12 | `12_milestone_integrity.png` | Final integrity verification |

Directory structure:

---

## 10. Handover Instructions for Other Team Members

The following information is provided for subsequent team members.

### 10.1. Available Resources

- Original database setup scripts should be obtained from the project's database setup section.
- The Full Backup file is named `uni_full_20261218.backup`.
- Experimental screenshots are available in the `Evidence` directory.
- The PostgreSQL Full Backup and Restore commands are documented in this README.

### 10.2. Important Database Information

| Database | Purpose |
|---|---|
| `uni` | Original database |
| `uni_restore_test` | Initial restore test |
| `uni_milestone_test` | Milestone and recovery experiment |

These databases currently exist only on the machine where the experiments were performed. Cloning the GitHub repository does not automatically create them.

The backup file is stored locally at:

```text
C:\DB_Backup\uni_full_20261218.backup
```

It is not automatically included in the GitHub repository.

If another team member needs the actual backup file, it must be shared separately through the team's approved file-sharing service.

### 10.3. Important Notes

- Do not perform experimental UPDATE, DELETE, or DROP operations on the original database.
- Always use a separate test database for recovery experiments.
- Confirm the database name before executing `dropdb`.
- Do not assume that a local database or backup file is available on another team member's computer.
- Other members can reuse the backup and restore procedures without repeating the entire initial setup, provided they have the required database and backup files.

---

## 11. Conclusion

The PostgreSQL Full Backup and Recovery procedure was successfully implemented and tested.

The backup archive was readable, the database was restored successfully, and the milestone experiment demonstrated that data could be recovered to its previous state after a data-changing transaction.

After recovery:

- Total records: 1,000,000
- Pending grades: 29,205
- Invalid references: 0
- Original student email successfully recovered.

The results demonstrate that the Full Backup can be used as a recovery point for the tested database state.

**Member 2's Full Backup and Data Integrity Verification tasks are completed.**
