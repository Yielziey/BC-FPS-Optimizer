using System.Diagnostics;
using System.Management;
using System.Reflection;
using System.Text.Json;

namespace BCFPSOptimizer;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class OptimizerState
{
    public string? PreviousPowerScheme { get; set; }
    public DateTime AppliedAt { get; set; }
}

internal sealed class MainForm : Form
{
    readonly Color Bg = Color.FromArgb(13, 13, 16);
    readonly Color Card = Color.FromArgb(27, 27, 33);
    readonly Color Red = Color.FromArgb(225, 35, 52);
    readonly Label status = new();
    readonly Label specs = new();
    readonly Label recommendation = new();
    readonly ProgressBar progress = new();
    readonly System.Windows.Forms.Timer gameMonitor = new() { Interval = 4000 };
    readonly string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BCFPSOptimizer");
    string StateFile => Path.Combine(dataDir, "restore-state.json");

    public MainForm()
    {
        Text = "BC FPS Optimizer";
        Size = new Size(840, 680);
        MinimumSize = new Size(780, 640);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);

        var logo = new PictureBox { Location = new Point(28, 17), Size = new Size(82, 82), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent, Image = LoadEmbeddedLogo() };
        var title = new Label { Text = "BALAGBAG CITY", Font = new Font("Segoe UI", 24, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(120, 22) };
        var subtitle = new Label { Text = "FPS OPTIMIZER  •  Safe FiveM smoothing  •  v1.2", Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Red, AutoSize = true, Location = new Point(124, 68) };
        Controls.Add(logo); Controls.Add(title); Controls.Add(subtitle);

        var specCard = PanelAt(32, 110, 760, 120);
        specs.AutoSize = false; specs.Size = new Size(480, 90); specs.Location = new Point(16, 14); specs.ForeColor = Color.Gainsboro;
        recommendation.AutoSize = false; recommendation.Size = new Size(240, 90); recommendation.Location = new Point(510, 14); recommendation.ForeColor = Color.FromArgb(255, 190, 65); recommendation.TextAlign = ContentAlignment.MiddleLeft;
        specCard.Controls.Add(specs); specCard.Controls.Add(recommendation); Controls.Add(specCard);

        AddAction("POTATO MODE", "For 4–8 GB RAM/iGPU: clean cache + performance mode", 32, 250, PotatoMode);
        AddAction("SMOOTH MODE", "For 8 GB+ PCs: safe cache clean + performance mode", 420, 250, SmoothMode);
        AddAction("BALANCED", "No cache deletion; power and automatic game priority", 32, 352, BalancedMode);
        AddAction("CLEAN CACHE", "Removes only disposable FiveM cache folders", 420, 352, CleanCacheOnly);
        AddAction("GRAPHICS GUIDE", "Recommended FiveM settings for your detected RAM", 32, 454, ShowGraphicsGuide);
        AddAction("RESTORE", "Restores the saved Windows power plan", 420, 454, RestoreMode);

        progress.Location = new Point(32, 568); progress.Size = new Size(760, 12); progress.Style = ProgressBarStyle.Continuous;
        status.Text = "Ready. Close FiveM before cleaning its cache."; status.Location = new Point(32, 592); status.Size = new Size(760, 50); status.ForeColor = Color.Silver;
        Controls.Add(progress); Controls.Add(status);
        Shown += (_, _) => { LoadSpecs(); gameMonitor.Start(); };
        gameMonitor.Tick += (_, _) => MonitorFiveM();
    }

    Panel PanelAt(int x, int y, int w, int h) => new() { Location = new Point(x, y), Size = new Size(w, h), BackColor = Card };

    static Image? LoadEmbeddedLogo()
    {
        var assembly = Assembly.GetExecutingAssembly();
        string? resource = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("balagbag-city-logo.png", StringComparison.OrdinalIgnoreCase));
        if (resource is null) return null;
        using var stream = assembly.GetManifestResourceStream(resource);
        if (stream is null) return null;
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    void AddAction(string name, string description, int x, int y, Func<Task> action)
    {
        var p = PanelAt(x, y, 372, 82);
        var b = new Button { Text = name, Location = new Point(12, 12), Size = new Size(135, 38), FlatStyle = FlatStyle.Flat, BackColor = Red, ForeColor = Color.White, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        var l = new Label { Text = description, Location = new Point(158, 12), Size = new Size(202, 58), ForeColor = Color.LightGray };
        b.Click += async (_, _) => { b.Enabled = false; try { await action(); } finally { b.Enabled = true; } };
        p.Controls.Add(b); p.Controls.Add(l); Controls.Add(p);
    }

    void LoadSpecs()
    {
        string cpu = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "Unknown CPU";
        double ramGb = GetRamGb();
        int backgroundApps = Process.GetProcesses().Count(p => p.MainWindowHandle != IntPtr.Zero);
        string power = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline ? "Battery" : "Plugged in";
        specs.Text = $"PC CHECK\nCPU: {cpu}\nRAM: {(ramGb > 0 ? $"{ramGb:0.0} GB" : "Unknown")}  •  {power}\nVisible background apps: {backgroundApps}  •  Windows: {Environment.OSVersion.VersionString}";
        recommendation.Text = ramGb > 0 && ramGb < 7.5 ? "RECOMMENDED\nPOTATO MODE\nKeep the laptop plugged in." : "RECOMMENDED\nSMOOTH MODE\nKeep the laptop plugged in.";
    }

    double GetRamGb()
    {
        try { using var s = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"); return Convert.ToDouble(s.Get().Cast<ManagementObject>().First()["TotalPhysicalMemory"]) / 1073741824d; } catch { return 0; }
    }

    async Task PotatoMode()
    {
        if (SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline)
            MessageBox.Show("Plug in your laptop for steadier performance. Battery mode can limit CPU/GPU speed.", "Laptop is on battery", MessageBoxButtons.OK, MessageBoxIcon.Information);
        await SmoothMode();
    }

    async Task SmoothMode()
    {
        if (IsFiveMRunning() && MessageBox.Show("FiveM is open. Close it before cache cleanup. Continue without cleaning cache?", "FiveM is running", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await RunSteps(async () => { SavePowerPlan(); SetHighPerformance(); await Task.Delay(200); SetGamePriority(); if (!IsFiveMRunning()) CleanFiveMCache(); }, "Smooth Mode applied. Start FiveM and test your FPS.");
    }

    async Task BalancedMode() => await RunSteps(async () => { SavePowerPlan(); SetHighPerformance(); await Task.Delay(150); SetGamePriority(); }, "Balanced Mode applied.");

    async Task CleanCacheOnly()
    {
        if (IsFiveMRunning()) { MessageBox.Show("Close FiveM first so cache files are not locked.", "FiveM is running", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        await RunSteps(() => { CleanFiveMCache(); return Task.CompletedTask; }, "Safe FiveM caches cleaned. First launch may take longer while cache rebuilds.");
    }

    async Task RestoreMode() => await RunSteps(() => { RestorePowerPlan(); return Task.CompletedTask; }, "Saved Windows power plan restored.");

    Task ShowGraphicsGuide()
    {
        bool potato = GetRamGb() is > 0 and < 7.5;
        string guide = potato
            ? "POTATO / 4–8 GB RAM\n\nResolution: 1280×720\nTexture Quality: Normal\nShader Quality: Normal\nShadow Quality: Low\nReflection Quality: Low\nWater Quality: Low\nParticles: Normal\nGrass Quality: Low\nMSAA: Off\nFXAA: On\nPopulation Density: Low\nDistance Scaling: Low\nVSync: Off (turn on only for screen tearing)\nExtended graphics: Off"
            : "LOW-END / 8 GB+ RAM\n\nResolution: 1600×900 or 1920×1080\nTexture Quality: Normal\nShader Quality: Normal\nShadow Quality: Low\nReflection Quality: Low\nWater Quality: Normal\nParticles: Normal\nGrass Quality: Low\nMSAA: Off\nFXAA: On\nPopulation Density: Low–Medium\nDistance Scaling: Low–Medium\nExtended graphics: Off";
        MessageBox.Show(guide, "Recommended GTA V / FiveM Graphics", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return Task.CompletedTask;
    }

    void MonitorFiveM()
    {
        bool running = IsFiveMRunning();
        if (!running) return;
        SetGamePriority();
        status.Text = "FiveM detected • High process priority applied automatically.";
    }

    async Task RunSteps(Func<Task> work, string done)
    {
        progress.Value = 15; status.Text = "Working…";
        try { await Task.Run(work); progress.Value = 100; status.Text = done; }
        catch (Exception ex) { progress.Value = 0; status.Text = "Could not complete: " + ex.Message; }
    }

    bool IsFiveMRunning() => Process.GetProcesses().Any(p => p.ProcessName.Contains("FiveM", StringComparison.OrdinalIgnoreCase));

    void SetGamePriority()
    {
        foreach (var p in Process.GetProcesses().Where(p => p.ProcessName.Contains("FiveM", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Equals("GTA5", StringComparison.OrdinalIgnoreCase)))
            try { p.PriorityClass = ProcessPriorityClass.High; } catch { }
    }

    void CleanFiveMCache()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM", "FiveM.app", "data");
        string[] disposable = ["cache", "server-cache", "server-cache-priv", "nui-storage"];
        foreach (var name in disposable)
        {
            var path = Path.Combine(root, name);
            if (!Directory.Exists(path)) continue;
            try { Directory.Delete(path, true); } catch (UnauthorizedAccessException) { throw new InvalidOperationException($"Access denied while cleaning {name}. Close FiveM and try again."); }
        }
    }

    void SavePowerPlan()
    {
        Directory.CreateDirectory(dataDir);
        if (File.Exists(StateFile)) return;
        var output = RunPowerCfg("/getactivescheme");
        var guid = System.Text.RegularExpressions.Regex.Match(output, @"[0-9a-fA-F-]{36}").Value;
        File.WriteAllText(StateFile, JsonSerializer.Serialize(new OptimizerState { PreviousPowerScheme = guid, AppliedAt = DateTime.Now }));
    }

    void SetHighPerformance() => RunPowerCfg("/setactive SCHEME_MIN");

    void RestorePowerPlan()
    {
        if (!File.Exists(StateFile)) throw new InvalidOperationException("No saved power plan was found.");
        var state = JsonSerializer.Deserialize<OptimizerState>(File.ReadAllText(StateFile));
        if (string.IsNullOrWhiteSpace(state?.PreviousPowerScheme)) throw new InvalidOperationException("The saved power plan is invalid.");
        RunPowerCfg("/setactive " + state.PreviousPowerScheme);
        File.Delete(StateFile);
    }

    static string RunPowerCfg(string args)
    {
        using var p = Process.Start(new ProcessStartInfo("powercfg.exe", args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }) ?? throw new InvalidOperationException("Could not start powercfg.");
        string output = p.StandardOutput.ReadToEnd(); string error = p.StandardError.ReadToEnd(); p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "Windows rejected the power-plan change." : error.Trim());
        return output;
    }
}
