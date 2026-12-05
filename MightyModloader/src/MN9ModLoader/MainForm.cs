using System.Diagnostics;
using System.Text;
using MN9ModLoader.Models;
using MN9ModLoader.Services;

namespace MN9ModLoader;

public sealed class MainForm : Form
{
    private readonly Label _gamePath = new() { AutoSize = true, ForeColor = Color.Gainsboro, AutoEllipsis = true };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.LightGreen };
    private readonly ListView _list = new() { View = View.Details, FullRowSelect = true, GridLines = false, MultiSelect = false, HideSelection = false };
    private readonly TextBox _details = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(25, 28, 36), ForeColor = Color.Gainsboro, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox _activity = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(15, 17, 22), ForeColor = Color.Silver, ScrollBars = ScrollBars.Vertical };
    private ModService? _service;
    private string? _root;
    private bool _safeLaunchActive;
    private readonly CrashGuardService _crashGuard = new();

    public MainForm()
    {
        Text = "Mighty Modloader";
        MinimumSize = new Size(940, 640);
        Size = new Size(1120, 760);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(19, 21, 27);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);
        BuildUi();
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            _crashGuard.WriteApplicationError(e.ExceptionObject as Exception ?? new Exception("Unknown application error"));
        Application.ThreadException += (_, e) => _crashGuard.WriteApplicationError(e.Exception);
        var detected = GameLocator.FindGameRoot();
        if (detected != null) SetGameRoot(detected);
        else { _gamePath.Text = "Game not detected — select your Mighty No. 9 installation folder."; SetStatus("Select your game folder to get started.", false); }
        Log("Mighty Modloader started.");
    }

    private void BuildUi()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 112, Padding = new Padding(22, 14, 22, 12), BackColor = Color.FromArgb(25, 28, 36) };
        var title = new Label { Text = "MIGHTY MODLOADER", Font = new Font("Segoe UI Semibold", 19), AutoSize = true, ForeColor = Color.White, Location = new Point(22, 12) };
        var subtitle = new Label { Text = "Mighty No. 9 mod manager  •  backups  •  crash diagnostics", AutoSize = true, ForeColor = Color.Silver, Location = new Point(24, 47) };
        _gamePath.Location = new Point(24, 76);
        _gamePath.MaximumSize = new Size(720, 24);
        var choose = Button("Select game folder");
        choose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        choose.Location = new Point(Width - 220, 34);
        choose.Click += (_, _) => ChooseGame();
        header.Controls.AddRange([title, subtitle, _gamePath, choose]);
        header.Resize += (_, _) => choose.Location = new Point(header.ClientSize.Width - choose.Width - 22, 34);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, Padding = new Padding(18, 9, 10, 7), BackColor = Color.FromArgb(19, 21, 27), WrapContents = false, AutoScroll = true };
        AddToolbarButton(toolbar, "Import mod", (_, _) => ImportMod());
        AddToolbarButton(toolbar, "Enable", (_, _) => WithSelected(m => _service!.Enable(m)));
        AddToolbarButton(toolbar, "Disable", (_, _) => WithSelected(m => _service!.Disable(m)));
        AddToolbarButton(toolbar, "Uninstall", (_, _) => UninstallSelected());
        AddToolbarButton(toolbar, "Verify mods", (_, _) => VerifyMods());
        AddToolbarButton(toolbar, "Launch game", (_, _) => LaunchGame(false));
        AddToolbarButton(toolbar, "Safe launch", (_, _) => LaunchGame(true));

        _list.Dock = DockStyle.Fill;
        _list.BackColor = Color.FromArgb(25, 28, 36);
        _list.ForeColor = Color.White;
        _list.BorderStyle = BorderStyle.None;
        _list.Font = new Font("Segoe UI", 9.5f);
        _list.Columns.Add("MOD", 240);
        _list.Columns.Add("VERSION", 90);
        _list.Columns.Add("AUTHOR", 135);
        _list.Columns.Add("STATUS", 95);
        _list.SelectedIndexChanged += (_, _) => ShowDetails();

        var right = new TabControl { Dock = DockStyle.Fill };
        var detailsTab = new TabPage("Mod details") { BackColor = Color.FromArgb(25, 28, 36), ForeColor = Color.White };
        var activityTab = new TabPage("Activity & diagnostics") { BackColor = Color.FromArgb(15, 17, 22), ForeColor = Color.White };
        detailsTab.Controls.Add(_details);
        activityTab.Controls.Add(_activity);
        right.TabPages.Add(detailsTab);
        right.TabPages.Add(activityTab);

        var split = new SplitContainer { Dock = DockStyle.Fill, BackColor = Color.FromArgb(19, 21, 27), BorderStyle = BorderStyle.None, Panel1MinSize = 330, Panel2MinSize = 260, SplitterWidth = 6 };
        split.HandleCreated += (_, _) => split.SplitterDistance = Math.Clamp(590, split.Panel1MinSize, Math.Max(split.Panel1MinSize, split.ClientSize.Width - split.Panel2MinSize - split.SplitterWidth));
        split.Panel1.Controls.Add(_list);
        split.Panel2.Controls.Add(right);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(18, 7, 18, 5), BackColor = Color.FromArgb(25, 28, 36) };
        footer.Controls.Add(_status);
        Controls.Add(split);
        Controls.Add(footer);
        Controls.Add(toolbar);
        Controls.Add(header);
    }

    private Button Button(string text) => new()
    {
        Text = text, AutoSize = true, Height = 34, FlatStyle = FlatStyle.Flat,
        BackColor = Color.FromArgb(226, 102, 42), ForeColor = Color.White,
        FlatAppearance = { BorderSize = 0 }, Padding = new Padding(12, 0, 12, 0), Margin = new Padding(0, 0, 8, 0),
        Cursor = Cursors.Hand
    };

    private void AddToolbarButton(FlowLayoutPanel panel, string text, EventHandler action)
    {
        var button = Button(text);
        button.Click += action;
        panel.Controls.Add(button);
    }

    private void ChooseGame()
    {
        using var dialog = new FolderBrowserDialog { Description = "Choose the folder containing Mighty No. 9" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (!GameLocator.IsGameRoot(dialog.SelectedPath))
        {
            MessageBox.Show(this, "I couldn't find MN9Game.exe in that folder or its expected Binaries folders.\n\nChoose the main Mighty No. 9 installation folder.", "Not a game folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SetGameRoot(dialog.SelectedPath);
    }

    private void SetGameRoot(string path)
    {
        try
        {
            _root = Path.GetFullPath(path);
            _service = new ModService(_root);
            _gamePath.Text = _root;
            RefreshMods();
            SetStatus($"Game found • {_service.Mods.Count} mod(s) imported", true);
            Log($"Game folder selected: {_root}");
        }
        catch (Exception ex) { ShowError("Couldn't open this game folder", ex); }
    }

    private void ImportMod()
    {
        if (_service == null) { MessageBox.Show(this, "Select your Mighty No. 9 game folder first."); return; }
        using var dialog = new OpenFileDialog { Filter = "Mighty Modloader packages (*.zip)|*.zip", Title = "Import a Mighty No. 9 mod" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var mod = _service.ImportZip(dialog.FileName);
            Log($"Imported {mod.Manifest.Name} {mod.Manifest.Version}.");
            SetStatus($"Imported {mod.Manifest.Name}. Enable it when ready.", true);
            RefreshMods();
        }
        catch (Exception ex) { ShowError("Mod import failed", ex); }
    }

    private void WithSelected(Action<InstalledMod> action)
    {
        if (_service == null || _list.SelectedItems.Count == 0) { SetStatus("Select a mod first.", false); return; }
        if (_list.SelectedItems[0].Tag is not InstalledMod mod) return;
        try { action(mod); Log($"Updated mod: {mod.Manifest.Name}."); RefreshMods(); SetStatus("Mod list updated.", true); }
        catch (Exception ex) { ShowError("Couldn't change this mod", ex); }
    }

    private void UninstallSelected()
    {
        if (_service == null || _list.SelectedItems.Count == 0) return;
        if (_list.SelectedItems[0].Tag is not InstalledMod mod) return;
        var answer = MessageBox.Show(this,
            $"Uninstall '{mod.Manifest.Name}'?\n\nIf enabled, Mighty Modloader will try to restore its original game files first.",
            "Confirm uninstall", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) return;
        try { _service.Remove(mod); Log($"Uninstalled {mod.Manifest.Name}."); RefreshMods(); SetStatus("Mod uninstalled.", true); }
        catch (Exception ex) { ShowError("Uninstall failed", ex); }
    }

    private void VerifyMods()
    {
        if (_service == null) return;
        var problems = _service.VerifyEnabledMods();
        if (problems.Count == 0)
        {
            Log("Verification passed: all enabled mod files match their installed packages.");
            SetStatus("Verification passed. Enabled files look correct.", true);
            MessageBox.Show(this, "All enabled mod files match their installed packages.", "Verification complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            foreach (var problem in problems) Log("VERIFY: " + problem);
            SetStatus($"{problems.Count} verification issue(s) found. See Activity & diagnostics.", false);
            MessageBox.Show(this, string.Join("\n\n", problems.Take(8)), "Mod verification found problems", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void LaunchGame(bool safeMode)
    {
        if (_root == null || _service == null) { SetStatus("Select your game folder first.", false); return; }
        var exe = GameLocator.FindGameExecutable(_root);
        if (exe == null) { MessageBox.Show(this, "MN9Game.exe could not be found.", "Launch failed"); return; }
        var restoreAfterSafeLaunch = safeMode ? _service.Mods.Where(m => m.Enabled).ToList() : new List<InstalledMod>();
        try
        {
            if (safeMode)
            {
                _safeLaunchActive = true;
                foreach (var mod in restoreAfterSafeLaunch) _service.Disable(mod);
                Log("Safe launch: previously enabled mods temporarily disabled. They will be restored after the game closes.");
                RefreshMods();
            }
            var process = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
            if (process == null) throw new InvalidOperationException("Windows did not start the game process.");
            _crashGuard.Track(process, _root, safeMode);
            Log($"{(safeMode ? "Safe" : "Normal")} launch started (PID {process.Id}).");
            SetStatus(safeMode ? "Game launched in safe mode (mods temporarily disabled)." : "Game launched. Crash diagnostics are being monitored.", true);
            if (safeMode)
            {
                _ = Task.Run(async () =>
                {
                    await process.WaitForExitAsync();
                    try
                    {
                        foreach (var mod in restoreAfterSafeLaunch) _service.Enable(mod);
                        BeginInvoke(new Action(() => { _safeLaunchActive = false; Log("Safe launch ended. Previously enabled mods have been restored."); RefreshMods(); }));
                    }
                    catch (Exception ex) { BeginInvoke(new Action(() => { _safeLaunchActive = false; ShowError("Could not restore mods after safe launch", ex); })); }
                });
            }
        }
        catch (Exception ex)
        {
            if (safeMode)
            {
                try { foreach (var mod in restoreAfterSafeLaunch) _service.Enable(mod); RefreshMods(); }
                catch (Exception restoreError) { Log("Safe-launch rollback failed: " + restoreError.Message); }
                _safeLaunchActive = false;
            }
            ShowError("Game launch failed", ex);
        }
    }

    private void ShowError(string title, Exception ex)
    {
        _crashGuard.WriteApplicationError(ex);
        Log($"{title}: {ex.Message}");
        SetStatus(title + ". See Activity & diagnostics.", false);
        MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void RefreshMods()
    {
        _list.Items.Clear();
        if (_service == null) return;
        foreach (var mod in _service.Mods.OrderBy(m => m.Manifest.Name, StringComparer.OrdinalIgnoreCase))
        {
            var item = new ListViewItem(mod.Manifest.Name) { Tag = mod };
            item.SubItems.Add(mod.Manifest.Version);
            item.SubItems.Add(mod.Manifest.Author);
            item.SubItems.Add(mod.Enabled ? "Enabled" : "Disabled");
            _list.Items.Add(item);
        }
        ShowDetails();
    }

    private void ShowDetails()
    {
        if (_list.SelectedItems.Count == 0) { _details.Text = "Choose a mod to see its information.\r\n\r\nImport a mod ZIP to add it to your library."; return; }
        if (_list.SelectedItems[0].Tag is not InstalledMod mod) return;
        _details.Text = $"{mod.Manifest.Name}\r\n\r\n{mod.Manifest.Description}\r\n\r\nAuthor: {mod.Manifest.Author}\r\nVersion: {mod.Manifest.Version}\r\nMod ID: {mod.Manifest.Id}\r\nFiles: {mod.Manifest.Files.Count}\r\nStatus: {(mod.Enabled ? "Enabled" : "Disabled")}\r\n\r\nInstall location:\r\n{mod.PackageDirectory}\r\n\r\nThis package installs file replacements into the game folder. It does not imply support for arbitrary DLL/runtime plugins.";
    }

    private void SetStatus(string message, bool good) { _status.Text = message; _status.ForeColor = good ? Color.LightGreen : Color.Orange; }
    private void Log(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        if (IsHandleCreated && InvokeRequired) { BeginInvoke(new Action(() => Log(message))); return; }
        _activity.AppendText(line + Environment.NewLine);
        _crashGuard.WriteActivity(message);
    }
}
