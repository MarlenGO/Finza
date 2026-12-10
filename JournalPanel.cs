namespace Finza;

// Журнал уборки с отменой
class JournalPanel : UserControl
{
    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        HideSelection = false
    };
    readonly Label emptyLabel = new Label
    {
        Dock = DockStyle.Fill,
        Text = "Пока пусто",
        TextAlign = ContentAlignment.MiddleCenter,
        Font = Theme.Large,
        ForeColor = Theme.Muted,
        BackColor = Theme.Surface
    };

    public JournalPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Журнал уборки");

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.ControlHeight + Theme.RowGap, BackColor = Theme.Background };
        var undoButton = Theme.MakeButton("Вернуть на место", true);
        var refreshButton = new PillButton("Обновить", ButtonKind.Gray);
        bar.Controls.Add(undoButton);
        bar.Controls.Add(refreshButton);

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Файл", 240);
        list.Columns.Add("Что сделано", 120);
        list.Columns.Add("Откуда", 280);
        list.Columns.Add("Куда", 280);
        list.Columns.Add("Когда", 130);
        list.Columns.Add("", 100);
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(6, 8, 6, 8) };
        card.Controls.Add(new ScrollHost(list));
        card.Controls.Add(emptyLabel);

        Controls.Add(card);
        Controls.Add(bar);
        Controls.Add(header);

        undoButton.Click += (s, e) => UndoSelected();
        // Активна только при выборе
        undoButton.Enabled = false;
        list.SelectedIndexChanged += (s, e) => undoButton.Enabled = list.SelectedItems.Count > 0;
        refreshButton.Click += (s, e) => Reload();
    }

    public void Reload()
    {
        list.BeginUpdate();
        list.Items.Clear();
        foreach (var row in Journal.Load())
        {
            string name = Path.GetFileName(row.Src);
            var item = new ListViewItem(name, ShellIcons.GetIndex(name, false));
            item.SubItems.Add(row.Action == "move" ? "Перемещён" : "В корзину");
            item.SubItems.Add(Path.GetDirectoryName(row.Src));
            item.SubItems.Add(row.Dst == null ? "Корзина" : Path.GetDirectoryName(row.Dst));
            item.SubItems.Add(ShellUtil.FormatDate(row.Time));
            item.SubItems.Add(row.Undone ? "Отменено" : "");
            if (row.Undone)
                item.ForeColor = Theme.Muted;
            item.Tag = row;
            list.Items.Add(item);
        }
        list.EndUpdate();
        list.Parent.Visible = list.Items.Count > 0;
        emptyLabel.Visible = list.Items.Count == 0;
    }

    void UndoSelected()
    {
        var rows = list.SelectedItems.Cast<ListViewItem>()
            .Select(i => (JournalRow)i.Tag)
            .Where(r => !r.Undone)
            .ToList();
        if (rows.Count == 0)
            return;

        var errors = new List<string>();
        foreach (var row in rows)
        {
            string error = Journal.Undo(row);
            if (error != null)
                errors.Add(Path.GetFileName(row.Src) + ": " + error);
        }
        Reload();
        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors.Take(15)), "Не всё удалось отменить",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
