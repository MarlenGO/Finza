namespace Finza;

class FileRow
{
    public string Path;
    public string Name;
    public bool IsDir;
    public long Size;
    public DateTime Modified;
}

// Результаты поиска, таблица как в Проводнике
class SearchPanel : UserControl
{
    public event Action<string> StatusChanged;

    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        VirtualMode = true,
        HideSelection = false,
        BorderStyle = BorderStyle.None
    };

    List<FileRow> rows = new();
    int searchVersion;
    int sortColumn = -1;
    bool sortDesc;

    public SearchPanel()
    {
        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Имя", 280);
        list.Columns.Add("Папка", 360);
        list.Columns.Add("Тип", 150);
        list.Columns.Add("Размер", 90, HorizontalAlignment.Right);
        list.Columns.Add("Дата изменения", 120);
        Controls.Add(list);

        list.RetrieveVirtualItem += (s, e) =>
        {
            var row = rows[e.ItemIndex];
            var item = new ListViewItem(row.Name, ShellIcons.GetIndex(row.Name, row.IsDir));
            item.SubItems.Add(System.IO.Path.GetDirectoryName(row.Path) ?? "");
            item.SubItems.Add(ShellIcons.GetTypeName(row.Name, row.IsDir));
            item.SubItems.Add(row.IsDir ? "" : ShellUtil.FormatSize(row.Size));
            item.SubItems.Add(ShellUtil.FormatDate(row.Modified));
            e.Item = item;
        };

        list.DoubleClick += (s, e) => OpenSelected();
        list.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                OpenSelected();
        };
        list.ColumnClick += (s, e) => SortBy(e.Column);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть", null, (s, e) => OpenSelected());
        menu.Items.Add("Показать в проводнике", null, (s, e) =>
        {
            var row = Selected();
            if (row != null)
                ShellUtil.ShowInExplorer(row.Path);
        });
        menu.Items.Add("Копировать путь", null, (s, e) =>
        {
            var row = Selected();
            if (row != null)
                Clipboard.SetText(row.Path);
        });
        menu.Opening += (s, e) => e.Cancel = Selected() == null;
        list.ContextMenuStrip = menu;
    }

    FileRow Selected()
    {
        if (list.SelectedIndices.Count == 0)
            return null;
        return rows[list.SelectedIndices[0]];
    }

    void OpenSelected()
    {
        var row = Selected();
        if (row != null)
            ShellUtil.Open(row.Path);
    }

    // scope — ограничить диском/папкой, может быть null
    public async void Search(string text, string scope)
    {
        int version = ++searchVersion;
        text = text.Trim();
        if (text.Length == 0)
        {
            ShowRows(new List<FileRow>());
            StatusChanged?.Invoke("");
            return;
        }

        var result = await Task.Run(() => Query(text, scope));
        if (version != searchVersion)
            return; // пришёл новый запрос

        ShowRows(result);
        string where = scope == null ? "" : " в " + scope;
        StatusChanged?.Invoke(result.Count >= 1000
            ? "Показаны первые 1000 результатов" + where
            : "Найдено: " + result.Count + where);
    }

    void ShowRows(List<FileRow> result)
    {
        rows = result;
        sortColumn = -1;
        list.SelectedIndices.Clear();
        list.VirtualListSize = rows.Count;
        list.Invalidate();
    }

    static List<FileRow> Query(string text, string scope)
    {
        var result = new List<FileRow>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();

        string scopeSql = scope == null ? "" : " AND substr(f.path, 1, $slen) = $scope COLLATE NOCASE";
        string orderSql = @" ORDER BY CASE WHEN f.name = $text THEN 0
                                           WHEN substr(f.name, 1, $len) = $text COLLATE NOCASE THEN 1
                                           ELSE 2 END, length(f.name), f.name
                             LIMIT 1000";

        if (text.Length >= 3)
        {
            // Подстрока через trigram-индекс
            cmd.CommandText = @"SELECT f.path, f.name, f.is_dir, f.size, f.mtime
                                FROM files_fts JOIN files f ON f.id = files_fts.rowid
                                WHERE files_fts MATCH $match" + scopeSql + orderSql;
            cmd.Parameters.AddWithValue("$match", "\"" + text.Replace("\"", "\"\"") + "\"");
        }
        else
        {
            // Короткий запрос — только начало имени
            cmd.CommandText = @"SELECT f.path, f.name, f.is_dir, f.size, f.mtime
                                FROM files f
                                WHERE f.name >= $lo AND f.name < $hi" + scopeSql + orderSql;
            cmd.Parameters.AddWithValue("$lo", text);
            cmd.Parameters.AddWithValue("$hi", text + "￿");
        }
        cmd.Parameters.AddWithValue("$text", text);
        cmd.Parameters.AddWithValue("$len", text.Length);
        if (scope != null)
        {
            cmd.Parameters.AddWithValue("$scope", scope);
            cmd.Parameters.AddWithValue("$slen", scope.Length);
        }

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new FileRow
            {
                Path = reader.GetString(0),
                Name = reader.GetString(1),
                IsDir = reader.GetInt64(2) == 1,
                Size = reader.GetInt64(3),
                Modified = Db.FromDb(reader.GetInt64(4))
            });
        }
        return result;
    }

    void SortBy(int column)
    {
        sortDesc = column == sortColumn && !sortDesc;
        sortColumn = column;

        Comparison<FileRow> compare = column switch
        {
            1 => (a, b) => string.Compare(a.Path, b.Path, StringComparison.CurrentCultureIgnoreCase),
            2 => (a, b) => string.Compare(System.IO.Path.GetExtension(a.Name), System.IO.Path.GetExtension(b.Name), StringComparison.OrdinalIgnoreCase),
            3 => (a, b) => a.Size.CompareTo(b.Size),
            4 => (a, b) => a.Modified.CompareTo(b.Modified),
            _ => (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase)
        };
        rows.Sort(compare);
        if (sortDesc)
            rows.Reverse();
        list.Invalidate();
    }
}
