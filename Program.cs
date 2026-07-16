using System.Diagnostics;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace BCFPSOptimizer;

internal static class Program
{
    [STAThread]
    static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); }
}

internal sealed class OptimizerState
{
    public string? PreviousPowerScheme { get; set; }
    public DateTime AppliedAt { get; set; }
}

internal sealed class MainForm : Form
{
    static readonly Color Bg = Color.FromArgb(8, 9, 12);
    static readonly Color Card = Color.FromArgb(21, 23, 28);
    static readonly Color Card2 = Color.FromArgb(29, 31, 37);
    static readonly Color Red = Color.FromArgb(235, 32, 54);
    static readonly Color Green = Color.FromArgb(45, 210, 116);
    readonly Label clock = new(), cpuText = new(), ramText = new(), gameText = new(), status = new(), profileText = new(), sessionText = new();
    readonly MeterBar cpuBar = new(), ramBar = new();
    readonly ReadinessGauge gauge = new();
    readonly ActivityGraph graph = new();
    readonly ToggleSwitch autoPriority = new() { Checked = true }, cacheToggle = new() { Checked = true };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };
    readonly string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BCFPSOptimizer");
    string StateFile => Path.Combine(dataDir, "restore-state.json");
    double ramGb;
    string selectedProfile = "Smooth";
    bool restoreOnExit, batteryWarning = true;
    DateTime? gameSessionStarted;
    bool gameWasRunning;

    public MainForm()
    {
        Text = "Balagbag City FPS Optimizer";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1120, 700);
        MinimumSize = new Size(1040, 660);
        BackColor = Bg; ForeColor = Color.White; Font = new Font("Segoe UI", 9.5f);
        Padding = new Padding(1);
        BuildUi();
        timer.Tick += (_, _) => RefreshLiveData();
        Shown += (_, _) => { ramGb = SystemMonitor.TotalRamGb(); timer.Start(); RefreshLiveData(); };
        FormClosing += (_, _) => { if (restoreOnExit && File.Exists(StateFile)) try { RestorePowerPlan(); } catch { } };
        Paint += (_, e) => { using var p = new Pen(Color.FromArgb(150, Red), 2); e.Graphics.DrawRectangle(p, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3); };
    }

    void BuildUi()
    {
        var sidebar = new Panel { Dock = DockStyle.Left, Width = 190, BackColor = Color.FromArgb(12, 13, 17) };
        var logo = new PictureBox { Location = new Point(20, 19), Size = new Size(64, 64), SizeMode = PictureBoxSizeMode.Zoom, Image = LoadEmbeddedLogo() };
        sidebar.Controls.Add(logo);
        sidebar.Controls.Add(NewLabel("BALAGBAG", 82, 25, 100, 22, 15, FontStyle.Bold));
        var city = NewLabel("CITY", 82, 47, 80, 20, 13, FontStyle.Bold); city.ForeColor = Red; sidebar.Controls.Add(city);
        sidebar.Controls.Add(NavButton("▦   Dashboard", 112, true, (_, _) => Activate()));
        sidebar.Controls.Add(NavButton("⚡   Boost", 166, false, (_, _) => ShowBoostWindow()));
        sidebar.Controls.Add(NavButton("⚙   Settings", 220, false, (_, _) => ShowSettingsWindow()));
        sidebar.Controls.Add(NavButton("🛠   Tools", 274, false, (_, _) => ShowToolsWindow()));
        var version = NewLabel("BC OPTIMIZER\nv2.2 PREMIUM", 22, 606, 145, 40, 8, FontStyle.Bold); version.ForeColor = Color.Gray; sidebar.Controls.Add(version);
        var developer = NewLabel("Developed by Yielziey", 22, 658, 150, 22, 8, FontStyle.Bold); developer.ForeColor = Red; developer.Cursor = Cursors.Hand; developer.Click += (_, _) => ShowAboutWindow(); sidebar.Controls.Add(developer);
        Controls.Add(sidebar);

        var header = new Panel { Location = new Point(190, 1), Size = new Size(929, 82), BackColor = Color.FromArgb(15, 16, 20), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        header.MouseDown += DragWindow;
        header.Controls.Add(NewLabel("SYSTEM OPTIMIZATION", 27, 18, 350, 34, 22, FontStyle.Bold));
        var sub = NewLabel("FiveM performance control center", 30, 51, 300, 20, 9); sub.ForeColor = Color.Gray; header.Controls.Add(sub);
        clock.Location = new Point(650, 17); clock.Size = new Size(165, 44); clock.TextAlign = ContentAlignment.MiddleRight; clock.ForeColor = Color.Silver; header.Controls.Add(clock);
        header.Controls.Add(WindowButton("—", 829, (_, _) => WindowState = FormWindowState.Minimized));
        header.Controls.Add(WindowButton("×", 875, (_, _) => Close()));
        Controls.Add(header);

        var content = new Panel { Location = new Point(190, 83), Size = new Size(929, 616), BackColor = Bg, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        Controls.Add(content);

        var hero = NewCard(20, 18, 558, 300); content.Controls.Add(hero);
        hero.Controls.Add(NewLabel("FIVEM / GTA V", 22, 18, 210, 27, 16, FontStyle.Bold));
        gameText.Location = new Point(345, 18); gameText.Size = new Size(185, 28); gameText.TextAlign = ContentAlignment.MiddleRight; gameText.ForeColor = Green; hero.Controls.Add(gameText);
        sessionText.Location = new Point(260, 48); sessionText.Size = new Size(250, 20); sessionText.TextAlign = ContentAlignment.MiddleRight; sessionText.ForeColor = Color.Gray; hero.Controls.Add(sessionText);
        gauge.Location = new Point(25, 63); gauge.Size = new Size(210, 190); hero.Controls.Add(gauge);
        profileText.Text = "PROFILE: SMOOTH MODE"; profileText.Location = new Point(260, 72); profileText.Size = new Size(250, 24); profileText.Font = new Font("Segoe UI", 12, FontStyle.Bold); profileText.ForeColor = Red; profileText.BackColor = Color.Transparent; hero.Controls.Add(profileText);
        var detail = NewLabel("Safe performance preset\nAutomatic FiveM detection\nNo DLL injection or game modification", 260, 107, 265, 70, 10); detail.ForeColor = Color.LightGray; hero.Controls.Add(detail);
        var optimize = ActionButton("OPTIMIZE GAME", 260, 194, 250, 48); optimize.Click += async (_, _) => await OptimizeSelected(); hero.Controls.Add(optimize);
        status.Location = new Point(23, 268); status.Size = new Size(510, 22); status.ForeColor = Color.Silver; status.Text = "●  Ready to optimize"; hero.Controls.Add(status);

        var preset = NewCard(596, 18, 312, 300); content.Controls.Add(preset);
        preset.Controls.Add(NewLabel("OPTIMIZATION PRESETS", 18, 15, 250, 24, 11, FontStyle.Bold));
        preset.Controls.Add(PresetButton("POTATO MODE", "4–8 GB / iGPU", 52));
        preset.Controls.Add(PresetButton("SMOOTH MODE", "Recommended", 100, true));
        preset.Controls.Add(PresetButton("BALANCED", "No cache cleanup", 148));
        var guide = SmallButton("GRAPHICS GUIDE", 18, 208, 132); guide.Click += (_, _) => ShowGraphicsGuide(); preset.Controls.Add(guide);
        var restore = SmallButton("RESTORE", 160, 208, 132); restore.Click += async (_, _) => await RestoreMode(); preset.Controls.Add(restore);

        var monitor = NewCard(20, 336, 380, 247); content.Controls.Add(monitor);
        monitor.Controls.Add(NewLabel("LIVE SYSTEM MONITOR", 18, 14, 250, 24, 11, FontStyle.Bold));
        monitor.Controls.Add(NewLabel("CPU", 18, 55, 60, 20, 9, FontStyle.Bold)); cpuText.Location = new Point(267, 52); cpuText.Size = new Size(90, 22); cpuText.TextAlign = ContentAlignment.MiddleRight; monitor.Controls.Add(cpuText);
        cpuBar.Location = new Point(18, 80); cpuBar.Size = new Size(339, 12); monitor.Controls.Add(cpuBar);
        monitor.Controls.Add(NewLabel("MEMORY", 18, 112, 80, 20, 9, FontStyle.Bold)); ramText.Location = new Point(245, 109); ramText.Size = new Size(112, 22); ramText.TextAlign = ContentAlignment.MiddleRight; monitor.Controls.Add(ramText);
        ramBar.Location = new Point(18, 137); ramBar.Size = new Size(339, 12); monitor.Controls.Add(ramBar);
        monitor.Controls.Add(NewLabel("ACTIVITY (LAST 60 SECONDS)", 18, 170, 220, 20, 8, FontStyle.Bold));
        graph.Location = new Point(18, 193); graph.Size = new Size(339, 38); monitor.Controls.Add(graph);

        var actions = NewCard(418, 336, 490, 247); content.Controls.Add(actions);
        actions.Controls.Add(NewLabel("QUICK ACTIONS", 18, 14, 180, 24, 11, FontStyle.Bold));
        actions.Controls.Add(NewLabel("Automatic FiveM high priority", 20, 58, 270, 24, 10)); autoPriority.Location = new Point(405, 56); actions.Controls.Add(autoPriority);
        actions.Controls.Add(NewLabel("Clean safe cache when optimizing", 20, 101, 280, 24, 10)); cacheToggle.Location = new Point(405, 99); actions.Controls.Add(cacheToggle);
        var cache = SmallButton("CLEAN FIVEM CACHE", 20, 149, 210); cache.Click += async (_, _) => await CleanCacheOnly(); actions.Controls.Add(cache);
        var refresh = SmallButton("REFRESH PC CHECK", 250, 149, 210); refresh.Click += (_, _) => RefreshLiveData(); actions.Controls.Add(refresh);
        var note = NewLabel("Tip: Keep laptops plugged in while playing FiveM.", 20, 208, 430, 20, 9); note.ForeColor = Color.FromArgb(255, 190, 65); actions.Controls.Add(note);
    }

    Button NavButton(string text, int y, bool active, EventHandler click)
    {
        var b = new Button { Text = text, Location = new Point(12, y), Size = new Size(166, 44), FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 0, 0), ForeColor = active ? Color.White : Color.Gray, BackColor = active ? Color.FromArgb(72, 23, 31) : Color.Transparent, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0; if (active) b.FlatAppearance.MouseOverBackColor = Color.FromArgb(85, 25, 34); b.Click += click; return b;
    }

    Form FeatureWindow(string title, int width = 680, int height = 510)
    {
        var f = new Form { Text = title, Size = new Size(width, height), StartPosition = FormStartPosition.CenterParent, BackColor = Bg, ForeColor = Color.White, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var h = NewLabel(title.ToUpperInvariant(), 25, 20, width - 70, 38, 20, FontStyle.Bold); h.ForeColor = Red; f.Controls.Add(h); return f;
    }

    void ShowBoostWindow()
    {
        using var f = FeatureWindow("Boost Center");
        f.Controls.Add(NewLabel("Choose a safe performance profile", 28, 72, 400, 25, 11, FontStyle.Bold));
        var combo = new ComboBox { Location = new Point(28, 108), Size = new Size(590, 36), DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Card2, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        combo.Items.AddRange(["Potato Mode — 4–8 GB / iGPU", "Smooth Mode — Recommended", "Balanced — No cache cleanup"]); combo.SelectedIndex = selectedProfile == "Potato" ? 0 : selectedProfile == "Balanced" ? 2 : 1; f.Controls.Add(combo);
        var clean = new CheckBox { Text = "Clean safe FiveM cache before boost", Location = new Point(28, 170), Size = new Size(400, 28), Checked = cacheToggle.Checked, ForeColor = Color.White };
        var priority = new CheckBox { Text = "Automatically apply High priority when FiveM opens", Location = new Point(28, 208), Size = new Size(450, 28), Checked = autoPriority.Checked, ForeColor = Color.White };
        f.Controls.Add(clean); f.Controls.Add(priority);
        var info = NewLabel("Potato: lowest visual workload guidance\nSmooth: best default for most PCs\nBalanced: keeps caches and applies lighter optimization", 28, 260, 590, 78, 10); info.ForeColor = Color.Silver; f.Controls.Add(info);
        var apply = ActionButton("APPLY BOOST", 28, 365, 590, 50); apply.Click += async (_, _) => { selectedProfile = combo.SelectedIndex == 0 ? "Potato" : combo.SelectedIndex == 2 ? "Balanced" : "Smooth"; cacheToggle.Checked = clean.Checked; autoPriority.Checked = priority.Checked; profileText.Text = $"PROFILE: {selectedProfile.ToUpper()} MODE"; await OptimizeSelected(); f.Close(); }; f.Controls.Add(apply);
        f.ShowDialog(this);
    }

    void ShowSettingsWindow()
    {
        using var f = FeatureWindow("PC & Laptop Settings", 760, 570);
        bool laptop = SystemInformation.PowerStatus.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
        var tabs = new TabControl { Location = new Point(25, 72), Size = new Size(694, 420), Appearance = TabAppearance.Normal };
        var desktop = new TabPage("DESKTOP PC") { BackColor = Card, ForeColor = Color.White, Padding = new Padding(20) };
        var lap = new TabPage("LAPTOP") { BackColor = Card, ForeColor = Color.White, Padding = new Padding(20) };
        tabs.TabPages.Add(desktop); tabs.TabPages.Add(lap); tabs.SelectedTab = laptop ? lap : desktop;
        desktop.Controls.Add(NewLabel("Desktop performance settings", 20, 20, 400, 30, 15, FontStyle.Bold));
        var dPriority = new CheckBox { Text = "Automatic FiveM High process priority", Location = new Point(22, 75), Size = new Size(420, 28), Checked = autoPriority.Checked };
        var dCache = new CheckBox { Text = "Clean safe cache when applying Smooth/Potato", Location = new Point(22, 115), Size = new Size(450, 28), Checked = cacheToggle.Checked };
        desktop.Controls.Add(dPriority); desktop.Controls.Add(dCache);
        desktop.Controls.Add(NewLabel("Recommended for dedicated-GPU PCs: Smooth Mode, MSAA Off,\nExtended Graphics Off, and background apps closed.", 22, 175, 590, 60, 10));
        var dSave = ActionButton("SAVE DESKTOP SETTINGS", 22, 285, 610, 44); dSave.Click += (_, _) => { autoPriority.Checked = dPriority.Checked; cacheToggle.Checked = dCache.Checked; status.Text = "●  Desktop settings saved for this session"; }; desktop.Controls.Add(dSave);
        lap.Controls.Add(NewLabel("Laptop performance & battery settings", 20, 20, 500, 30, 15, FontStyle.Bold));
        var warn = new CheckBox { Text = "Warn me when optimizing while unplugged", Location = new Point(22, 75), Size = new Size(430, 28), Checked = batteryWarning };
        var restore = new CheckBox { Text = "Restore previous power plan when optimizer closes", Location = new Point(22, 115), Size = new Size(470, 28), Checked = restoreOnExit };
        var lPriority = new CheckBox { Text = "Automatic FiveM High process priority", Location = new Point(22, 155), Size = new Size(420, 28), Checked = autoPriority.Checked };
        lap.Controls.Add(warn); lap.Controls.Add(restore); lap.Controls.Add(lPriority);
        var powerState = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online ? "PLUGGED IN — performance mode available" : "ON BATTERY — plug in for steadier FPS";
        var powerLabel = NewLabel("Current status: " + powerState, 22, 215, 590, 25, 10, FontStyle.Bold); powerLabel.ForeColor = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online ? Green : Color.Orange; lap.Controls.Add(powerLabel);
        var lSave = ActionButton("SAVE LAPTOP SETTINGS", 22, 285, 610, 44); lSave.Click += (_, _) => { batteryWarning = warn.Checked; restoreOnExit = restore.Checked; autoPriority.Checked = lPriority.Checked; status.Text = "●  Laptop settings saved for this session"; }; lap.Controls.Add(lSave);
        f.Controls.Add(tabs); f.ShowDialog(this);
    }

    void ShowToolsWindow()
    {
        using var f = FeatureWindow("FiveM Tools", 720, 560);
        var cacheInfo = NewLabel("FiveM disposable cache: scanning…", 28, 72, 620, 28, 11, FontStyle.Bold); f.Controls.Add(cacheInfo);
        f.Shown += async (_, _) => { long bytes = await Task.Run(GetCacheSize); cacheInfo.Text = $"FiveM disposable cache: {FormatBytes(bytes)}"; };
        var clean = ActionButton("CLEAN SAFE CACHE", 28, 125, 300, 48); clean.Click += async (_, _) => { await CleanCacheOnly(); cacheInfo.Text = "FiveM disposable cache: cleaned"; }; f.Controls.Add(clean);
        var folder = SmallButton("OPEN FIVEM DATA FOLDER", 348, 125, 300); folder.Click += (_, _) => OpenFiveMDataFolder(); f.Controls.Add(folder);
        var graphics = SmallButton("GRAPHICS GUIDE", 28, 200, 300); graphics.Click += (_, _) => ShowGraphicsGuide(); f.Controls.Add(graphics);
        var diagnostic = SmallButton("COPY PC DIAGNOSTICS", 348, 200, 300); diagnostic.Click += (_, _) => CopyDiagnostics(); f.Controls.Add(diagnostic);
        var launch = SmallButton("LAUNCH FIVEM", 28, 275, 300); launch.Click += (_, _) => LaunchFiveM(); f.Controls.Add(launch);
        var gtaSettings = SmallButton("OPEN GTA SETTINGS", 348, 275, 300); gtaSettings.Click += (_, _) => OpenGtaSettings(); f.Controls.Add(gtaSettings);
        var restore = SmallButton("RESTORE POWER PLAN", 28, 340, 300); restore.Click += async (_, _) => await RestoreMode(); f.Controls.Add(restore);
        var taskManager = SmallButton("OPEN TASK MANAGER", 348, 340, 300); taskManager.Click += (_, _) => Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); f.Controls.Add(taskManager);
        var safety = NewLabel("Safety: Only disposable FiveM cache folders are removed.\nNo DLL injection, city-file editing, or anti-cheat bypass.", 28, 420, 620, 55, 9); safety.ForeColor = Color.Silver; f.Controls.Add(safety);
        f.ShowDialog(this);
    }

    void ShowAboutWindow()
    {
        using var f = FeatureWindow("About BC FPS Optimizer", 610, 430);
        var logo = new PictureBox { Location = new Point(34, 78), Size = new Size(125, 125), SizeMode = PictureBoxSizeMode.Zoom, Image = LoadEmbeddedLogo() }; f.Controls.Add(logo);
        f.Controls.Add(NewLabel("BALAGBAG CITY\nFPS OPTIMIZER v2.2", 190, 82, 350, 65, 18, FontStyle.Bold));
        var dev = NewLabel("Developed by Yielziey", 192, 155, 300, 26, 11, FontStyle.Bold); dev.ForeColor = Red; f.Controls.Add(dev);
        var info = NewLabel("A safe standalone Windows utility designed to help FiveM users reduce avoidable stuttering and prepare their PC before gaming.\n\nNo affiliation with Rockstar Games or Cfx.re.", 35, 235, 520, 100, 10); info.ForeColor = Color.Silver; f.Controls.Add(info);
        f.ShowDialog(this);
    }

    Button WindowButton(string text, int x, EventHandler click) { var b = new Button { Text = text, Location = new Point(x, 13), Size = new Size(40, 40), FlatStyle = FlatStyle.Flat, ForeColor = Color.Silver, BackColor = Color.Transparent, Font = new Font("Segoe UI", 16) }; b.FlatAppearance.BorderSize = 0; b.Click += click; return b; }
    Panel NewCard(int x, int y, int w, int h) => new() { Location = new Point(x, y), Size = new Size(w, h), BackColor = Card };
    Label NewLabel(string text, int x, int y, int w, int h, float size, FontStyle style = FontStyle.Regular) => new() { Text = text, Location = new Point(x, y), Size = new Size(w, h), ForeColor = Color.White, Font = new Font("Segoe UI", size, style), BackColor = Color.Transparent };
    Button ActionButton(string text, int x, int y, int w, int h) { var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(w, h), FlatStyle = FlatStyle.Flat, BackColor = Red, ForeColor = Color.White, Font = new Font("Segoe UI", 11, FontStyle.Bold), Cursor = Cursors.Hand }; b.FlatAppearance.BorderSize = 0; return b; }
    Button SmallButton(string text, int x, int y, int w) { var b = ActionButton(text, x, y, w, 38); b.BackColor = Card2; b.FlatAppearance.BorderColor = Color.FromArgb(80, Red); b.FlatAppearance.BorderSize = 1; b.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold); return b; }

    Button PresetButton(string name, string note, int y, bool active = false)
    {
        var b = new Button { Text = $"{name}     {note}", Tag = name.StartsWith("POTATO") ? "Potato" : name.StartsWith("SMOOTH") ? "Smooth" : "Balanced", Location = new Point(18, y), Size = new Size(274, 38), FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), BackColor = active ? Color.FromArgb(105, 25, 35) : Card2, ForeColor = Color.White, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = active ? Red : Color.FromArgb(55, 58, 65); b.Click += (_, _) => { selectedProfile = (string)b.Tag; profileText.Text = $"PROFILE: {selectedProfile.ToUpper()} MODE"; status.Text = $"●  {selectedProfile} preset selected"; };
        return b;
    }

    async Task OptimizeSelected()
    {
        if (batteryWarning && SystemInformation.PowerStatus.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline)
            MessageBox.Show("Your laptop is running on battery. Plug it in before gaming for steadier CPU/GPU performance.", "Laptop is unplugged", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        if (selectedProfile != "Balanced" && cacheToggle.Checked && IsFiveMRunning()) { MessageBox.Show("Close FiveM before cache cleanup, then try again.", "FiveM is running", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        status.Text = "●  Applying safe optimizations…";
        try
        {
            await Task.Run(() => { SavePowerPlan(); SetHighPerformance(); if (selectedProfile != "Balanced" && cacheToggle.Checked) CleanFiveMCache(); SetGamePriority(); });
            status.Text = $"●  {selectedProfile} Mode active • Launch FiveM"; gauge.Score = selectedProfile == "Potato" ? 94 : 88;
        }
        catch (Exception ex) { status.Text = "●  Could not complete: " + ex.Message; }
    }

    async Task CleanCacheOnly()
    {
        if (IsFiveMRunning()) { MessageBox.Show("Close FiveM before cleaning its cache.", "FiveM is running", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        try { long before = await Task.Run(GetCacheSize); await Task.Run(CleanFiveMCache); status.Text = $"●  Safe cache cleaned • {FormatBytes(before)} freed"; } catch (Exception ex) { status.Text = "●  " + ex.Message; }
    }

    async Task RestoreMode()
    {
        try { await Task.Run(RestorePowerPlan); status.Text = "●  Previous Windows power plan restored"; gauge.Score = 72; } catch (Exception ex) { status.Text = "●  " + ex.Message; }
    }

    void RefreshLiveData()
    {
        double cpu = SystemMonitor.NextCpu(); double used = SystemMonitor.UsedRamPercent(); bool running = IsFiveMRunning();
        clock.Text = $"{DateTime.Now:h:mm:ss tt}\n{Process.GetProcesses().Length} processes";
        cpuText.Text = $"{cpu:0}%"; ramText.Text = $"{used:0}% of {ramGb:0.#} GB";
        cpuBar.Value = (float)cpu; ramBar.Value = (float)used; graph.Add((float)cpu, (float)used);
        if (running && !gameWasRunning) gameSessionStarted = DateTime.Now;
        if (!running && gameWasRunning) gameSessionStarted = null;
        gameWasRunning = running;
        double gameRam = GetFiveMMemoryGb();
        gameText.Text = running ? "● FIVEM RUNNING" : "○ FIVEM OFFLINE"; gameText.ForeColor = running ? Green : Color.Gray;
        sessionText.Text = running && gameSessionStarted.HasValue ? $"Session {DateTime.Now - gameSessionStarted.Value:hh\\:mm\\:ss} • {gameRam:0.0} GB RAM" : "Waiting for FiveM";
        if (running && autoPriority.Checked) { SetGamePriority(); status.Text = "●  FiveM detected • High priority active"; }
        if (used >= 92) status.Text = "⚠  RAM usage is very high • Close unnecessary background apps";
        else if (GetSystemDriveFreeGb() < 10) status.Text = "⚠  Low system-drive space • Keep at least 10 GB free";
        int readiness = (int)Math.Clamp(100 - cpu * .25 - used * .18 + (SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online ? 8 : 0), 35, 98); gauge.Score = readiness;
    }

    bool IsFiveMRunning() => Process.GetProcesses().Any(p => p.ProcessName.Contains("FiveM", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Equals("GTA5", StringComparison.OrdinalIgnoreCase));
    double GetFiveMMemoryGb() { try { return Process.GetProcesses().Where(p => p.ProcessName.Contains("FiveM", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Equals("GTA5", StringComparison.OrdinalIgnoreCase)).Sum(p => (double)p.WorkingSet64) / 1073741824d; } catch { return 0; } }
    static double GetSystemDriveFreeGb() { try { string root = Path.GetPathRoot(Environment.SystemDirectory)!; return new DriveInfo(root).AvailableFreeSpace / 1073741824d; } catch { return 0; } }
    void SetGamePriority() { foreach (var p in Process.GetProcesses().Where(p => p.ProcessName.Contains("FiveM", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Equals("GTA5", StringComparison.OrdinalIgnoreCase))) try { p.PriorityClass = ProcessPriorityClass.High; } catch { } }
    void CleanFiveMCache() { var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM", "FiveM.app", "data"); foreach (var name in new[] { "cache", "server-cache", "server-cache-priv", "nui-storage" }) { var path = Path.Combine(root, name); if (Directory.Exists(path)) Directory.Delete(path, true); } }
    string FiveMDataPath() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM", "FiveM.app", "data");
    long GetCacheSize() { long total = 0; foreach (var name in new[] { "cache", "server-cache", "server-cache-priv", "nui-storage" }) { var path = Path.Combine(FiveMDataPath(), name); if (!Directory.Exists(path)) continue; try { total += Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Sum(x => new FileInfo(x).Length); } catch { } } return total; }
    static string FormatBytes(long bytes) { string[] units = ["B", "KB", "MB", "GB"]; double size = bytes; int unit = 0; while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; } return $"{size:0.##} {units[unit]}"; }
    void OpenFiveMDataFolder() { var path = FiveMDataPath(); if (!Directory.Exists(path)) { MessageBox.Show("FiveM data folder was not found on this PC.", "Folder not found", MessageBoxButtons.OK, MessageBoxIcon.Information); return; } Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true }); }
    void LaunchFiveM() { try { Process.Start(new ProcessStartInfo("fivem://") { UseShellExecute = true }); } catch { MessageBox.Show("FiveM could not be launched. Open it from your normal shortcut.", "Launch failed", MessageBoxButtons.OK, MessageBoxIcon.Information); } }
    void OpenGtaSettings() { var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Rockstar Games", "GTA V"); if (!Directory.Exists(path)) { MessageBox.Show("GTA V settings folder was not found.", "Folder not found", MessageBoxButtons.OK, MessageBoxIcon.Information); return; } Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true }); }
    void CopyDiagnostics() { string type = SystemInformation.PowerStatus.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery ? "Desktop PC" : "Laptop"; string report = $"BC FPS Optimizer Diagnostics\nDeveloped by Yielziey\nDevice: {type}\nCPU: {Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER")}\nRAM: {ramGb:0.#} GB\nWindows: {Environment.OSVersion.VersionString}\nPower: {SystemInformation.PowerStatus.PowerLineStatus}\nSystem drive free: {GetSystemDriveFreeGb():0.#} GB\nFiveM: {(IsFiveMRunning() ? "Running" : "Offline")}\nFiveM RAM: {GetFiveMMemoryGb():0.0} GB\nProcesses: {Process.GetProcesses().Length}\nCache: {FormatBytes(GetCacheSize())}"; Clipboard.SetText(report); MessageBox.Show("PC diagnostics copied to clipboard. You can paste it when asking for support.", "Diagnostics copied", MessageBoxButtons.OK, MessageBoxIcon.Information); }
    void SavePowerPlan() { Directory.CreateDirectory(dataDir); if (File.Exists(StateFile)) return; var output = RunPowerCfg("/getactivescheme"); var guid = System.Text.RegularExpressions.Regex.Match(output, @"[0-9a-fA-F-]{36}").Value; File.WriteAllText(StateFile, JsonSerializer.Serialize(new OptimizerState { PreviousPowerScheme = guid, AppliedAt = DateTime.Now })); }
    void SetHighPerformance() => RunPowerCfg("/setactive SCHEME_MIN");
    void RestorePowerPlan() { if (!File.Exists(StateFile)) throw new InvalidOperationException("No saved power plan was found."); var state = JsonSerializer.Deserialize<OptimizerState>(File.ReadAllText(StateFile)); if (string.IsNullOrWhiteSpace(state?.PreviousPowerScheme)) throw new InvalidOperationException("Saved power plan is invalid."); RunPowerCfg("/setactive " + state.PreviousPowerScheme); File.Delete(StateFile); }
    static string RunPowerCfg(string args) { using var p = Process.Start(new ProcessStartInfo("powercfg.exe", args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }) ?? throw new InvalidOperationException("Could not start powercfg."); string output = p.StandardOutput.ReadToEnd(), error = p.StandardError.ReadToEnd(); p.WaitForExit(); if (p.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "Windows rejected the power-plan change." : error.Trim()); return output; }

    void ShowGraphicsGuide() { bool potato = ramGb is > 0 and < 7.5; MessageBox.Show(potato ? "Resolution: 1280×720\nTextures: Normal\nShadows: Low\nReflections: Low\nGrass: Low\nMSAA: Off\nFXAA: On\nPopulation/Distance: Low\nExtended Graphics: Off" : "Resolution: 1600×900 or 1920×1080\nTextures: Normal\nShadows: Low\nReflections: Low\nGrass: Low\nMSAA: Off\nFXAA: On\nPopulation/Distance: Low–Medium\nExtended Graphics: Off", "Recommended FiveM Graphics", MessageBoxButtons.OK, MessageBoxIcon.Information); }
    static Image? LoadEmbeddedLogo() { var a = Assembly.GetExecutingAssembly(); var n = a.GetManifestResourceNames().FirstOrDefault(x => x.EndsWith("balagbag-city-logo.png", StringComparison.OrdinalIgnoreCase)); if (n is null) return null; using var s = a.GetManifestResourceStream(n); if (s is null) return null; using var i = Image.FromStream(s); return new Bitmap(i); }
    void DragWindow(object? sender, MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, 0x2, 0); }
}

internal static class SystemMonitor
{
    static ulong lastIdle, lastKernel, lastUser;
    public static double TotalRamGb() { try { using var s = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"); return Convert.ToDouble(s.Get().Cast<ManagementObject>().First()["TotalPhysicalMemory"]) / 1073741824d; } catch { return 0; } }
    public static double UsedRamPercent() { var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() }; return Native.GlobalMemoryStatusEx(ref m) ? m.dwMemoryLoad : 0; }
    public static double NextCpu() { Native.GetSystemTimes(out var idle, out var kernel, out var user); ulong i = idle.Value, k = kernel.Value, u = user.Value; bool first = lastKernel == 0; ulong total = k - lastKernel + u - lastUser, idleDelta = i - lastIdle; lastIdle = i; lastKernel = k; lastUser = u; return first || total == 0 ? 0 : Math.Clamp((total - idleDelta) * 100d / total, 0, 100); }
}

[StructLayout(LayoutKind.Sequential)] internal struct FILETIME64 { public uint Low, High; public ulong Value => ((ulong)High << 32) | Low; }
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)] internal struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
internal static class Native
{
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out FILETIME64 idle, out FILETIME64 kernel, out FILETIME64 user);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto)] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);
}
