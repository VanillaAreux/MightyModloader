using System.Diagnostics;
using MN9ModLoader.Models;
using MN9ModLoader.Services;

namespace MN9ModLoader;

public sealed class MainForm : Form
{
    private readonly Label _gamePath = new() { AutoSize = true, ForeColor = Color.Gainsboro };
    private readonly ListView _list = new() { View = View.Details, FullRowSelect = true, GridLines = false, MultiSelect = false };
    private readonly Label _details = new() { Dock = DockStyle.Fill, ForeColor = Color.Silver, Padding = new Padding(12) };
    private ModService? _service;
    private string? _root;

    public MainForm()
    {
        Text = "Mighty No. 9 Mod Loader";
        MinimumSize = new Size(900, 580);
        Size = new Size(1080, 680);
        BackColor = Color.FromArgb(19, 21, 27);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);
        BuildUi();
        var detected = GameLocator.FindGameRoot();
        if (detected != null) SetGameRoot(detected);
        else _gamePath.Text = "Game not detected — select your Mighty No. 9 folder.";
    }

    private void BuildUi()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 100, Padding = new Padding(22, 16, 22, 12), BackColor = Color.FromArgb(25, 28, 36) };
        var title = new Label { Text = "MIGHTY NO. 9  /  MOD LOADER", Font = new Font("Segoe UI Semibold", 16), AutoSize = true, ForeColor = Color.White, Location = new Point(22, 14) };
        _gamePath.Location = new Point(24, 52);
        var choose = Button("Select game folder", 0);
        choose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        choose.Location = new Point(Width - 210, 30);
        choose.Click += (_, _) => ChooseGame();
        header.Controls.AddRange([title, _gamePath, choose]);
        header.Resize += (_, _) => choose.Location = new Point(header.ClientSize.Width - choose.Width - 22, 30);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(18, 10, 10, 8), BackColor = Color.FromArgb(19, 21, 27), WrapContents = false };
        AddToolbarButton(toolbar, "Import ZIP", (_, _) => ImportMod());
        AddToolbarButton(toolbar, "Enable", (_, _) => WithSelected(m => _service!.Enable(m)));
        AddToolbarButton(toolbar, "Disable", (_, _) => WithSelected(m => _service!.Disable(m)));
        AddToolbarButton(toolbar, "Uninstall", (_, _) => UninstallSelected());
        AddToolbarButton(toolbar, "Launch game", (_, _) => LaunchGame());

        _list.Dock = DockStyle.Fill;
        _list.BackColor = Color.FromArgb(25, 28, 36);
        _list.ForeColor = Color.White;
        _list.BorderStyle = BorderStyle.None;
        _list.Columns.Add("MOD", 260);
        _list.Columns.Add("VERSION", 100);
        _list.Columns.Add("AUTHOR", 160);
        _list.Columns.Add("STATUS", 100);
        _list.SelectedIndexChanged += (_, _) => ShowDetails();

        var split = new SplitContainer { Dock = DockStyle.Fill, BackColor = Color.FromArgb(19, 21, 27), BorderStyle = BorderStyle.None, Panel1MinSize = 360, Panel2MinSize = 220 };
        split.HandleCreated += (_, _) => split.SplitterDistance = Math.Clamp(650, split.Panel1MinSize, Math.Max(split.Panel1MinSize, split.ClientSize.Width - split.Panel2MinSize - split.SplitterWidth));
        split.Panel1.Controls.Add(_list);
        split.Panel2.Controls.Add(_details);
        Controls.Add(split);
        Controls.Add(toolbar);
        Controls.Add(header);
    }

    private Button Button(string text, int _) => new()
    {
        Text = text, AutoSize = true, Height = 34, FlatStyle = FlatStyle.Flat,
        BackColor = Color.FromArgb(239, 112, 44), ForeColor = Color.White,
        FlatAppearance = { BorderSize = 0 }, Padding = new Padding(12, 0, 12, 0), Margin = new Padding(0, 0, 8, 0)
    };

    private void AddToolbarButton(FlowLayoutPanel panel, string text, EventHandler action)
    {
        var button = Button(text, 0);
        button.Click += action;
        panel.Controls.Add(button);
    }

    private void ChooseGame()
    {
        using var dialog = new FolderBrowserDialog { Description = "Select the Mighty No. 9 installation folder" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (!GameLocator.IsGameRoot(dialog.SelectedPath))
        {
            MessageBox.Show(this, "MN9Game.exe was not found in the expected game folders.", "Not a Mighty No. 9 folder");
            return;
        }
        SetGameRoot(dialog.SelectedPath);
    }

    private void SetGameRoot(string path)
    {
        _root = Path.GetFullPath(path);
        _service = new ModService(_root);
        _gamePath.Text = _root;
        RefreshMods();
    }

    private void ImportMod()
    {
        if (_service == null) { MessageBox.Show(this, "Select the game folder first."); return; }
        using var dialog = new OpenFileDialog { Filter = "Mod packages (*.zip)|*.zip", Title = "Import Mighty No. 9 mod" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        RunSafe(() => _service.ImportZip(dialog.FileName));
        RefreshMods();
    }

    private void WithSelected(Action<InstalledMod> action)
    {
        if (_service == null || _list.SelectedItems.Count == 0) return;
        var mod = _list.SelectedItems[0].Tag as InstalledMod;
        if (mod == null) return;
        RunSafe(() => action(mod));
        RefreshMods();
    }

    private void UninstallSelected()
    {
        if (_service == null || _list.SelectedItems.Count == 0) return;
        var mod = _list.SelectedItems[0].Tag as InstalledMod;
        if (mod == null) return;
        if (MessageBox.Show(this, $"Uninstall '{mod.Manifest.Name}'? Original files will be restored if it is enabled.", "Confirm uninstall", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        RunSafe(() => _service.Remove(mod));
        RefreshMods();
    }

    private void LaunchGame()
    {
        if (_root == null) return;
        var candidates = new[] { Path.Combine(_root, "Binaries", "Win32", "MN9Game.exe"), Path.Combine(_root, "Binaries", "Win64", "MN9Game.exe"), Path.Combine(_root, "MN9Game.exe") };
        var exe = candidates.FirstOrDefault(File.Exists);
        if (exe == null) { MessageBox.Show(this, "Could not find MN9Game.exe."); return; }
        try { Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! }); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Launch failed"); }
    }

    private void RunSafe(Action action)
    {
        try { action(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Mod operation failed", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    private void RunSafe<T>(Func<T> action)
    {
        try { action(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Import failed", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void RefreshMods()
    {
        _list.Items.Clear();
        if (_service == null) return;
        foreach (var mod in _service.Mods)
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
        if (_list.SelectedItems.Count == 0) { _details.Text = "Select a mod to view its details."; return; }
        if (_list.SelectedItems[0].Tag is not InstalledMod mod) return;
        _details.Text = $"{mod.Manifest.Name}\n\n{mod.Manifest.Description}\n\nAuthor: {mod.Manifest.Author}\nVersion: {mod.Manifest.Version}\nID: {mod.Manifest.Id}\nFiles: {mod.Manifest.Files.Count}\nStatus: {(mod.Enabled ? "Enabled" : "Disabled")}";
    }
}
