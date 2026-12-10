namespace Finza;

class FileRow
{
    public string Path;
    public string Name;
    public bool IsDir;
    public long Size;
    public DateTime Modified;
    public string Snippet;    // фрагмент текста
    public string Reason;     // почему подходит
    public bool FromText;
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
    readonly Segmented modeSwitch = new Segmented("По имени", "По тексту", "Везде", "Умный");
    ParsedQuery aiQuery;
    int columnsMode = -1;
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

    public SearchPanel()
    {
        BackColor = Theme.Background;

        var header = Theme.MakeHeader("Поиск");
        var boxPanel = Theme.MakeSearchBox(out searchBox, true);
        boxPanel.Dock = DockStyle.Fill;
        var boxRow = new Panel { Dock = DockStyle.Top, Height = boxPanel.Height, BackColor = Theme.Background };
        boxRow.Controls.Add(boxPanel);
        boxRow.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 12, BackColor = Theme.Background });
        boxRow.Controls.Add(driveHolder);

        // Тип слева, диски справа
        typeSwitch.Dock = DockStyle.Left;
        typeSwitch.Margin = Padding.Empty;
        typeSwitch.Changed += i =>
        {
            typeFilter = Filters[i];
            Search();
        };
        // Режим, затем тип
        var modeRow = new Panel { Dock = DockStyle.Top, Height = Theme.ControlHeight + Theme.RowGap, BackColor = Theme.Background, Padding = new Padding(0, Theme.RowGap, 0, 0) };
        modeSwitch.Dock = DockStyle.Left;
        modeSwitch.Margin = Padding.Empty;
        modeRow.Controls.Add(modeSwitch);
        var filterRow = new Panel { Dock = DockStyle.Top, Height = Theme.ControlHeight + 2 * Theme.RowGap, BackColor = Theme.Background, Padding = new Padding(0, Theme.RowGap, 0, Theme.RowGap) };
        filterRow.Controls.Add(typeSwitch);
        modeSwitch.SelectedIndex = int.TryParse(Db.GetSetting("search_mode"), out int savedMode) ? Math.Clamp(savedMode, 0, 3) : 0;
        modeSwitch.Changed += i =>
        {
            Db.SetSetting("search_mode", i.ToString());
            aiQuery = null;
            Search();
        };

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        SetColumns(0);

        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(6, 8, 6, 8) };
        card.Controls.Add(new ScrollHost(list));
        card.Controls.Add(emptyLabel);
        var gap = new PreviewSplitter(preview, "preview_width");
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        body.Controls.Add(card);
        body.Controls.Add(gap);
        body.Controls.Add(preview);

        Controls.Add(body);
        Controls.Add(filterRow);
        Controls.Add(modeRow);
        Controls.Add(boxRow);
        Controls.Add(header);

        list.RetrieveVirtualItem += (s, e) =>
        {
            var row = rows[e.ItemIndex];
            var item = new ListViewItem(row.Name, ShellIcons.GetIndex(row.Name, row.IsDir));
            if (columnsMode == 0)
            {
                item.SubItems.Add(ShellUtil.FormatDate(row.Modified));
                item.SubItems.Add(row.IsDir ? "" : ShellUtil.FormatSize(row.Size));
            }
            else
            {
                item.SubItems.Add(row.Reason ?? "");
                item.SubItems.Add(row.Snippet ?? (row.FromText ? "…" : ""));
            }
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
        menu.Items.Add("Свойства", null, (s, e) =>
        {
            if (Selected() is { } row)
                ShellUtil.ShowProperties(row.Path);
        });
        menu.Items.Add("Переиндексировать текст", null, (s, e) =>
        {
            if (Selected() is not { } row)
                return;
            int count = ContentIndex.Reindex(row.Path);
            StatusChanged?.Invoke(row.IsDir ? $"Текст документов в папке встанет в очередь: {count}" : "Файл встал в очередь индексации");
        });
        menu.Opening += (s, e) => e.Cancel = Selected() == null;
        list.ContextMenuStrip = menu;

        searchBox.TextChanged += (s, e) =>
        {
            aiQuery = null;
            timer.Stop();
            timer.Start();
        };
        searchBox.KeyDown += async (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                timer.Stop();
                // Умный режим: Enter — к Gemini, если разрешено
                if (modeSwitch.SelectedIndex == 3 && QueryParser.AiMode == "cloud" && searchBox.Text.Trim().Length > 0)
                {
                    StatusChanged?.Invoke("Gemini разбирает запрос...");
                    var (q, error) = await QueryParser.ParseWithGemini(searchBox.Text.Trim());
                    aiQuery = q;
                    if (q == null)
                        StatusChanged?.Invoke(error);
                }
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

    public void UpdateDrives()
    {
        // Сегменты: все диски и каждый корень
        drives = Indexer.GetRoots();
        driveHolder.Controls.Clear();
        var names = drives.Select(r => r.Length <= 3 ? r.TrimEnd('\\') : Path.GetFileName(r.TrimEnd('\\'))).Prepend("Все диски").ToArray();
        driveSwitch = new Segmented(names) { Dock = DockStyle.Right };
        driveSwitch.Height = 40;
        driveSwitch.Changed += i => Search();
        driveHolder.Width = drives.Count == 0 ? 0 : driveSwitch.Width;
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

    // Колонки: 0 — по имени, 1 — с фрагментом
    void SetColumns(int kind)
    {
        if (columnsMode == kind)
            return;
        columnsMode = kind;
        list.Columns.Clear();
        if (kind == 0)
        {
            list.Columns.Add("Имя", 280);
            list.Columns.Add("Изменён", 140);
            list.Columns.Add("Размер", 90, HorizontalAlignment.Right);
            list.Columns.Add("Папка", 300);
        }
        else
        {
            // Папка последней, она сжимается
            list.Columns.Add("Имя", 170);
            list.Columns.Add("Почему", 110);
            list.Columns.Add("Найдено", 300);
            list.Columns.Add("Папка", 160);
        }
        Theme.FitColumns(list);
    }

    async void Search()
    {
        int version = ++searchVersion;
        string text = searchBox.Text.Trim();
        int mode = modeSwitch.SelectedIndex;
        bool aiOff = mode == 3 && QueryParser.AiMode == "off";
        if (aiOff)
            mode = 2;
        if (text.Length == 0)
        {
            SetColumns(mode == 0 ? 0 : 1);
            ShowRows(new List<FileRow>(), text);
            StatusChanged?.Invoke(aiOff ? "Умный поиск выключен в Настройках, ищу везде" : "");
            return;
        }

        string scope = driveSwitch != null && driveSwitch.SelectedIndex > 0 ? drives[driveSwitch.SelectedIndex - 1] : null;
        string filter = typeFilter;
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        ParsedQuery parsed = mode == 3 ? aiQuery ?? QueryParser.Parse(text) : null;
        List<FileRow> result;
        long pending = 0;
        try
        {
            result = await Task.Run(() =>
            {
                if (mode > 0)
                    ContentIndex.Stats().TryGetValue("pending", out pending);
                return mode switch
                {
                    0 => Query(text, scope, filter),
                    1 => TextQuery(words, scope, filter),
                    2 => Merge(Query(text, scope, filter), TextQuery(words, scope, filter), null),
                    _ => SmartQuery(parsed, scope, filter)
                };
            });
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("Ошибка поиска: " + ex.Message);
            return;
        }
        if (version != searchVersion)
            return; // пришёл новый запрос

        SetColumns(mode == 0 ? 0 : 1);
        ShowRows(result, text);
        string status = result.Count >= 1000 ? "Показаны первые 1000. Уточните запрос, чтобы увидеть остальные" : "Найдено: " + result.Count;
        if (parsed != null && !parsed.IsEmpty)
            status = (parsed.ByAi ? "Gemini понял: " : "Понял: ") + parsed.Describe() + "   " + status;
        if (aiOff)
            status = "Умный поиск выключен в Настройках, ищу везде.   " + status;
        if (mode > 0 && pending > 0)
            status += $".   Текст документов ещё индексируется, в очереди {pending:N0}";
        StatusChanged?.Invoke(status);
        LoadSnippets(version, parsed?.Words ?? words);
    }

    // Фрагменты текста для первых строк
    async void LoadSnippets(int version, List<string> words)
    {
        var targets = rows.Where(r => r.FromText && r.Snippet == null).Take(40).ToList();
        foreach (var chunk in targets.Chunk(5))
        {
            await Task.Run(() =>
            {
                foreach (var row in chunk)
                    row.Snippet = ContentIndex.Snippet(row.Path, words);
            });
            if (version != searchVersion)
                return;
            list.Invalidate();
        }
    }

    static List<FileRow> TextQuery(List<string> words, string scope, string filter)
    {
        if (filter == "dir")
            return new List<FileRow>();
        return ContentIndex.Search(words, ExtsFor(filter), null, null, scope)
            .Select(h => new FileRow { Path = h.Path, Name = h.Name, Size = h.Size, Modified = h.Modified, FromText = true, Reason = "в тексте" })
            .ToList();
    }

    // Сначала совпадения в имени
    static List<FileRow> Merge(List<FileRow> byName, List<FileRow> byText, string extra, bool hasWords = true)
    {
        var textPaths = new HashSet<string>(byText.Select(r => r.Path), StringComparer.OrdinalIgnoreCase);
        var result = new List<FileRow>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in byName)
        {
            r.FromText = textPaths.Contains(r.Path);
            r.Reason = !hasWords ? null : r.FromText ? "в имени и в тексте" : "в имени";
            result.Add(r);
            seen.Add(r.Path);
        }
        foreach (var r in byText)
        {
            if (seen.Add(r.Path))
                result.Add(r);
        }
        if (extra != null)
        {
            foreach (var r in result)
                r.Reason = r.Reason == null ? extra : r.Reason + ", " + extra;
        }
        return result.Take(1000).ToList();
    }

    // Запрос обычным языком: фильтры из ParsedQuery
    static List<FileRow> SmartQuery(ParsedQuery q, string scope, string filter)
    {
        string where = q.Folder ?? q.Drive ?? scope;
        string[] exts = q.Exts ?? (filter != null && filter != "dir" ? ExtsFor(filter) : null);
        if (q.Kinds.Count > 0)
        {
            // Действия с файлом — из истории
            var events = ActivityLog.Query(new ActivityFilter
            {
                Words = q.Words, Exts = exts, Kinds = q.Kinds, From = q.From, To = q.To, Drive = q.Drive, Folder = q.Folder ?? scope, DirsOnly = filter == "dir"
            }, 1000);
            return events.GroupBy(e => e.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .Select(e => new FileRow
                {
                    Path = e.Path, Name = e.Name, IsDir = e.IsDir, Size = e.Size, Modified = e.Time,
                    Reason = ActivityLog.KindName(e.Kind) + " " + ShellUtil.FormatDate(e.Time).ToLowerInvariant()
                }).ToList();
        }

        var parts = new List<string>();
        if (q.TypeName != null)
            parts.Add(q.TypeName);
        if (q.PeriodName != null)
            parts.Add("изменён " + q.PeriodName);
        string extra = parts.Count > 0 ? string.Join(", ", parts) : null;
        string text = string.Join(" ", q.Words);
        var byName = Query(text, where, filter, exts, q.From, q.To);
        var byText = q.Words.Count > 0 && filter != "dir"
            ? ContentIndex.Search(q.Words, exts, q.From, q.To, where)
                .Select(h => new FileRow { Path = h.Path, Name = h.Name, Size = h.Size, Modified = h.Modified, FromText = true, Reason = "в тексте" }).ToList()
            : new List<FileRow>();
        return Merge(byName, byText, extra, q.Words.Count > 0);
    }

    void ShowRows(List<FileRow> result, string text)
    {
        rows = result;
        sortColumn = -1;
        list.SelectedIndices.Clear();
        preview.ShowFile(null);
        list.VirtualListSize = rows.Count;
        list.Invalidate();
        list.Parent.Visible = rows.Count > 0;
        emptyLabel.Visible = rows.Count == 0;
        UpdateEmptyText(text);
    }

    void UpdateEmptyText(string text)
    {
        emptyLabel.Text = text.Length == 0 ? "" : "Ничего не найдено";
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
    public static List<FileRow> Query(string text, string scope, string filter, string[] exts = null, DateTime? from = null, DateTime? to = null)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // Без слов — только фильтры, свежие сверху
        bool noWords = words.Length == 0;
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
        else if (noWords)
        {
            sql = "SELECT f.path, f.name, f.is_dir, f.size, f.mtime FROM files f WHERE 1=1";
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
        else if (exts != null)
            sql += " AND f.ext IN (" + string.Join(",", exts.Select(e => "'" + e.Replace("'", "") + "'")) + ")";
        else if (filter != null)
            sql += " AND f.ext IN (" + string.Join(",", ExtsFor(filter).Select(e => "'" + e + "'")) + ")";
        if (from != null)
        {
            sql += " AND f.mtime >= $from";
            cmd.Parameters.AddWithValue("$from", from.Value.ToUniversalTime().Ticks);
        }
        if (to != null)
        {
            sql += " AND f.mtime < $to";
            cmd.Parameters.AddWithValue("$to", to.Value.ToUniversalTime().Ticks);
        }

        if (scope != null)
        {
            sql += " AND substr(f.path, 1, $slen) = $scope COLLATE NOCASE";
            cmd.Parameters.AddWithValue("$scope", scope);
            cmd.Parameters.AddWithValue("$slen", scope.Length);
        }

        if (noWords)
            sql += " ORDER BY f.mtime DESC LIMIT 1000";
        else
        {
            sql += @" ORDER BY CASE WHEN f.name = $text THEN 0
                                    WHEN substr(f.name, 1, $len) = $first COLLATE NOCASE THEN 1
                                    ELSE 2 END, length(f.name), f.name
                      LIMIT 1000";
            cmd.Parameters.AddWithValue("$text", text);
            cmd.Parameters.AddWithValue("$first", words[0]);
            cmd.Parameters.AddWithValue("$len", words[0].Length);
        }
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
            1 when columnsMode == 1 => (a, b) => string.Compare(a.Reason, b.Reason, StringComparison.CurrentCultureIgnoreCase),
            2 when columnsMode == 1 => (a, b) => string.Compare(a.Snippet, b.Snippet, StringComparison.CurrentCultureIgnoreCase),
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
