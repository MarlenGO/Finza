namespace Finza;

// Журнал уборки с отменой
class JournalPanel : UserControl
{
    public event Action<string> StatusChanged;

    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        HideSelection = false
    };
    readonly EmptyView emptyLabel = new EmptyView(Theme.GlyphHistory) { Text = "Журнал пуст" };
    readonly PillButton undoButton = new PillButton("Вернуть на место", ButtonKind.Primary) { Glyph = Theme.GlyphUndo, Enabled = false };

    public JournalPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Журнал уборки");
        var refreshButton = new PillButton("", ButtonKind.Subtle) { Glyph = Theme.GlyphRefresh };
        Theme.Tip(refreshButton, "Обновить");
        header.AddAction(undoButton);
        header.AddAction(refreshButton);

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Файл", 240);
        list.Columns.Add("Действие", 120);
        list.Columns.Add("Откуда", 260);
        list.Columns.Add("Куда", 260);
        list.Columns.Add("Время", 90);
        var listHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        listHost.Controls.Add(new ScrollHost(list));
        listHost.Controls.Add(emptyLabel);

        Controls.Add(listHost);
        Controls.Add(header);

        undoButton.Click += (s, e) => UndoSelected();
        // Активна, если есть что вернуть
        list.SelectedIndexChanged += (s, e) =>
        {
            int count = Selected().Count;
            undoButton.Enabled = count > 0;
            undoButton.Text = count > 1 ? $"Вернуть на место: {count}" : "Вернуть на место";
        };
        list.DoubleClick += (s, e) => UndoSelected();
        refreshButton.Click += (s, e) => Reload();

        var menu = new ContextMenuStrip();
        menu.Opening += (s, e) =>
        {
            menu.Items.Clear();
            var item = list.SelectedItems.Count > 0 ? (JournalRow)list.SelectedItems[0].Tag : null;
            if (item == null)
            {
                e.Cancel = true;
                return;
            }
            menu.Items.Add("Вернуть на место", null, (s2, e2) => UndoSelected()).Enabled = Selected().Count > 0;
            string where = item.Undone ? item.Src : item.Dst;
            if (where != null)
                menu.Items.Add("Показать в папке", null, (s2, e2) => ShellUtil.ShowInExplorer(where));
            menu.Items.Add("Копировать путь", null, (s2, e2) => Clipboard.SetText(where ?? item.Src));
        };
        list.ContextMenuStrip = menu;
    }

    // Выделенные, которые ещё можно вернуть
    List<JournalRow> Selected()
    {
        return list.SelectedItems.Cast<ListViewItem>()
            .Select(i => (JournalRow)i.Tag)
            .Where(r => !r.Undone)
            .ToList();
    }

    public void Reload()
    {
        list.BeginUpdate();
        list.Items.Clear();
        list.Groups.Clear();
        var groups = new Dictionary<DateTime, ListViewGroup>();
        int active = 0;
        foreach (var row in Journal.Load())
        {
            // Хронология по дням
            var day = row.Time.Date;
            if (!groups.TryGetValue(day, out var group))
            {
                string date = ShellUtil.FormatDate(row.Time);
                int comma = date.IndexOf(',');
                group = new ListViewGroup(comma > 0 ? date[..comma] : date);
                groups[day] = group;
                list.Groups.Add(group);
            }
            string name = Path.GetFileName(row.Src);
            var item = new ListViewItem(name, ShellIcons.GetIndex(name, false), group);
            string action = row.Action == "move" ? "Перемещён" : "В корзину";
            item.SubItems.Add(row.Undone ? "Возвращён" : action);
            item.SubItems.Add(Path.GetDirectoryName(row.Src));
            item.SubItems.Add(row.Dst == null ? "Корзина" : Path.GetDirectoryName(row.Dst));
            item.SubItems.Add(row.Time.ToString("HH:mm"));
            if (row.Undone)
                item.ForeColor = Theme.Muted;
            else
                active++;
            item.Tag = row;
            list.Items.Add(item);
        }
        list.EndUpdate();
        Theme.FitColumns(list);
        list.Parent.Visible = list.Items.Count > 0;
        emptyLabel.Visible = list.Items.Count == 0;
        undoButton.Enabled = false;
        StatusChanged?.Invoke(list.Items.Count == 0 ? "" : $"Записей: {list.Items.Count}, можно вернуть: {active}");
    }

    void UndoSelected()
    {
        var rows = Selected();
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
        StatusChanged?.Invoke($"Возвращено: {rows.Count - errors.Count}");
        if (errors.Count > 0)
            Dialog.Info(this, "Не всё удалось вернуть", string.Join("\n", errors.Take(15)));
    }
}
