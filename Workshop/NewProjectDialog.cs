using Engine2D.Runtime;

namespace Workshop;

internal sealed class NewProjectDialog : Form
{
    private readonly string repositoryRoot;
    private readonly TextBox name = new() { Text = "MyGame", Dock = DockStyle.Fill };
    private readonly TextBox parent = new() { Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Engine2D"), Dock = DockStyle.Fill };
    private readonly ComboBox preset = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly Label destination = new() { AutoSize = true };
    private readonly Label reference = new() { AutoSize = true, MaximumSize = new Size(560, 0) };
    private readonly TextBox cliPath = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly Button create = new() { Text = "Create Project", AutoSize = true };
    public string? CreatedProjectPath { get; private set; }

    public NewProjectDialog(string repositoryRoot)
    {
        this.repositoryRoot = Path.GetFullPath(repositoryRoot);
        Text = "New Engine2D Project";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false; MaximizeBox = false;
        ClientSize = new Size(720, 450);
        AutoScroll = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        preset.Items.AddRange([
            new ProjectPreset("Empty", "empty"),
            new ProjectPreset("Ball Lab", "balllab"),
            new ProjectPreset("Star Relay", "starrelay"),
            new ProjectPreset("Bridge Run", "bridgerun"),
            new ProjectPreset("Relic Rooms", "relicrooms"),
            new ProjectPreset("Bellbound", "bellbound")
        ]);
        preset.SelectedIndex = 0;
        var choose = new Button { Text = "Browse…", AutoSize = true };
        choose.Click += BrowseParent;
        var changeCli = new Button { Text = "Change…", AutoSize = true };
        changeCli.Click += ChangeCli;
        name.TextChanged += (_, _) => RefreshPreview();
        parent.TextChanged += (_, _) => RefreshPreview();
        preset.SelectedIndexChanged += (_, _) => RefreshPreview();
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 9 };
        layout.ColumnStyles.Add(new(SizeType.Absolute, 116));
        layout.ColumnStyles.Add(new(SizeType.Percent, 100));
        AddRow(layout, 0, "Game name", name);
        var parentRow = BrowseRow(parent, choose);
        AddRow(layout, 1, "Parent folder", parentRow);
        AddRow(layout, 2, "Template", preset);
        AddRow(layout, 3, "Destination", destination);
        AddRow(layout, 4, "Runtime reference", reference);
        var cliRow = BrowseRow(cliPath, changeCli);
        AddRow(layout, 5, "Engine CLI", cliRow);
        var note = new Label { AutoSize = true, MaximumSize = new Size(570, 0),
            Text = "Creates an independent game project under the selected folder. You can open the project in Workshop or Visual Studio Community." };
        AddRow(layout, 6, "Details", note);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        create.Click += CreateClicked;
        buttons.Controls.Add(cancel); buttons.Controls.Add(create);
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        AddRow(layout, 8, "", buttons);
        Controls.Add(layout);
        AcceptButton = create; CancelButton = cancel;
        UpdateCliPath();
        RefreshPreview();
    }

    private static TableLayoutPanel BrowseRow(TextBox box, Button button)
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1 };
        row.ColumnStyles.Add(new(SizeType.Percent, 100));
        row.ColumnStyles.Add(new(SizeType.AutoSize));
        row.Controls.Add(box, 0, 0);
        row.Controls.Add(button, 1, 0);
        return row;
    }

    private void AddRow(TableLayoutPanel panel, int row, string label, Control editor)
    {
        panel.RowStyles.Add(new(SizeType.AutoSize));
        var caption = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 8, 7) };
        editor.Margin = new Padding(3, 5, 3, 5);
        panel.Controls.Add(caption, 0, row);
        panel.Controls.Add(editor, 1, row);
    }

    private void BrowseParent(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog { SelectedPath = Directory.Exists(parent.Text) ? parent.Text : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        if (dialog.ShowDialog(this) == DialogResult.OK) parent.Text = dialog.SelectedPath;
    }

    private void ChangeCli(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select the trusted Engine2D CLI from this engine checkout",
            Filter = "Engine2D CLI (Engine2D.Cli.csproj; Engine2D.Cli.dll)|Engine2D.Cli.csproj;Engine2D.Cli.dll",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { ProjectLauncher.SetCliPath(dialog.FileName); UpdateCliPath(); RefreshPreview(); }
        catch (InvalidDataException error) { MessageBox.Show(this, error.Message, "Invalid CLI", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void UpdateCliPath()
    {
        cliPath.Text = ProjectLauncher.GetCliPath(repositoryRoot);
    }

    private void RefreshPreview()
    {
        try
        {
            string path = Path.GetFullPath(Path.Combine(parent.Text, name.Text));
            destination.Text = path + (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any() ? "  (folder is not empty)" : "");
            string runtime = ProjectLauncher.RuntimePath(repositoryRoot);
            reference.Text = "Engine2D.Runtime → " + (File.Exists(runtime)
                ? Path.GetRelativePath(path, runtime).Replace('\\', '/') : "not found");
        }
        catch { destination.Text = "Enter a valid destination"; reference.Text = "Runtime project reference will be checked after creation."; }
    }

    private async void CreateClicked(object? sender, EventArgs e)
    {
        try
        {
            ProjectPreset selected = (ProjectPreset)preset.SelectedItem!;
            Enabled = false;
            UseWaitCursor = true;
            CreatedProjectPath = await ProjectLauncher.CreateProjectAsync(parent.Text, name.Text, selected.Id, repositoryRoot);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or InvalidOperationException or TimeoutException)
        {
            MessageBox.Show(this, error.Message, "Could not create project", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { Enabled = true; UseWaitCursor = false; }
    }

    private sealed record ProjectPreset(string Name, string Id)
    {
        public override string ToString() => Name;
    }
}
