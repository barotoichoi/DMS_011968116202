# UniRestore desktop UI

This Windows Forms app provides a simple desktop interface for the existing PITR console workflow. It does not replace the recovery implementation: it starts `PITR/TV4.csproj` as a hidden child process and shows its output, stage progress, and prompts in the UI.

## Run

From the repository root:

```powershell
dotnet run --project .\PITR.UI\PITR.UI.csproj
```

Or run `PITR.UI\run-ui.ps1`.

## Use

1. Choose **Small demo dataset** to use the built-in nine-row scenario, or choose **Use a MySQL backup file** and select a compatible `uni_full_*.sql` dump.
2. Set **MySQL bin folder** to the directory containing `mysqld.exe`, `mysql.exe`, `mysqldump.exe`, and `mysqlbinlog.exe`. The default is the usual MySQL Server 8.0 installation path; use **Find folder** when MySQL was installed elsewhere.
3. Select **Start recovery run**. The UI shows the seven stages and their output.
4. Select **Continue to next step** when prompted. At the recovery-time prompt, enter `HH:mm:ss` in Vietnam local time (UTC+7), or leave it blank to use the suggested time.
5. A successful recovery ends with **Recovery verified** and a `PASS` line in the activity log. The HTML evidence report is created under `PITR/KetQua/`.

Closing the window during an active run asks whether to stop the application and its temporary MySQL processes.
