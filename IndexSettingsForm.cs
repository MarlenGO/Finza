namespace Finza;

// Выбор дисков и папок для индекса
class IndexSettingsForm : Form
{
    readonly CheckedListBox list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };

    public List<string> Roots = new();

    public IndexSettingsForm(List<string> current)
    {
        Text = "Папки для индексирования";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(420, 320);
        Padding = new Padding(10);

        var label = new Label
        {
            Text = "Отметьте диски и папки, которые нужно индексировать:",
            Dock = DockStyle.Top,
            Height = 24
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 48,
            Padding = new Padding(0, 8, 0, 0)
        };
        var ok = new Button { Text = "ОК", DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel };
        var add = new Button { Text = "Добавить папку...", AutoSize = true };
        buttons.Controls.AddRange(new Control[] { cancel, ok, add });
        AcceptButton = ok;
        CancelButton = cancel;

        Controls.Add(list);
        Controls.Add(label);
        Controls.Add(buttons);
        list.BorderStyle = BorderStyle.FixedSingle;
        Theme.ApplyToForm(this);
        add.MinimumSize = new Size(0, 34);

        // Все готовые диски
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady)
                continue;
            if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)
                continue;
            bool isChecked = current.Count == 0 || current.Contains(drive.RootDirectory.FullName, StringComparer.OrdinalIgnoreCase);
            list.Items.Add(drive.RootDirectory.FullName, isChecked);
        }
        foreach (string root in current)
        {
            if (!list.Items.Contains(root))
                list.Items.Add(root, true);
        }

        add.Click += (s, e) =>
        {
            using var dialog = new FolderBrowserDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK)
                list.Items.Add(dialog.SelectedPath, true);
        };

        ok.Click += (s, e) =>
        {
            Roots = list.CheckedItems.Cast<string>().ToList();
        };
    }
}
