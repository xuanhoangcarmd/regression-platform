namespace RegressionPlatform.Agent;

/// <summary>
/// The only window: connection (server + token), the run to execute (Run ID or pick from the list of runs the
/// agent can take: Pending / Queued to run, Failed / Cancelled to continue),
/// Run / Stop, progress and a short activity log. Built in code (no designer) to stay small and readable.
/// </summary>
public sealed class MainForm : Form
{
    private readonly AgentSettings settings = AgentSettings.Load();

    private readonly TextBox serverUrl = new() { Dock = DockStyle.Fill, PlaceholderText = "https://<server>/regression-platform-api" };
    private readonly TextBox token = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true, PlaceholderText = "Agent token from the admin" };
    private readonly Button connect = new() { Text = "Connect", AutoSize = true };
    private readonly Label connection = new() { AutoSize = true, ForeColor = Color.DimGray, Text = "Not connected." };

    private readonly TextBox runId = new() { Width = 120, PlaceholderText = "Run ID" };
    private readonly Button refresh = new() { Text = "Refresh list", AutoSize = true };
    private readonly Button clearLog = new() { Text = "Clear log", AutoSize = true };
    private readonly ListView waiting = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
    };

    private readonly Button run = new() { Text = "▶  Run", AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont!, FontStyle.Bold) };
    private readonly Button stop = new() { Text = "■  Stop", AutoSize = true, Enabled = false };
    private readonly ProgressBar progress = new() { Dock = DockStyle.Fill, Height = 22 };
    private readonly Label counters = new() { AutoSize = true, Text = "—" };
    private readonly TextBox activity = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        BackColor = SystemColors.Window,
        Font = new Font(FontFamily.GenericMonospace, 9f),
    };

    private AgentApiClient? api;
    private CancellationTokenSource? runStop;
    private List<AvailableRun> availableRuns = [];

    public MainForm()
    {
        Text = $"Regression Execution Agent {AppInfo.Version}";
        Font = SystemFonts.MessageBoxFont ?? Font;
        MinimumSize = new Size(760, 600);
        Size = new Size(860, 680);
        StartPosition = FormStartPosition.CenterScreen;

        waiting.Columns.Add("Run", 60);
        waiting.Columns.Add("Status", 80);
        waiting.Columns.Add("Project", 70);
        waiting.Columns.Add("Env", 50);
        waiting.Columns.Add("Sprint", 75);
        waiting.Columns.Add("Title", 300);
        waiting.Columns.Add("Done", 60);
        waiting.Columns.Add("Created", 90);

        serverUrl.Text = AppInfo.ServerUrl ?? settings.ServerUrl;
        token.Text = settings.Token;

        Controls.Add(BuildLayout());

        connect.Click += async (_, _) => await ConnectAsync();
        refresh.Click += async (_, _) => await RefreshAvailableAsync();
        clearLog.Click += (_, _) =>
        {
            activity.Clear();
            if (runStop is null)
            {
                // Idle: also reset the last run's progress so the window starts clean.
                progress.Value = 0;
                counters.Text = "—";
            }
        };
        runId.TextChanged += (_, _) => UpdateRunButton();
        waiting.SelectedIndexChanged += (_, _) =>
        {
            if (waiting.SelectedItems.Count == 1)
            {
                runId.Text = waiting.SelectedItems[0].Text;
            }
        };
        waiting.DoubleClick += async (_, _) => await RunAsync();
        run.Click += async (_, _) => await RunAsync();
        stop.Click += (_, _) =>
        {
            stop.Enabled = false;
            Log("Stopping — sending the results already executed…");
            runStop?.Cancel();
        };
        Shown += async (_, _) =>
        {
            if (serverUrl.Text.Trim().Length > 0 && token.Text.Length > 0)
            {
                await ConnectAsync();
            }
        };
        FormClosing += OnClosing;
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        // 1. Connection
        var connectionBox = new GroupBox { Text = "1. Connect", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10) };
        var connectionGrid = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
        connectionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        connectionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        connectionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var row = 0;
        if (AppInfo.ServerUrl is null)
        {
            // Dev build (no server baked in): let the user type it.
            connectionGrid.Controls.Add(Caption("Server URL"), 0, row);
            connectionGrid.Controls.Add(serverUrl, 1, row);
            row++;
        }
        connectionGrid.Controls.Add(Caption("Token"), 0, row);
        connectionGrid.Controls.Add(token, 1, row);
        connectionGrid.Controls.Add(connect, 2, AppInfo.ServerUrl is null ? 0 : row);
        connectionGrid.Controls.Add(connection, 1, row + 1);
        connectionBox.Controls.Add(connectionGrid);
        root.Controls.Add(connectionBox, 0, 0);

        // 2. Run to execute
        var runBox = new GroupBox { Text = "2. Run", Dock = DockStyle.Fill, Padding = new Padding(10) };
        var runGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        runGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        runGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var runBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false };
        runBar.Controls.AddRange([Caption("Run ID"), runId, run, stop, refresh, clearLog]);
        runGrid.Controls.Add(runBar, 0, 0);
        runGrid.Controls.Add(waiting, 0, 1);
        runBox.Controls.Add(runGrid);
        root.Controls.Add(runBox, 0, 1);

        // 3. Progress
        var progressPanel = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(0, 8, 0, 4) };
        progressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        progressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        progressPanel.Controls.Add(progress, 0, 0);
        progressPanel.Controls.Add(counters, 1, 0);
        root.Controls.Add(progressPanel, 0, 2);

        // 4. Activity
        var activityBox = new GroupBox { Text = "Activity", Dock = DockStyle.Fill, Padding = new Padding(8) };
        activityBox.Controls.Add(activity);
        root.Controls.Add(activityBox, 0, 3);
        return root;
    }

    private static Label Caption(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 8, 3) };

    // ------------------------------------------------------------------ connection

    private async Task ConnectAsync()
    {
        var url = serverUrl.Text.Trim();
        var secret = token.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            SetConnection(
                AppInfo.ServerUrl is null ? "Enter the server URL (https://…)." : "This agent was published without a valid server — ask the admin for a new build.",
                Color.Firebrick
            );
            return;
        }
        if (secret.Length == 0)
        {
            SetConnection("Enter your agent token.", Color.Firebrick);
            return;
        }

        connect.Enabled = false;
        SetConnection("Connecting…", Color.DimGray);
        api?.Dispose();
        api = new AgentApiClient(url, secret);
        try
        {
            var info = await api.GetInfoAsync(CancellationToken.None);
            if (Version.TryParse(info.MinVersion, out var minimum) && Version.TryParse(AppInfo.Version, out var mine) && mine < minimum)
            {
                SetConnection($"This agent ({AppInfo.Version}) is too old — the server needs {info.MinVersion}. Download the latest agent.", Color.Firebrick);
                api.Dispose();
                api = null;
                return;
            }

            if (AppInfo.ServerUrl is null)
            {
                settings.ServerUrl = url; // dev build only; a published agent uses its baked-in server
            }
            settings.Token = secret;
            settings.Save();
            SetConnection($"Connected as {info.AgentName} · {Environment.MachineName}", Color.ForestGreen);
            await RefreshAvailableAsync();
        }
        catch (Exception ex)
        {
            SetConnection($"Cannot connect: {ex.Message}", Color.Firebrick);
            api?.Dispose();
            api = null;
        }
        finally
        {
            connect.Enabled = true;
        }
    }

    private void SetConnection(string text, Color color)
    {
        connection.Text = text;
        connection.ForeColor = color;
    }

    private async Task RefreshAvailableAsync()
    {
        if (api is null)
        {
            return;
        }
        try
        {
            availableRuns = await api.GetAvailableRunsAsync(CancellationToken.None);
            waiting.BeginUpdate();
            waiting.Items.Clear();
            foreach (var item in availableRuns)
            {
                var row = new ListViewItem(item.RunId.ToString());
                row.SubItems.AddRange([
                    item.Status,
                    item.ProjectCode,
                    item.Environment,
                    item.Sprint ?? "",
                    item.Title,
                    item.StoredResponses > 0 ? item.StoredResponses.ToString("N0") : "",
                    item.CreatedDate.ToLocalTime().ToString("dd/MM HH:mm"),
                ]);
                if (string.Equals(item.Environment, "PROD", StringComparison.OrdinalIgnoreCase))
                {
                    row.ForeColor = Color.Firebrick;
                }
                else if (item.IsContinue)
                {
                    row.ForeColor = Color.DimGray;
                }
                waiting.Items.Add(row);
            }
            waiting.EndUpdate();
            UpdateRunButton();
            Log(availableRuns.Count == 0
                ? "No run to take (Pending / Queued / recent Failed or Cancelled)."
                : $"{availableRuns.Count} run(s): Pending / Queued to run, Failed / Cancelled to continue.");
        }
        catch (Exception ex)
        {
            Log($"Could not load runs: {ex.Message}");
        }
    }

    /// <summary>"Continue" for a Failed / Cancelled run (keeps its responses), "Run" otherwise.</summary>
    private void UpdateRunButton()
    {
        var item = long.TryParse(runId.Text.Trim(), out var id) ? availableRuns.FirstOrDefault(r => r.RunId == id) : null;
        run.Text = item?.IsContinue == true ? "▶  Continue" : "▶  Run";
    }

    // ------------------------------------------------------------------ run

    private async Task RunAsync()
    {
        if (runStop is not null)
        {
            return; // already running
        }
        if (api is null)
        {
            MessageBox.Show(this, "Connect to the server first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!long.TryParse(runId.Text.Trim(), out var id) || id <= 0)
        {
            MessageBox.Show(this, "Enter a Run ID (or pick a run from the list).", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Always confirm before taking a run (avoids a mis-click); LIVE gets a stronger warning.
        var known = availableRuns.FirstOrDefault(item => item.RunId == id);
        if (!ConfirmRun(id, known))
        {
            return;
        }

        SetRunning(true);
        progress.Value = 0;
        counters.Text = "—";
        runStop = new CancellationTokenSource();
        try
        {
            Log(known?.IsContinue == true
                ? $"Continuing run {id} ({known.StoredResponses:N0} response(s) already stored)…"
                : $"Taking run {id}…");
            ClaimResult claim;
            try
            {
                claim = await api.ClaimAsync(id, Environment.MachineName, CancellationToken.None);
            }
            catch (AgentApiException ex)
            {
                Log($"Cannot run {id}: {ex.Message}");
                return;
            }

            // A PROD run that was not in the list (typed ID): confirm now, release it if declined.
            if (known is null && string.Equals(claim.Environment, "PROD", StringComparison.OrdinalIgnoreCase))
            {
                var answer = MessageBox.Show(
                    this,
                    $"Run {id} calls the LIVE (PROD) environment:\n\n{claim.Title}\n\nContinue?",
                    "Run against LIVE?",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2
                );
                if (answer != DialogResult.Yes)
                {
                    await api.StopAsync(id, claim.Lease, CancellationToken.None);
                    Log($"Run {id} released (Cancelled). Continue it later from here or on the web.");
                    return;
                }
            }

            Log($"Running {id} · {claim.Environment} · {claim.Title}");
            var execution = new RunExecution(api, Log, Report);
            var outcome = await Task.Run(() => execution.RunAsync(claim, runStop.Token));
            Log(outcome switch
            {
                RunOutcome.Completed => "Done ✔",
                RunOutcome.StoppedByUser => "Stopped.",
                RunOutcome.StoppedFromWeb => "Stopped from the web (or re-run / timed out).",
                _ => "Finished with an error — use Continue on the web to finish the remaining requests.",
            });
            await RefreshAvailableAsync();
        }
        catch (Exception ex)
        {
            Log($"Unexpected error: {ex.Message}");
        }
        finally
        {
            runStop?.Dispose();
            runStop = null;
            SetRunning(false);
        }
    }

    /// <summary>
    /// Small Yes/No confirmation before a run is taken. Shows what will run (from the list when known);
    /// LIVE (PROD) uses a warning icon and mentions the concurrency cap. "No" is the default button.
    /// </summary>
    private bool ConfirmRun(long id, AvailableRun? known)
    {
        var isProd = known is not null && string.Equals(known.Environment, "PROD", StringComparison.OrdinalIgnoreCase);
        var action = known?.IsContinue == true ? "Continue" : "Run";

        string details;
        if (known is null)
        {
            details = $"Run {id} (not in the list — the server will check it).";
        }
        else
        {
            details =
                $"Run {id} · {known.Status}\n"
                + $"{known.ProjectCode} · {known.Environment}{(string.IsNullOrWhiteSpace(known.Sprint) ? "" : $" · {known.Sprint}")}\n"
                + known.Title;
            if (known.IsContinue)
            {
                details += $"\n\n{known.StoredResponses:N0} response(s) are kept; only the missing requests run.";
            }
        }
        if (isProd)
        {
            details += $"\n\n⚠ This calls the LIVE (PROD) environment. Calls are limited to {RunExecution.ProdMaxConcurrency} at a time.";
        }

        var answer = MessageBox.Show(
            this,
            $"{details}\n\n{action} this run from {Environment.MachineName}?",
            isProd ? $"{action} against LIVE?" : $"{action} run {id}?",
            MessageBoxButtons.YesNo,
            isProd ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2
        );
        return answer == DialogResult.Yes;
    }

    private void SetRunning(bool running)
    {
        run.Enabled = !running;
        stop.Enabled = running;
        connect.Enabled = !running;
        refresh.Enabled = !running;
        runId.Enabled = !running;
        waiting.Enabled = !running;
        serverUrl.Enabled = !running;
        token.Enabled = !running;
    }

    private void Report(RunProgress value)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => Report(value));
            return;
        }
        progress.Maximum = Math.Max(1, value.Total);
        progress.Value = Math.Clamp(value.Done, 0, progress.Maximum);
        var percent = value.Total > 0 ? value.Done * 100 / value.Total : 0;
        counters.Text = $"  {value.Done:N0} / {value.Total:N0} ({percent}%)   ✔ {value.Passed:N0}   ✖ {value.Failed:N0}";
    }

    private void Log(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => Log(message));
            return;
        }
        activity.AppendText($"{DateTime.Now:HH:mm:ss}  {message}{Environment.NewLine}");
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (runStop is null)
        {
            return;
        }
        var answer = MessageBox.Show(
            this,
            "A run is in progress. Stop it and close?\n\nResults already executed are sent; the rest can be finished later with Continue on the web.",
            Text,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question
        );
        if (answer != DialogResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        // Stop, let the run send what it has, then close.
        e.Cancel = true;
        runStop.Cancel();
        stop.Enabled = false;
        Log("Stopping before closing…");
        _ = WaitAndCloseAsync();
    }

    private async Task WaitAndCloseAsync()
    {
        while (runStop is not null)
        {
            await Task.Delay(200);
        }
        FormClosing -= OnClosing;
        Close();
    }
}
