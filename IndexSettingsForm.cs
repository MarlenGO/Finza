namespace Finza;

// Выбор дисков и папок для индекса
class IndexSettingsForm : RoundForm
{
    readonly ListBox list = new ListBox
    {
        Dock = DockStyle.Fill,
        DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = Theme.RowHeight,
        IntegralHeight = false,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        Font = Theme.Base
    };
    readonly HashSet<string> marked = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Roots = new();

    public IndexSettingsForm(List<string> current)
    {
        Text = "Диски для поиска";
        StartPosition = FormStartPosition.CenterParent;
        Resizable = false;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Size = new Size(Theme.S(540), Theme.S(420));
        Padding = new Padding(1);
        Font = Theme.Base;
        BackColor = Theme.Background;

        // Список в рамке
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(Theme.S(20), Theme.S(4), Theme.S(20), Theme.S(12)) };
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, BorderColor = Theme.Border, Padding = new Padding(1, Theme.S(4), 1, Theme.S(4)) };
        card.Controls.Add(new ScrollHost(list));
        body.Controls.Add(card);

        var footer = new DialogFooter();
        var ok = new PillButton("Готово", ButtonKind.Primary) { DialogResult = DialogResult.OK };
        var cancel = new PillButton("Отмена", ButtonKind.Tinted) { DialogResult = DialogResult.Cancel };
        var add = new PillButton("Добавить папку…", ButtonKind.Tinted) { Glyph = Theme.GlyphAdd };
        footer.AddLeft(add);
        footer.AddRight(cancel).AddRight(ok);
        AcceptButton = ok;
        CancelButton = cancel;

        Controls.Add(body);
        Controls.Add(footer);
        AddTitleBar(Text);

        // Все готовые диски
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady)
                continue;
            if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)
                continue;
            string root = drive.RootDirectory.FullName;
            list.Items.Add(root);
            if (current.Count == 0 || current.Contains(root, StringComparer.OrdinalIgnoreCase))
                marked.Add(root);
        }
        foreach (string root in current)
        {
            if (!list.Items.Contains(root))
            {
                list.Items.Add(root);
                marked.Add(root);
            }
        }

        list.DrawItem += DrawRow;
        list.MouseDown += (s, e) =>
        {
            int index = list.IndexFromPoint(e.Location);
            if (index < 0)
                return;
            string root = (string)list.Items[index];
            if (!marked.Remove(root))
                marked.Add(root);
            list.Invalidate();
        };

        add.Click += (s, e) =>
        {
            using var dialog = new FolderBrowserDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK && !list.Items.Contains(dialog.SelectedPath))
            {
                list.Items.Add(dialog.SelectedPath);
                marked.Add(dialog.SelectedPath);
            }
        };

        ok.Click += (s, e) =>
        {
            Roots = list.Items.Cast<string>().Where(marked.Contains).ToList();
        };
    }

    // Галочка, значок, путь
    void DrawRow(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0)
            return;
        var g = e.Graphics;
        var r = e.Bounds;
        string root = (string)list.Items[e.Index];
        using (var back = new SolidBrush(Theme.Surface))
            g.FillRectangle(back, r);
        int box = Theme.S(18);
        Theme.DrawCheck(g, new Rectangle(r.X + Theme.S(14), r.Y + (r.Height - box) / 2, box, box), marked.Contains(root));
        var icons = ShellIcons.Small;
        int iconIndex = ShellIcons.GetIndex(root, true);
        int x = r.X + Theme.S(14) + box + Theme.S(12);
        if (iconIndex >= 0 && iconIndex < icons.Images.Count)
        {
            icons.Draw(g, x, r.Y + (r.Height - icons.ImageSize.Height) / 2, iconIndex);
            x += icons.ImageSize.Width + Theme.S(4);
        }
        TextRenderer.DrawText(g, root, Theme.Base, new Rectangle(x, r.Y, r.Right - x - Theme.S(12), r.Height), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
        if (e.Index < list.Items.Count - 1)
        {
            using var pen = new Pen(Theme.Separator);
            g.DrawLine(pen, x, r.Bottom - 1, r.Right, r.Bottom - 1);
        }
    }
}
