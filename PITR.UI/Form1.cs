using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;

namespace PITR.UI;

public partial class Form1 : Form
{
    private static readonly Color Ink = Color.FromArgb(27, 48, 53);
    private static readonly Color Muted = Color.FromArgb(111, 130, 133);
    private static readonly Color Teal = Color.FromArgb(21, 125, 103);
    private static readonly Color Canvas = Color.FromArgb(243, 247, 247);
    private static readonly Color Border = Color.FromArgb(222, 231, 231);
    private readonly RadioButton demoChoice = new() { Text = "Small demo dataset", Checked = true, AutoSize = true };
    private readonly RadioButton fileChoice = new() { Text = "Use a MySQL backup file", AutoSize = true };
    private readonly TextBox backupPath = new();
    private readonly TextBox binPath = new();
    private readonly Label selectedFile = new();
    private readonly Button startButton = new();
    private readonly Button sendButton = new();
    private readonly TextBox responseBox = new();
    private readonly Label promptLabel = new();
    private readonly Label statusLabel = new();
    private readonly Label statusDot = new();
    private readonly Label[] stageLabels = new Label[7];
    private readonly RichTextBox logBox = new();
    private readonly ProgressBar progress = new();
    private Process? runner;
    private string pendingPrompt = "";
    private readonly StringBuilder outputTail = new();

    public Form1()
    {
        Text = "UniRestore | MySQL Recovery Lab";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1030, 700);
        Size = new Size(1240, 840);
        BackColor = Canvas;
        Font = new Font("Segoe UI", 9F);
        BuildLayout();
        SetIdleState();
    }

    private void BuildLayout()
    {
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Canvas };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 232));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(shell);
        shell.Controls.Add(BuildSidebar(), 0, 0);

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28, 22, 28, 22), ColumnCount = 1, RowCount = 5, BackColor = Canvas };
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 218));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.Controls.Add(content, 1, 0);
        content.Controls.Add(BuildHeader(), 0, 0);
        content.Controls.Add(BuildInfoStrip(), 0, 1);
        content.Controls.Add(BuildSetupCard(), 0, 2);
        content.Controls.Add(BuildProgressCard(), 0, 3);
        content.Controls.Add(BuildLogCard(), 0, 4);
    }

    private Control BuildSidebar()
    {
        var side = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(17, 43, 49), Padding = new Padding(18, 21, 16, 18) };
        var brand = new Panel { Dock = DockStyle.Top, Height = 75 };
        var mark = new Label { Text = "U", TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, BackColor = Teal, Font = new Font("Segoe UI", 15, FontStyle.Bold), Location = new Point(0, 2), Size = new Size(38, 38) };
        brand.Controls.Add(mark);
        brand.Controls.Add(new Label { Text = "UniRestore", ForeColor = Color.White, Font = new Font("Segoe UI", 13, FontStyle.Bold), Location = new Point(49, 2), AutoSize = true });
        brand.Controls.Add(new Label { Text = "MYSQL RECOVERY LAB", ForeColor = Color.FromArgb(154, 180, 178), Font = new Font("Segoe UI", 7.5F, FontStyle.Bold), Location = new Point(50, 27), AutoSize = true });
        side.Controls.Add(brand);

        var navTitle = new Label { Text = "WORKSPACE", ForeColor = Color.FromArgb(125, 158, 157), Font = new Font("Segoe UI", 8, FontStyle.Bold), Dock = DockStyle.Top, Height = 33, TextAlign = ContentAlignment.MiddleLeft };
        var activeNav = new Label { Text = "◈   Recovery run", ForeColor = Color.White, BackColor = Color.FromArgb(35, 76, 75), Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Dock = DockStyle.Top, Height = 43, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0) };
        var subNav = new Label { Text = "\n  MYSQL 8    /    .NET 10\n  Point-in-time recovery", ForeColor = Color.FromArgb(170, 192, 188), Font = new Font("Segoe UI", 8.5F), Dock = DockStyle.Top, Height = 72, TextAlign = ContentAlignment.MiddleLeft };
        var list = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 300, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(0, 3, 0, 0) };
        string[] stages = { "Start isolated servers", "Check source data", "Create full backup", "Commit valid change", "Simulate bad change", "Choose recovery time", "Restore and verify" };
        for (int i = 0; i < stages.Length; i++)
        {
            stageLabels[i] = new Label { Text = $"○   {i + 1:00}   {stages[i]}", ForeColor = Color.FromArgb(170, 190, 189), Font = new Font("Segoe UI", 8.4F), Width = 190, Height = 37, TextAlign = ContentAlignment.MiddleLeft };
            list.Controls.Add(stageLabels[i]);
        }
        var stageTitle = new Label { Text = "RECOVERY STEPS", ForeColor = Color.FromArgb(125, 158, 157), Font = new Font("Segoe UI", 8, FontStyle.Bold), Dock = DockStyle.Top, Height = 32, TextAlign = ContentAlignment.MiddleLeft };
        var bottom = new Label { Text = "LOCAL LAB MODE\nRuns on temporary local MySQL instances.", ForeColor = Color.FromArgb(148, 174, 172), Font = new Font("Segoe UI", 8), Dock = DockStyle.Bottom, Height = 54 };
        side.Controls.Add(bottom);
        side.Controls.Add(list);
        side.Controls.Add(stageTitle);
        side.Controls.Add(subNav);
        side.Controls.Add(activeNav);
        side.Controls.Add(navTitle);
        side.Controls.Add(brand);
        return side;
    }

    private Control BuildHeader()
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Canvas };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        var titles = new Panel { Dock = DockStyle.Fill };
        titles.Controls.Add(new Label { Text = "Recovery workspace", Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Ink, Location = new Point(0, 0), AutoSize = true });
        titles.Controls.Add(new Label { Text = "A clear, guided way to simulate database recovery.", Font = new Font("Segoe UI", 9.5F), ForeColor = Muted, Location = new Point(2, 42), AutoSize = true });
        row.Controls.Add(titles, 0, 0);
        var status = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(10, 16, 0, 0) };
        statusDot.Text = "●"; statusDot.ForeColor = Color.FromArgb(156, 170, 169); statusDot.AutoSize = true;
        statusLabel.Text = "Ready to configure"; statusLabel.ForeColor = Muted; statusLabel.AutoSize = true;
        status.Controls.Add(statusDot); status.Controls.Add(statusLabel); row.Controls.Add(status, 1, 0);
        return row;
    }

    private Control BuildInfoStrip()
    {
        var strip = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(230, 243, 237), Padding = new Padding(14, 0, 14, 0), Margin = new Padding(0, 0, 0, 10) };
        strip.Controls.Add(new Label { Text = "The simulation uses temporary MySQL servers and leaves your installed database untouched.", ForeColor = Color.FromArgb(63, 111, 95), Font = new Font("Segoe UI", 9), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft });
        strip.Controls.Add(new Label { Text = "Safe lab workflow", ForeColor = Color.FromArgb(28, 91, 73), Font = new Font("Segoe UI", 9, FontStyle.Bold), Dock = DockStyle.Left, Width = 115, TextAlign = ContentAlignment.MiddleLeft });
        strip.Controls.Add(new Label { Text = "✓", ForeColor = Teal, Font = new Font("Segoe UI", 13, FontStyle.Bold), Dock = DockStyle.Left, Width = 28, TextAlign = ContentAlignment.MiddleCenter });
        return strip;
    }

    private Control BuildSetupCard()
    {
        var card = Card();
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 12), ColumnCount = 2, RowCount = 4, BackColor = Color.White };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 43)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.Controls.Add(TitleLabel("Choose a recovery source", 13), 0, 0);
        var runHint = new Label { Text = "The app runs the seven-step PITR workflow and checks the recovered data.", ForeColor = Muted, Font = new Font("Segoe UI", 8.5F), TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };
        grid.Controls.Add(runHint, 1, 0);

        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
        demoChoice.Margin = new Padding(0, 0, 24, 0); fileChoice.Margin = new Padding(0, 0, 0, 0);
        options.Controls.Add(demoChoice); options.Controls.Add(fileChoice); grid.Controls.Add(options, 0, 1); grid.SetColumnSpan(options, 2);

        var fileRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, ColumnStyles = { new ColumnStyle(SizeType.Percent, 100), new ColumnStyle(SizeType.Absolute, 116) } };
        StyleTextBox(backupPath); backupPath.PlaceholderText = "Select a compatible uni_full_*.sql file"; backupPath.Enabled = false;
        var browse = SmallButton("Browse file", false); browse.Click += (_, _) => BrowseSql();
        fileRow.Controls.Add(backupPath, 0, 0); fileRow.Controls.Add(browse, 1, 0); grid.Controls.Add(fileRow, 0, 2); grid.SetColumnSpan(fileRow, 2);

        var binRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, ColumnStyles = { new ColumnStyle(SizeType.Absolute, 110), new ColumnStyle(SizeType.Percent, 100), new ColumnStyle(SizeType.Absolute, 116) } };
        var binLabel = new Label { Text = "MySQL bin folder", ForeColor = Muted, Font = new Font("Segoe UI", 8.5F), TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill };
        var mysqlRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "MySQL");
        var preferred = Path.Combine(mysqlRoot, "MySQL Server 8.4", "bin");
        binPath.Text = File.Exists(Path.Combine(preferred, "mysqld.exe")) ? preferred : Path.Combine(mysqlRoot, "MySQL Server 8.0", "bin");
        StyleTextBox(binPath);
        var binBrowse = SmallButton("Find folder", false); binBrowse.Click += (_, _) => BrowseBin();
        binRow.Controls.Add(binLabel, 0, 0); binRow.Controls.Add(binPath, 1, 0); binRow.Controls.Add(binBrowse, 2, 0);
        grid.Controls.Add(binRow, 0, 3);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(6, 1, 0, 0) };
        startButton.Text = "Start recovery run  →"; startButton.Width = 158; startButton.Height = 34; startButton.FlatStyle = FlatStyle.Flat; startButton.FlatAppearance.BorderSize = 0; startButton.BackColor = Teal; startButton.ForeColor = Color.White; startButton.Font = new Font("Segoe UI", 9, FontStyle.Bold); startButton.Click += async (_, _) => await StartRunAsync();
        actions.Controls.Add(startButton); grid.Controls.Add(actions, 1, 3);

        demoChoice.CheckedChanged += (_, _) => UpdateSourceControls(); fileChoice.CheckedChanged += (_, _) => UpdateSourceControls();
        card.Controls.Add(grid); return card;
    }

    private Control BuildProgressCard()
    {
        var card = Card();
        var inner = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 12, 18, 12), ColumnCount = 2, RowCount = 2 };
        inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); inner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 172));
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 24)); inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        inner.Controls.Add(TitleLabel("Run progress", 11), 0, 0);
        selectedFile.Text = "No run started"; selectedFile.ForeColor = Muted; selectedFile.Font = new Font("Segoe UI", 8.5F); selectedFile.TextAlign = ContentAlignment.MiddleRight; selectedFile.Dock = DockStyle.Fill;
        inner.Controls.Add(selectedFile, 1, 0);
        progress.Dock = DockStyle.Fill; progress.Minimum = 0; progress.Maximum = 7; progress.Value = 0; progress.Style = ProgressBarStyle.Continuous; inner.Controls.Add(progress, 0, 1);
        var stepText = new Label { Text = "0 of 7 stages", ForeColor = Muted, Font = new Font("Segoe UI", 8.5F), TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };
        progress.Tag = stepText; inner.Controls.Add(stepText, 1, 1);
        card.Controls.Add(inner); return card;
    }

    private Control BuildLogCard()
    {
        var card = Card();
        var inner = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 14), ColumnCount = 1, RowCount = 3 };
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        var logTitle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, ColumnStyles = { new ColumnStyle(SizeType.Percent, 100), new ColumnStyle(SizeType.Absolute, 110) } };
        logTitle.Controls.Add(TitleLabel("Activity log", 11), 0, 0);
        var clear = SmallButton("Clear log", false); clear.Click += (_, _) => logBox.Clear(); logTitle.Controls.Add(clear, 1, 0);
        inner.Controls.Add(logTitle, 0, 0);
        logBox.Dock = DockStyle.Fill; logBox.ReadOnly = true; logBox.BorderStyle = BorderStyle.None; logBox.BackColor = Color.FromArgb(248, 250, 250); logBox.ForeColor = Color.FromArgb(47, 67, 69); logBox.Font = new Font("Segoe UI", 9); logBox.DetectUrls = true; logBox.WordWrap = true; logBox.Text = "Choose a source and start a run.\n\nThe log will show server startup, backup creation, the selected recovery time, and verification results.";
        inner.Controls.Add(logBox, 0, 1);
        var responseRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, ColumnStyles = { new ColumnStyle(SizeType.Absolute, 150), new ColumnStyle(SizeType.Percent, 100), new ColumnStyle(SizeType.Absolute, 145) }, Padding = new Padding(0, 8, 0, 0) };
        promptLabel.Text = "Waiting for a step"; promptLabel.ForeColor = Muted; promptLabel.Font = new Font("Segoe UI", 8.5F); promptLabel.TextAlign = ContentAlignment.MiddleLeft; promptLabel.Dock = DockStyle.Fill;
        responseBox.Dock = DockStyle.Fill; StyleTextBox(responseBox); responseBox.PlaceholderText = "Enter recovery time, or leave blank for suggested time"; responseBox.Enabled = false;
        sendButton.Text = "Continue"; sendButton.Dock = DockStyle.Fill; sendButton.Enabled = false; sendButton.FlatStyle = FlatStyle.Flat; sendButton.FlatAppearance.BorderColor = Border; sendButton.BackColor = Color.White; sendButton.ForeColor = Ink; sendButton.Click += (_, _) => SendResponse();
        responseRow.Controls.Add(promptLabel, 0, 0); responseRow.Controls.Add(responseBox, 1, 0); responseRow.Controls.Add(sendButton, 2, 0);
        inner.Controls.Add(responseRow, 0, 2); card.Controls.Add(inner); return card;
    }

    private static Panel Card() => new SurfaceCard { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(1) };
    private static Label TitleLabel(string text, float size) => new() { Text = text, Font = new Font("Segoe UI", size, FontStyle.Bold), ForeColor = Ink, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private static void StyleTextBox(TextBox box) { box.BorderStyle = BorderStyle.FixedSingle; box.BackColor = Color.White; box.ForeColor = Ink; box.Font = new Font("Segoe UI", 8.5F); box.Margin = new Padding(0, 3, 6, 3); }
    private static Button SmallButton(string text, bool primary) => new() { Text = text, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, FlatAppearance = { BorderSize = 1, BorderColor = primary ? Teal : Border }, BackColor = primary ? Teal : Color.White, ForeColor = primary ? Color.White : Ink, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), Margin = new Padding(4, 2, 0, 2) };

    private void UpdateSourceControls()
    {
        backupPath.Enabled = fileChoice.Checked;
        if (fileChoice.Checked) fileChoice.ForeColor = Teal; else fileChoice.ForeColor = Ink;
        demoChoice.ForeColor = demoChoice.Checked ? Teal : Ink;
    }

    private void BrowseSql()
    {
        using var dialog = new OpenFileDialog { Filter = "MySQL SQL dump (*.sql)|*.sql|All files (*.*)|*.*", Title = "Choose a compatible MySQL full backup" };
        if (dialog.ShowDialog(this) == DialogResult.OK) backupPath.Text = dialog.FileName;
    }

    private void BrowseBin()
    {
        using var dialog = new FolderBrowserDialog { Description = "Select the MySQL Server bin folder containing mysqld.exe, mysql.exe, mysqldump.exe, and mysqlbinlog.exe", UseDescriptionForTitle = true };
        if (Directory.Exists(binPath.Text)) dialog.SelectedPath = binPath.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK) binPath.Text = dialog.SelectedPath;
    }

    private async Task StartRunAsync()
    {
        if (runner is { HasExited: false }) return;
        string bin = binPath.Text.Trim();
        string[] tools = ["mysqld.exe", "mysql.exe", "mysqldump.exe", "mysqlbinlog.exe"];
        string[] missing = tools.Where(x => !File.Exists(Path.Combine(bin, x))).ToArray();
        if (missing.Length > 0)
        {
            MessageBox.Show(this, "MySQL tools were not found in the selected folder:\n\n" + string.Join("\n", missing) + "\n\nUse Find folder to select the MySQL Server 8.4 or 8.0 bin directory.", "MySQL tools not found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (fileChoice.Checked && !File.Exists(backupPath.Text.Trim()))
        {
            MessageBox.Show(this, "Choose an existing MySQL backup .sql file first.", "Backup file required", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        string project = FindPitrProject();
        if (project.Length == 0)
        {
            MessageBox.Show(this, "Could not locate PITR\\TV4.csproj. Keep PITR.UI next to the PITR folder.", "Project not found", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        outputTail.Clear(); logBox.Clear(); ResetStages(); progress.Value = 0; selectedFile.Text = demoChoice.Checked ? "Small demo dataset" : Path.GetFileName(backupPath.Text.Trim());
        SetStatus("Starting…", Color.FromArgb(214, 154, 49)); SetRunning(true);
        var psi = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false), WorkingDirectory = Path.GetDirectoryName(project)! };
        psi.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "runner", "TV4.dll")); psi.ArgumentList.Add("--step");
        if (demoChoice.Checked) psi.ArgumentList.Add("--demo"); else { psi.ArgumentList.Add("--file"); psi.ArgumentList.Add(backupPath.Text.Trim()); }
        psi.ArgumentList.Add("--bin"); psi.ArgumentList.Add(bin);
        try
        {
            runner = new Process { StartInfo = psi, EnableRaisingEvents = true };
            if (!runner.Start()) throw new InvalidOperationException("Could not start dotnet.");
            AppendLog("UniRestore started the PITR workflow.\r\n");
            Task stdout = PumpAsync(runner.StandardOutput, false);
            Task stderr = PumpAsync(runner.StandardError, true);
            await Task.WhenAll(stdout, stderr, runner.WaitForExitAsync());
            bool passed = runner.ExitCode == 0 && outputTail.ToString().Contains("PASS", StringComparison.OrdinalIgnoreCase);
            SetStatus(passed ? "Recovery verified" : runner.ExitCode == 0 ? "Run complete" : "Run stopped with an error", passed ? Teal : Color.FromArgb(190, 94, 66));
            if (passed)
            {
                progress.Value = progress.Maximum;
                if (progress.Tag is Label label) label.Text = "7 of 7 stages";
                for (int i = 0; i < stageLabels.Length; i++) { stageLabels[i].Text = $"✓   {i + 1:00}   {StageName(i)}"; stageLabels[i].ForeColor = Color.FromArgb(101, 190, 157); }
            }
            AppendLog($"\r\nProcess finished with exit code {runner.ExitCode}.\r\n");
            SetPending(""); SetRunning(false);
        }
        catch (Exception ex)
        {
            AppendLog("\r\nCould not run PITR: " + ex.Message + "\r\n"); SetStatus("Could not start", Color.FromArgb(190, 94, 66)); SetRunning(false);
        }
    }

    private async Task PumpAsync(StreamReader reader, bool isError)
    {
        char[] buffer = new char[512];
        while (true)
        {
            int count = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length));
            if (count == 0) break;
            string chunk = new(buffer, 0, count);
            outputTail.Append(chunk);
            if (outputTail.Length > 2400) outputTail.Remove(0, outputTail.Length - 2400);
            if (IsHandleCreated)
                BeginInvoke(new Action(() => { AppendLog(chunk, isError); DetectPrompt(); UpdateStageFromOutput(chunk); }));
        }
    }

    private void DetectPrompt()
    {
        string tail = outputTail.ToString();
        if (tail.EndsWith("Mốc bạn chọn (Q để dừng): ", StringComparison.Ordinal))
        {
            SetPending("time"); promptLabel.Text = "Recovery time (UTC+7)"; sendButton.Text = "Use this time"; responseBox.PlaceholderText = "HH:mm:ss, or blank for suggested time"; responseBox.Focus();
        }
        else if (tail.EndsWith("Nhấn Enter để tiếp tục...", StringComparison.Ordinal))
        {
            SetPending("continue"); promptLabel.Text = "Step is ready"; sendButton.Text = "Continue to next step"; responseBox.PlaceholderText = "No input needed";
        }
        else if (tail.EndsWith("hoặc Enter để đóng: ", StringComparison.Ordinal) || tail.EndsWith("nhấn Enter để dừng.", StringComparison.Ordinal))
        {
            SetPending("optional"); promptLabel.Text = "Optional Workbench"; sendButton.Text = "Send response"; responseBox.PlaceholderText = "Type P to inspect, or leave blank"; responseBox.Focus();
        }
    }

    private void SetPending(string value)
    {
        pendingPrompt = value; sendButton.Enabled = value.Length > 0; responseBox.Enabled = value is "time" or "optional";
        if (value.Length == 0) { promptLabel.Text = "Waiting for a step"; responseBox.Clear(); }
    }

    private void SendResponse()
    {
        if (runner is null || runner.HasExited || pendingPrompt.Length == 0) return;
        string value = pendingPrompt == "continue" ? "" : responseBox.Text.Trim();
        try { runner.StandardInput.WriteLine(value); runner.StandardInput.Flush(); SetPending(""); }
        catch (Exception ex) { AppendLog("Input error: " + ex.Message + "\r\n", true); }
    }

    private void UpdateStageFromOutput(string chunk)
    {
        var match = Regex.Match(chunk, @"\[(\d)/7\]");
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out int current)) return;
        for (int i = 0; i < stageLabels.Length; i++)
        {
            if (i < current - 1) { stageLabels[i].Text = $"✓   {i + 1:00}   {StageName(i)}"; stageLabels[i].ForeColor = Color.FromArgb(101, 190, 157); }
            else if (i == current - 1) { stageLabels[i].Text = $"●   {i + 1:00}   {StageName(i)}"; stageLabels[i].ForeColor = Color.White; stageLabels[i].Font = new Font("Segoe UI", 8.4F, FontStyle.Bold); }
            else { stageLabels[i].Text = $"○   {i + 1:00}   {StageName(i)}"; stageLabels[i].ForeColor = Color.FromArgb(170, 190, 189); }
        }
        progress.Value = Math.Min(progress.Maximum, current - 1);
        if (progress.Tag is Label label) label.Text = $"{current - 1} of 7 stages";
        SetStatus($"Stage {current} of 7", Color.FromArgb(214, 154, 49));
    }

    private static string StageName(int i) => new[] { "Start isolated servers", "Check source data", "Create full backup", "Commit valid change", "Simulate bad change", "Choose recovery time", "Restore and verify" }[i];
    private void AppendLog(string text, bool error = false)
    {
        if (logBox.IsDisposed) return;
        logBox.SelectionStart = logBox.TextLength; logBox.SelectionLength = 0;
        logBox.SelectionColor = error ? Color.FromArgb(177, 74, 60) : Color.FromArgb(47, 67, 69);
        logBox.AppendText(text); logBox.SelectionColor = logBox.ForeColor; logBox.ScrollToCaret();
    }

    private void SetRunning(bool running)
    {
        startButton.Enabled = !running; demoChoice.Enabled = !running; fileChoice.Enabled = !running; backupPath.Enabled = !running && fileChoice.Checked; binPath.Enabled = !running;
    }
    private void SetStatus(string text, Color color) { statusLabel.Text = text; statusDot.ForeColor = color; }
    private void SetIdleState() { backupPath.Text = Path.Combine(AppContext.BaseDirectory, "uni_full_200.sql"); fileChoice.Checked = true; SetStatus("Ready to configure", Color.FromArgb(156, 170, 169)); UpdateSourceControls(); }
    private void ResetStages()
    {
        for (int i = 0; i < stageLabels.Length; i++) { stageLabels[i].Text = $"○   {i + 1:00}   {StageName(i)}"; stageLabels[i].ForeColor = Color.FromArgb(170, 190, 189); stageLabels[i].Font = new Font("Segoe UI", 8.4F); }
    }

    private static string FindPitrProject()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "PITR", "TV4.csproj");
            if (File.Exists(candidate)) return candidate;
        }
        return "";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (runner is { HasExited: false })
        {
            var answer = MessageBox.Show(this, "A recovery run is still active. Stop the app and its temporary MySQL processes?", "Stop recovery run?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer == DialogResult.No) { e.Cancel = true; return; }
            try { runner.Kill(entireProcessTree: true); } catch { }
        }
        base.OnFormClosing(e);
    }

    private sealed class SurfaceCard : Panel
    {
        public SurfaceCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent?.BackColor ?? Canvas);
            using var path = Shape(ClientRectangle, 12);
            using var fill = new SolidBrush(Color.White);
            e.Graphics.FillPath(fill, path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = ClientRectangle; bounds.Width--; bounds.Height--;
            using var path = Shape(bounds, 12);
            using var pen = new Pen(Border);
            e.Graphics.DrawPath(pen, path);
        }

        private static GraphicsPath Shape(Rectangle rectangle, int radius)
        {
            var path = new GraphicsPath();
            int diameter = radius * 2;
            path.AddArc(rectangle.X, rectangle.Y, diameter, diameter, 180, 90);
            path.AddArc(rectangle.Right - diameter, rectangle.Y, diameter, diameter, 270, 90);
            path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rectangle.X, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
