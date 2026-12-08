namespace Finza;

// Журнал уборки с отменой
class JournalPanel : UserControl
{
    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        HideSelection = false,
        BorderStyle = BorderStyle.None
    };

    public JournalPanel()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
        var undoButton = new Button { Text = "Отменить", AutoSize = true };
        var refreshButton = new Button { Text = "Обновить", AutoSize = true };
        bar.Controls.Add(undoButton);
        bar.Controls.Add(refreshButton);
        bar.Controls.Add(new Label { Text = "Выделите записи (Shift/Ctrl — несколько) и нажмите «Отменить».", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });

        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Файл", 220);
        list.Columns.Add("Действие", 110);
        list.Columns.Add("Откуда", 300);
        list.Columns.Add("Куда", 300);
        list.Columns.Add("Когда", 120);
        list.Columns.Add("Состояние", 100);
        Controls.Add(list);
        Controls.Add(bar);

        undoButton.Click += (s, e) => UndoSelected();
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
            item.SubItems.Add(row.Action == "move" ? "Перемещение" : "В корзину");
            item.SubItems.Add(Path.GetDirectoryName(row.Src));
            item.SubItems.Add(row.Dst == null ? "Корзина" : Path.GetDirectoryName(row.Dst));
            item.SubItems.Add(ShellUtil.FormatDate(row.Time));
            item.SubItems.Add(row.Undone ? "Отменено" : "");
            if (row.Undone)
                item.ForeColor = SystemColors.GrayText;
            item.Tag = row;
            list.Items.Add(item);
        }
        list.EndUpdate();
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
