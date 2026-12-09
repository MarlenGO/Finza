namespace Finza;

// Выбор дисков и папок для индекса
class IndexSettingsForm : RoundForm
{
    readonly CheckedListBox list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };

    public List<string> Roots = new();

    public IndexSettingsForm(List<string> current)
    {
        Text = "Папки для индексирования";
        StartPosition = FormStartPosition.CenterParent;
        Resizable = false;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Size = new Size(500, 440);
        Padding = new Padding(20, 4, 20, 16);

        var label = new Label
        {
            Text = "Отметьте диски и папки, которые нужно индексировать:",
            Dock = DockStyle.Top,
            Height = 30,
            ForeColor = Theme.Muted
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 48,
            Padding = new Padding(0, 8, 0, 0)
        };
        var ok = new PillButton("Готово", ButtonKind.Primary) { DialogResult = DialogResult.OK, Margin = new Padding(8, 0, 0, 0) };
        var cancel = new PillButton("Отмена", ButtonKind.Gray) { DialogResult = DialogResult.Cancel, Margin = new Padding(8, 0, 0, 0) };
        var add = new PillButton("Добавить папку…", ButtonKind.Tinted) { Margin = new Padding(8, 0, 0, 0) };
        buttons.Controls.AddRange(new Control[] { ok, cancel, add });
        AcceptButton = ok;
        CancelButton = cancel;

        // Список на белой карточке
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Radius = 12, Padding = new Padding(14, 10, 10, 10) };
        card.Controls.Add(list);
        list.BackColor = Theme.Surface;
        Controls.Add(card);
        Controls.Add(label);
        Controls.Add(buttons);
        list.BorderStyle = BorderStyle.None;
        Theme.ApplyToForm(this);
        AddTitleBar(Text);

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
