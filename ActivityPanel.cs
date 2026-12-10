namespace Finza;

// История: где мой файл
class ActivityPanel : UserControl
{
    public event Action<string> StatusChanged;

    static readonly string[] KindKeys = { null, "open", "create", "download", "change", "move", "delete" };
    static readonly string[] TypeKeys = { null, "dir", "doc", "img", "video", "zip", "exe" };

    readonly TextBox searchBox;
    readonly Choice kindSwitch = new Choice("Событие", "Все", "Открыт", "Создан", "Скачан", "Изменён", "Перемещён", "Удалён");
    readonly Choice periodSwitch = new Choice("Период", "Сегодня", "Вчера", "7 дней", "30 дней", "Всё время") { DefaultIndex = 2 };
    readonly Choice typeSwitch = new Choice("Тип", "Все", "Папки", "Документы", "Картинки", "Видео", "Архивы", "Программы");
    readonly Choice driveSwitch = new Choice("Диск", "Все") { Visible = false };
    readonly PillButton folderButton = new PillButton("Любая папка", ButtonKind.Tinted) { Glyph = Theme.GlyphFolder };
    readonly PillButton allButton = new PillButton("Все события", ButtonKind.Subtle) { Glyph = Theme.GlyphBack, Visible = false };
    readonly PreviewPane preview = new PreviewPane { Dock = DockStyle.Right };
    readonly ListView list = new ListView { Dock = DockStyle.Fill, View = View.Details, HideSelection = false };
    readonly EmptyView emptyLabel = new EmptyView(Theme.GlyphActivity);
    readonly System.Windows.Forms.Timer typing = new System.Windows.Forms.Timer { Interval = 250 };
    readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer { Interval = 1500 };

    List<string> drives = new();
    string folder;
    List<string> related;
    string relatedName;
    ParsedQuery aiQuery;
    int version;

    public ActivityPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Активность");

        var boxPanel = Theme.MakeSearchBox(out searchBox, true);
        var boxRow = new Toolbar { Height = boxPanel.Height + Theme.RowGap };
        boxRow.Stretch(boxPanel);

        // Все фильтры одним рядом
        var filterRow = new Toolbar();
        filterRow.AddLeft(periodSwitch).AddLeft(kindSwitch).AddLeft(typeSwitch).AddLeft(driveSwitch).AddLeft(folderButton);
        filterRow.AddRight(allButton);
        periodSwitch.SelectedIndex = 2;

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Имя", 260);
        list.Columns.Add("Событие", 120);
        list.Columns.Add("Когда", 130);
        list.Columns.Add("Папка", 300);
        var listHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        listHost.Controls.Add(new ScrollHost(list));
        listHost.Controls.Add(emptyLabel);
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        body.Controls.Add(listHost);
        body.Controls.Add(new PreviewSplitter(preview, "preview_width"));
        body.Controls.Add(preview);

        Controls.Add(body);
        Controls.Add(filterRow);
        Controls.Add(boxRow);
        Controls.Add(header);

        driveSwitch.Changed += i => Reload();
        kindSwitch.Changed += i => Reload();
        periodSwitch.Changed += i => Reload();
        typeSwitch.Changed += i => Reload();
        folderButton.Click += (s, e) => PickFolder();
        allButton.Click += (s, e) => ShowRelated(null, null);
        searchBox.TextChanged += (s, e) =>
        {
            aiQuery = null;
            typing.Stop();
            typing.Start();
        };
        searchBox.KeyDown += async (s, e) =>
        {
            if (e.KeyCode != Keys.Enter)
                return;
            e.SuppressKeyPress = true;
            typing.Stop();
            // Enter — спросить Gemini, если разрешено
            if (QueryParser.AiMode == "cloud" && searchBox.Text.Trim().Length > 0)
            {
                StatusChanged?.Invoke("Gemini разбирает запрос...");
                var (q, error) = await QueryParser.ParseWithGemini(searchBox.Text.Trim());
                if (q != null)
                    aiQuery = q;
                else
                    StatusChanged?.Invoke(error);
            }
            Reload();
        };
        typing.Tick += (s, e) => { typing.Stop(); Reload(); };
        refresh.Tick += (s, e) => { refresh.Stop(); if (Visible) Reload(); };
        ActivityLog.Added += () =>
        {
            if (IsHandleCreated)
                BeginInvoke(() => { refresh.Stop(); refresh.Start(); });
        };

        list.DoubleClick += (s, e) => OpenSelected();
        list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) OpenSelected(); };
        list.SelectedIndexChanged += (s, e) => preview.ShowFile(Selected()?.Path);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть", null, (s, e) => OpenSelected());
        menu.Items.Add("Показать в папке", null, (s, e) => { if (Selected() is { } r) ShellUtil.ShowInExplorer(r.Path); });
        menu.Items.Add("Свойства", null, (s, e) => { if (Selected() is { } r) ShellUtil.ShowProperties(r.Path); });
        menu.Items.Add("Связанные события", null, (s, e) => { if (Selected() is { } r) ShowRelated(r.Path, r.Name); });
        menu.Items.Add("Копировать путь", null, (s, e) => { if (Selected() is { } r) Clipboard.SetText(r.Path); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Не следить за этой папкой", null, (s, e) => ExcludeSelected());
        menu.Opening += (s, e) => e.Cancel = Selected() == null;
        list.ContextMenuStrip = menu;
    }

    public void Activate()
    {
        UpdateDrives();
        if (IsHandleCreated)
            BeginInvoke(() => searchBox.Focus());
        Reload();
    }

    void UpdateDrives()
    {
        var ready = DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable).Select(d => d.Name).ToList();
        if (ready.SequenceEqual(drives))
            return;
        drives = ready;
        driveSwitch.SetItems(drives.Select(d => d.TrimEnd('\\')).Prepend("Все").ToArray());
        driveSwitch.Visible = drives.Count > 1;
    }

    ActivityRow Selected() => list.SelectedItems.Count == 0 ? null : (ActivityRow)list.SelectedItems[0].Tag;

    void OpenSelected()
    {
        var row = Selected();
        if (row == null)
            return;
        if (File.Exists(row.Path) || Directory.Exists(row.Path))
            ShellUtil.Open(row.Path);
        else
            StatusChanged?.Invoke("Файла больше нет по этому пути. Посмотрите связанные события.");
    }

    void PickFolder()
    {
        if (folder != null)
        {
            folder = null;
            folderButton.Text = "Любая папка";
            folderButton.Glyph = Theme.GlyphFolder;
            Reload();
            return;
        }
        using var dialog = new FolderBrowserDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        folder = dialog.SelectedPath;
        folderButton.Text = Path.GetFileName(folder.TrimEnd('\\')) is { Length: > 0 } n ? n : folder;
        // Нажатие снова — сбросить папку
        folderButton.Glyph = Theme.GlyphClose;
        Reload();
    }

    void ShowRelated(string path, string name)
    {
        related = path == null ? null : ActivityLog.RelatedPaths(path);
        relatedName = name;
        allButton.Visible = related != null;
        Reload();
    }

    void ExcludeSelected()
    {
        var row = Selected();
        if (row == null)
            return;
        string dir = row.IsDir ? row.Path : Path.GetDirectoryName(row.Path);
        if (!Dialog.Confirm(this, "Не следить за папкой", $"События в папке {dir} больше не будут записываться. Вернуть можно в Настройках.", "Не следить"))
            return;
        var list = ActivityLog.Excluded();
        list.Add(dir);
        ActivityLog.SetExcluded(list);
        Reload();
    }

    async void Reload()
    {
        int my = ++version;
        var f = new ActivityFilter();
        string text = searchBox.Text.Trim();
        ParsedQuery q = aiQuery ?? (text.Length > 0 ? QueryParser.Parse(text) : new ParsedQuery());

        f.Words = q.Words;
        string kind = KindKeys[kindSwitch.SelectedIndex];
        if (q.Kinds.Count > 0)
            f.Kinds = q.Kinds;
        else if (kind != null)
            f.Kinds.Add(kind);

        string type = TypeKeys[typeSwitch.SelectedIndex];
        if (q.Exts != null)
            f.Exts = q.Exts;
        else if (type == "dir")
            f.DirsOnly = true;
        else if (type != null)
            f.Exts = TypeExts(type);

        var today = DateTime.Today;
        if (q.From != null)
        {
            f.From = q.From;
            f.To = q.To;
        }
        else if (related == null)
        {
            switch (periodSwitch.SelectedIndex)
            {
                case 0: f.From = today; break;
                case 1: f.From = today.AddDays(-1); f.To = today; break;
                case 2: f.From = today.AddDays(-7); break;
                case 3: f.From = today.AddDays(-30); break;
            }
        }
        f.Drive = q.Drive ?? (driveSwitch != null && driveSwitch.SelectedIndex > 0 ? drives[driveSwitch.SelectedIndex - 1] : null);
        f.Folder = q.Folder ?? folder;
        f.Paths = related;
        if (related != null)
        {
            f = new ActivityFilter { Paths = related };
        }

        List<ActivityRow> rows;
        try
        {
            rows = await Task.Run(() => ActivityLog.Query(f));
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("Ошибка: " + ex.Message);
            return;
        }
        if (my != version)
            return;
        Show(rows);
        Theme.SetHighlight(list, q.Words);

        string understood = text.Length > 0 && !q.IsEmpty ? (q.ByAi ? "Gemini понял: " : "Понял: ") + q.Describe() + ".   " : "";
        string status = related != null ? $"События файла «{relatedName}»: {rows.Count}"
            : understood + (rows.Count >= 3000 ? "Показаны последние 3000 событий" : "Событий: " + rows.Count);
        if (!ActivityLog.Enabled)
            status = "Запись истории выключена в Настройках. " + status;
        StatusChanged?.Invoke(status);
    }

    static string[] TypeExts(string type) => type switch
    {
        "doc" => FileTypes.Documents,
        "img" => FileTypes.Images,
        "video" => FileTypes.Video,
        "zip" => FileTypes.Archives,
        "exe" => FileTypes.Installers,
        _ => null
    };

    void Show(List<ActivityRow> rows)
    {
        string selectedKey = Selected() is { } s ? s.Id.ToString() : null;
        list.BeginUpdate();
        list.Items.Clear();
        list.Groups.Clear();
        var today = DateTime.Today;
        var groups = new[]
        {
            new ListViewGroup("Сегодня"), new ListViewGroup("Вчера"), new ListViewGroup("Последние 7 дней"),
            new ListViewGroup("Последние 30 дней"), new ListViewGroup("Ранее")
        };
        list.Groups.AddRange(groups);
        foreach (var row in rows)
        {
            var date = row.Time.Date;
            var group = date >= today ? groups[0] : date >= today.AddDays(-1) ? groups[1]
                : date >= today.AddDays(-7) ? groups[2] : date >= today.AddDays(-30) ? groups[3] : groups[4];
            var item = new ListViewItem(row.Name, ShellIcons.GetIndex(row.Name, row.IsDir), group);
            string what = ActivityLog.KindName(row.Kind);
            if (row.OldPath != null && row.Kind == "rename")
                what += ", было " + Path.GetFileName(row.OldPath);
            else if (row.OldPath != null && row.Kind == "move")
                what += " из " + Path.GetFileName(Path.GetDirectoryName(row.OldPath));
            item.SubItems.Add(what);
            item.SubItems.Add(ShellUtil.FormatDate(row.Time));
            item.SubItems.Add(Path.GetDirectoryName(row.Path) ?? "");
            item.Tag = row;
            if (row.Kind == "delete")
                item.ForeColor = Theme.Muted;
            list.Items.Add(item);
            if (row.Id.ToString() == selectedKey)
                item.Selected = true;
        }
        // Пустые группы прячем
        foreach (var g in groups)
        {
            if (g.Items.Count == 0)
                list.Groups.Remove(g);
            else
                g.Header = $"{g.Header}   {g.Items.Count}";
        }
        list.EndUpdate();
        Theme.FitColumns(list);
        list.Parent.Visible = rows.Count > 0;
        emptyLabel.Visible = rows.Count == 0;
        emptyLabel.Text = "Событий нет";
    }
}
