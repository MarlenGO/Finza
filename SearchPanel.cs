namespace Finza;

class FileRow
{
    public string Path;
    public string Name;
    public bool IsDir;
    public long Size;
    public DateTime Modified;
}

// Группы расширений
static class FileTypes
{
    public static readonly string[] Documents = { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".rtf", ".odt", ".ods", ".odp", ".csv", ".md", ".epub", ".djvu", ".fb2" };
    public static readonly string[] Images = { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic", ".svg", ".tif", ".tiff", ".ico" };
    public static readonly string[] Video = { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv", ".m4v" };
    public static readonly string[] Music = { ".mp3", ".flac", ".wav", ".ogg", ".m4a", ".aac", ".wma" };
    public static readonly string[] Archives = { ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso" };
    public static readonly string[] Installers = { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle" };
}

// Страница поиска
class SearchPanel : UserControl
{
    public event Action<string> StatusChanged;

    readonly TextBox searchBox;
    static readonly string[] Filters = { null, "dir", "doc", "img", "video", "zip", "exe" };
    readonly Segmented typeSwitch = new Segmented("Всё", "Папки", "Документы", "Картинки", "Видео", "Архивы", "Программы");
    readonly Panel driveHolder = new Panel { Dock = DockStyle.Right, Width = 10, BackColor = Theme.Background };
    readonly PreviewPane preview = new PreviewPane { Dock = DockStyle.Right };
    Segmented driveSwitch;
    List<string> drives = new();
    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        VirtualMode = true,
        HideSelection = false
    };
    readonly Label emptyLabel = new Label
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = Theme.Large,
        ForeColor = Theme.Muted,
        BackColor = Theme.Surface
    };
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 200 };

    List<FileRow> rows = new();
    int searchVersion;
    int sortColumn = -1;
    bool sortDesc;
    string typeFilter;
    string indexInfo = "";

    public SearchPanel()
    {
        BackColor = Theme.Background;

        var header = Theme.MakeHeader("Поиск", "Находит файлы и папки на всех дисках — даже там, куда не заглядывает поиск Windows.");
        var boxPanel = Theme.MakeSearchBox("Что ищем? Например: steamapps, договор, отчёт 2024", out searchBox, true);
        boxPanel.Dock = DockStyle.Fill;
        // Строка поиска и диски справа
        var boxRow = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Theme.Background };
        boxRow.Controls.Add(boxPanel);
        boxRow.Controls.Add(driveHolder);

        // Фильтры по типу и диску
        var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 12, 0, 0), BackColor = Theme.Background, WrapContents = false };
        filters.Controls.Add(typeSwitch);
        typeSwitch.Changed += i =>
        {
            typeFilter = Filters[i];
            Search();
        };
        var filterRow = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Theme.Background };
        filterRow.Controls.Add(filters);

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Имя", 280);
        list.Columns.Add("Изменён", 140);
        list.Columns.Add("Размер", 90, HorizontalAlignment.Right);
        list.Columns.Add("Папка", 300);

        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(6, 8, 6, 8) };
        card.Controls.Add(list);
        card.Controls.Add(emptyLabel);
        var spacer = new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Theme.Background };
        var gap = new Panel { Dock = DockStyle.Right, Width = 12, BackColor = Theme.Background };
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        body.Controls.Add(card);
        body.Controls.Add(gap);
        body.Controls.Add(preview);

        Controls.Add(body);
        Controls.Add(spacer);
        Controls.Add(filterRow);
        Controls.Add(boxRow);
        Controls.Add(header);

        list.RetrieveVirtualItem += (s, e) =>
        {
            var row = rows[e.ItemIndex];
            var item = new ListViewItem(row.Name, ShellIcons.GetIndex(row.Name, row.IsDir));
            item.SubItems.Add(ShellUtil.FormatDate(row.Modified));
            item.SubItems.Add(row.IsDir ? "" : ShellUtil.FormatSize(row.Size));
            item.SubItems.Add(System.IO.Path.GetDirectoryName(row.Path) ?? "");
            e.Item = item;
        };
        list.DoubleClick += (s, e) => OpenSelected();
        list.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                OpenSelected();
        };
        list.ColumnClick += (s, e) => SortBy(e.Column);
        list.SelectedIndexChanged += (s, e) => preview.ShowFile(Selected()?.Path);
        list.VirtualItemsSelectionRangeChanged += (s, e) => preview.ShowFile(Selected()?.Path);

        var menu = new ContextMenuStrip { Font = Theme.Base };
        menu.Items.Add("Открыть", null, (s, e) => OpenSelected());
        menu.Items.Add("Показать в папке", null, (s, e) =>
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

        searchBox.TextChanged += (s, e) =>
        {
            timer.Stop();
            timer.Start();
        };
        searchBox.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                timer.Stop();
                Search();
            }
            else if (e.KeyCode == Keys.Down && rows.Count > 0)
            {
                // Стрелка вниз — в результаты
                list.Focus();
                list.SelectedIndices.Clear();
                list.SelectedIndices.Add(0);
                list.FocusedItem = list.Items[0];
            }
        };
        timer.Tick += (s, e) =>
        {
            timer.Stop();
            Search();
        };

        ShowRows(new List<FileRow>(), "");
    }

    public void Activate()
    {
        if (IsHandleCreated)
            BeginInvoke(() => searchBox.Focus());
        Search();
    }

    public void SetIndexInfo(string text)
    {
        indexInfo = text;
        if (rows.Count == 0)
            UpdateEmptyText(searchBox.Text.Trim());
    }

    public void UpdateDrives()
    {
        // Сегменты: все диски и каждый корень
        drives = Indexer.GetRoots();
        driveHolder.Controls.Clear();
        var names = drives.Select(r => r.Length <= 3 ? r.TrimEnd('\\') : Path.GetFileName(r.TrimEnd('\\'))).Prepend("Все диски").ToArray();
        driveSwitch = new Segmented(names) { Dock = DockStyle.Right };
        driveSwitch.Changed += i => Search();
        driveHolder.Width = drives.Count == 0 ? 0 : driveSwitch.Width + 10;
        driveHolder.Padding = new Padding(10, 5, 0, 5);
        if (drives.Count > 0)
            driveHolder.Controls.Add(driveSwitch);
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

    async void Search()
    {
        int version = ++searchVersion;
        string text = searchBox.Text.Trim();
        if (text.Length == 0)
        {
            ShowRows(new List<FileRow>(), text);
            StatusChanged?.Invoke("");
            return;
        }

        string scope = driveSwitch != null && driveSwitch.SelectedIndex > 0 ? drives[driveSwitch.SelectedIndex - 1] : null;
        string filter = typeFilter;
        List<FileRow> result;
        try
        {
            result = await Task.Run(() => Query(text, scope, filter));
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("Ошибка поиска: " + ex.Message);
            return;
        }
        if (version != searchVersion)
            return; // пришёл новый запрос

        ShowRows(result, text);
        StatusChanged?.Invoke(result.Count >= 1000
            ? "Показаны первые 1000 — уточните запрос"
            : "Найдено: " + result.Count);
    }

    void ShowRows(List<FileRow> result, string text)
    {
        rows = result;
        sortColumn = -1;
        list.SelectedIndices.Clear();
        preview.ShowFile(null);
        list.VirtualListSize = rows.Count;
        list.Invalidate();
        list.Visible = rows.Count > 0;
        emptyLabel.Visible = rows.Count == 0;
        UpdateEmptyText(text);
    }

    void UpdateEmptyText(string text)
    {
        emptyLabel.Text = text.Length == 0
            ? "Начните вводить имя файла или папки\r\nМожно несколько слов: «отчёт 2024»\r\n\r\n" + indexInfo
            : $"По запросу «{text}» ничего не нашлось\r\nПопробуйте часть слова или другой фильтр";
    }

    static string[] ExtsFor(string filter) => filter switch
    {
        "doc" => FileTypes.Documents,
        "img" => FileTypes.Images,
        "video" => FileTypes.Video,
        "music" => FileTypes.Music,
        "zip" => FileTypes.Archives,
        "exe" => FileTypes.Installers.Append(".lnk").Append(".bat").ToArray(),
        _ => null
    };

    // Каждое слово должно быть в имени
    static List<FileRow> Query(string text, string scope, string filter)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var longWords = words.Where(w => w.Length >= 3).ToList();
        var shortWords = words.Where(w => w.Length < 3).ToList();

        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        string sql;
        if (longWords.Count > 0)
        {
            // Подстроки через trigram-индекс
            sql = @"SELECT f.path, f.name, f.is_dir, f.size, f.mtime
                    FROM files_fts JOIN files f ON f.id = files_fts.rowid
                    WHERE files_fts MATCH $match";
            cmd.Parameters.AddWithValue("$match", string.Join(" ", longWords.Select(w => "\"" + w.Replace("\"", "\"\"") + "\"")));
        }
        else
        {
            // Только короткие слова — по началу имени
            sql = @"SELECT f.path, f.name, f.is_dir, f.size, f.mtime
                    FROM files f
                    WHERE f.name >= $lo AND f.name < $hi";
            cmd.Parameters.AddWithValue("$lo", shortWords[0]);
            cmd.Parameters.AddWithValue("$hi", shortWords[0] + "￿");
            shortWords.RemoveAt(0);
        }

        for (int i = 0; i < shortWords.Count; i++)
        {
            sql += $" AND f.name LIKE $s{i}";
            cmd.Parameters.AddWithValue("$s" + i, "%" + shortWords[i] + "%");
        }

        if (filter == "dir")
            sql += " AND f.is_dir = 1";
        else if (filter != null)
            sql += " AND f.ext IN (" + string.Join(",", ExtsFor(filter).Select(e => "'" + e + "'")) + ")";

        if (scope != null)
        {
            sql += " AND substr(f.path, 1, $slen) = $scope COLLATE NOCASE";
            cmd.Parameters.AddWithValue("$scope", scope);
            cmd.Parameters.AddWithValue("$slen", scope.Length);
        }

        sql += @" ORDER BY CASE WHEN f.name = $text THEN 0
                                WHEN substr(f.name, 1, $len) = $first COLLATE NOCASE THEN 1
                                ELSE 2 END, length(f.name), f.name
                  LIMIT 1000";
        cmd.Parameters.AddWithValue("$text", text);
        cmd.Parameters.AddWithValue("$first", words[0]);
        cmd.Parameters.AddWithValue("$len", words[0].Length);
        cmd.CommandText = sql;

        var result = new List<FileRow>();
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
            1 => (a, b) => a.Modified.CompareTo(b.Modified),
            2 => (a, b) => a.Size.CompareTo(b.Size),
            3 => (a, b) => string.Compare(a.Path, b.Path, StringComparison.CurrentCultureIgnoreCase),
            _ => (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase)
        };
        rows.Sort(compare);
        if (sortDesc)
            rows.Reverse();
        list.Invalidate();
    }
}
