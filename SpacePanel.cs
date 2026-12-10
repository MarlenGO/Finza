namespace Finza;

// Чем занят диск
class SpacePanel : UserControl
{
    public event Action<string> StatusChanged;

    enum View { Map, List, Files, Folders, Types, Exts, Small, Old, Changes }

    readonly FlowLayoutPanel drivesRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.S(84) + Theme.RowGap, Padding = new Padding(0, 0, 0, Theme.RowGap), BackColor = Theme.Background, WrapContents = false, AutoScroll = false };
    // Вид: карта или список, либо один из отчётов
    readonly Segmented viewSwitch = new Segmented("Карта", "Список");
    readonly Choice reportSwitch = new Choice("Отчёт", "Крупные файлы", "Крупные папки", "Типы", "Расширения", "Мелочь", "Старые", "Изменения") { DefaultIndex = -1 };
    readonly PillButton analyzeButton = new PillButton("Анализировать", ButtonKind.Primary);
    readonly PillButton upButton = new PillButton("", ButtonKind.Subtle) { Glyph = Theme.GlyphUp };
    readonly Label pathLabel = new Label { Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Theme.Background, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
    readonly Treemap map = new Treemap { Dock = DockStyle.Fill };
    readonly ListView list = new ListView { Dock = DockStyle.Fill, View = System.Windows.Forms.View.Details, HideSelection = false };
    readonly Panel listHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    readonly EmptyView emptyLabel = new EmptyView(Theme.GlyphDrive);

    int ViewIndex => reportSwitch.SelectedIndex >= 0 ? reportSwitch.SelectedIndex + 2 : Math.Max(0, viewSwitch.SelectedIndex);

    void SetView(int index)
    {
        viewSwitch.SelectedIndex = index < 2 ? index : -1;
        reportSwitch.SelectedIndex = index < 2 ? -1 : index - 2;
    }

    readonly List<DriveCard> cards = new();
    DriveCard current;
    SpaceScan scan;
    Dictionary<string, SpaceDir> dirs;
    List<SpaceFile> files;
    SpaceDir folder;
    CancellationTokenSource scanning;
    string scanningDrive;
    bool loaded;

    public SpacePanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Пространство");

        header.AddAction(analyzeButton);

        // Вид, отчёт, наверх и путь
        var toolRow = new Toolbar();
        var pathHost = new Panel { Width = Theme.S(300), BackColor = Theme.Background };
        pathHost.Controls.Add(pathLabel);
        toolRow.AddLeft(viewSwitch).AddLeft(reportSwitch).AddLeft(upButton);
        toolRow.Stretch(pathHost);
        Theme.Tip(upButton, "На уровень выше");
        viewSwitch.SelectedIndex = 0;
        reportSwitch.SelectedIndex = -1;

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        listHost.Controls.Add(new ScrollHost(list));

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(0, 0, 0, Theme.S(12)) };
        body.Controls.Add(map);
        body.Controls.Add(listHost);
        body.Controls.Add(emptyLabel);

        Controls.Add(body);
        Controls.Add(toolRow);
        Controls.Add(drivesRow);
        Controls.Add(header);

        viewSwitch.Changed += i =>
        {
            reportSwitch.SelectedIndex = -1;
            ShowView();
        };
        reportSwitch.Changed += i =>
        {
            viewSwitch.SelectedIndex = -1;
            ShowView();
        };
        analyzeButton.Click += (s, e) => Analyze();
        upButton.Click += (s, e) => GoUp();
        map.ItemClicked += item =>
        {
            if (item.IsFolder && dirs != null && dirs.TryGetValue(item.Path, out var d))
                Open(d);
            else if (item.Path != null)
                ShellUtil.ShowInExplorer(item.Path);
        };
        map.ItemHovered += item =>
        {
            if (item == null)
                ShowSummary();
            else
                StatusChanged?.Invoke(item.Detail);
        };
        map.ItemMenu += (item, point) =>
        {
            if (item.Path == null)
                return;
            var menu = MakeMenu(item.Path, item.IsFolder);
            menu.Show(map, point);
        };
        list.DoubleClick += (s, e) => OpenListItem();
        list.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                OpenListItem();
            else if (e.KeyCode == Keys.Back)
                GoUp();
        };
        list.MouseUp += (s, e) =>
        {
            if (e.Button != MouseButtons.Right || list.SelectedItems.Count == 0 || list.SelectedItems[0].Tag is not string path)
                return;
            MakeMenu(path, Directory.Exists(path)).Show(list, e.Location);
        };
    }

    static ContextMenuStrip MakeMenu(string path, bool isFolder)
    {
        var menu = new ContextMenuStrip();
        if (isFolder)
            menu.Items.Add("Открыть папку", null, (s, e) => ShellUtil.Open(path));
        else
            menu.Items.Add("Открыть", null, (s, e) => ShellUtil.Open(path));
        menu.Items.Add("Показать в Проводнике", null, (s, e) => ShellUtil.ShowInExplorer(path));
        menu.Items.Add("Свойства", null, (s, e) => ShellUtil.ShowProperties(path));
        menu.Items.Add("Копировать путь", null, (s, e) => Clipboard.SetText(path));
        return menu;
    }

    public void Activate()
    {
        if (!loaded)
        {
            loaded = true;
            LoadDrives();
        }
        else
        {
            foreach (var c in cards)
                c.UpdateInfo();
            ShowSummary();
        }
    }

    void LoadDrives()
    {
        drivesRow.Controls.Clear();
        cards.Clear();
        foreach (var drive in DriveInfo.GetDrives())
        {
            bool ready;
            try { ready = drive.IsReady && drive.DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Network; }
            catch { ready = false; }
            if (!ready)
                continue;
            var c = new DriveCard(drive);
            c.Click += (s, e) => SelectDrive(c);
            cards.Add(c);
            drivesRow.Controls.Add(c);
        }
        foreach (var c in cards)
            c.LastScan = ScanText(SpaceScanner.History(c.Drive.Name).FirstOrDefault());
        if (cards.Count > 0)
            SelectDrive(cards[0]);
    }

    static string ScanText(SpaceScan s)
    {
        if (s == null)
            return "Ещё не анализировали";
        string date = ShellUtil.FormatDate(s.Time);
        return "Анализ: " + char.ToLower(date[0]) + date[1..] + (s.Complete ? "" : ", неполный");
    }

    async void SelectDrive(DriveCard card)
    {
        current = card;
        foreach (var c in cards)
            c.Selected = c == card;
        string drive = card.Drive.Name;
        UpdateAnalyzeButton();

        var history = await Task.Run(() => SpaceScanner.History(drive));
        if (current != card)
            return;
        scan = history.FirstOrDefault();
        if (scan == null)
        {
            dirs = null;
            files = null;
            folder = null;
            ShowView();
            return;
        }
        var loadedScan = scan;
        var (d, f) = await Task.Run(() => (SpaceScanner.LoadDirs(loadedScan.Id), SpaceScanner.LoadFiles(loadedScan.Id)));
        if (current != card || scan != loadedScan)
            return;
        dirs = d;
        files = f;
        dirs.TryGetValue(drive, out folder);
        ShowView();
    }

    void UpdateAnalyzeButton()
    {
        bool busyHere = scanning != null && current != null && scanningDrive == current.Drive.Name;
        analyzeButton.Text = busyHere ? "Остановить" : scan == null ? "Анализировать" : "Обновить анализ";
        analyzeButton.Enabled = scanning == null || busyHere;
    }

    async void Analyze()
    {
        if (current == null)
            return;
        if (scanning != null)
        {
            scanning.Cancel();
            return;
        }
        var card = current;
        string drive = card.Drive.Name;
        scanning = new CancellationTokenSource();
        scanningDrive = drive;
        UpdateAnalyzeButton();
        if (scan == null)
            ShowView();
        var token = scanning.Token;
        var progress = new Progress<(long Files, long Bytes, string Dir)>(p =>
        {
            if (current == card)
                StatusChanged?.Invoke($"Анализирую {drive.TrimEnd('\\')}   {p.Files:N0} файлов, {ShellUtil.FormatSize(p.Bytes)}   {p.Dir}");
        });
        try
        {
            await Task.Run(() =>
            {
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                SpaceScanner.Scan(drive, progress, token);
            });
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("Анализ прервался: " + ex.Message);
        }
        scanning = null;
        scanningDrive = null;
        card.UpdateInfo();
        card.LastScan = ScanText(SpaceScanner.History(drive).FirstOrDefault());
        card.Invalidate();
        if (current == card)
            SelectDrive(card);
        else
            UpdateAnalyzeButton();
    }

    void Open(SpaceDir dir)
    {
        folder = dir;
        if (ViewIndex > 1)
            SetView(1);
        ShowView();
    }

    void GoUp()
    {
        if (folder?.Parent != null && dirs.TryGetValue(folder.Parent, out var parent))
        {
            folder = parent;
            ShowView();
        }
    }

    void OpenListItem()
    {
        if (list.SelectedItems.Count == 0 || list.SelectedItems[0].Tag is not string path)
            return;
        if (dirs != null && dirs.TryGetValue(path, out var d) && (View)ViewIndex is View.List or View.Folders or View.Small or View.Changes)
            Open(d);
        else
            ShellUtil.ShowInExplorer(path);
    }

    string Percent(long size)
    {
        long base_ = folder?.Size > 0 ? folder.Size : 1;
        return ((double)size / base_).ToString("P1");
    }

    // Содержимое папки для карты и списка
    List<TreemapItem> FolderItems(SpaceDir dir)
    {
        var items = new List<TreemapItem>();
        foreach (var c in dir.Children)
        {
            items.Add(new TreemapItem
            {
                Label = Path.GetFileName(c.Path), Size = c.Size, Color = SpaceScanner.CategoryColor("Папка"), Path = c.Path, IsFolder = true,
                Detail = $"{c.Path}   {ShellUtil.FormatSize(c.Size)}, {c.Files:N0} файлов, {c.Subdirs:N0} папок" + (c.Denied ? ", нет доступа" : "")
            });
        }
        long shown = dir.Children.Sum(c => c.Size);
        foreach (var f in files.Where(f => string.Equals(Path.GetDirectoryName(f.Path), dir.Path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                                          || string.Equals(Path.GetDirectoryName(f.Path), dir.Path, StringComparison.OrdinalIgnoreCase)))
        {
            string category = SpaceScanner.Category(Path.GetExtension(f.Path).ToLowerInvariant());
            items.Add(new TreemapItem
            {
                Label = Path.GetFileName(f.Path), Size = f.Size, Color = SpaceScanner.CategoryColor(category), Path = f.Path,
                Detail = $"{f.Path}   {ShellUtil.FormatSize(f.Size)}, {category.ToLowerInvariant()}, изменён {ShellUtil.FormatDate(f.Modified).ToLowerInvariant()}"
            });
            shown += f.Size;
        }
        long rest = dir.Size - shown;
        if (rest > 0)
        {
            items.Add(new TreemapItem
            {
                Label = "Мелкие файлы и папки", Size = rest, Color = Theme.Gray,
                Detail = $"Мелкие файлы и папки   {ShellUtil.FormatSize(rest)}"
            });
        }
        return items;
    }

    void ShowView()
    {
        var view = (View)ViewIndex;
        upButton.Visible = view is View.Map or View.List && folder?.Parent != null;
        UpdateAnalyzeButton();
        if (scan == null || dirs == null || folder == null)
        {
            map.Visible = listHost.Visible = false;
            emptyLabel.Visible = true;
            emptyLabel.Text = scan == null && scanning != null && scanningDrive == current?.Drive.Name ? "Анализирую диск…"
                : scan == null ? "Этот диск ещё не анализировали" : "Загружаю…";
            emptyLabel.Invalidate();
            pathLabel.Text = "";
            ShowSummary();
            return;
        }
        emptyLabel.Visible = false;
        map.Visible = view == View.Map;
        listHost.Visible = view != View.Map;
        pathLabel.Text = view is View.Map or View.List ? folder.Path + "   " + ShellUtil.FormatSize(folder.Size) : "";

        if (view == View.Map)
            map.SetItems(FolderItems(folder));
        else
            FillList(view);
        ShowSummary();
    }

    void Columns(params (string Text, int Width, bool Right)[] columns)
    {
        list.Items.Clear();
        list.Columns.Clear();
        foreach (var c in columns)
            list.Columns.Add(c.Text, c.Width, c.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left);
    }

    void Add(string name, bool isDir, string path, params string[] cells)
    {
        var item = new ListViewItem(name, ShellIcons.GetIndex(name, isDir));
        foreach (string c in cells)
            item.SubItems.Add(c);
        item.Tag = path;
        list.Items.Add(item);
    }

    static string Date(DateTime t) => t == default ? "" : ShellUtil.FormatDate(t);

    void FillList(View view)
    {
        list.BeginUpdate();
        long used = Math.Max(1, scan.Counted);
        switch (view)
        {
            case View.List:
                Columns(("Имя", 300, false), ("Размер", 100, true), ("Доля", 80, true), ("Файлов", 90, true), ("Изменена", 140, false));
                foreach (var item in FolderItems(folder))
                {
                    var d = item.IsFolder ? dirs[item.Path] : null;
                    Add(item.Label, item.IsFolder, item.Path, ShellUtil.FormatSize(item.Size), Percent(item.Size),
                        d != null ? d.Files.ToString("N0") : item.Path == null ? "" : "1", d != null ? Date(d.Modified) : "");
                }
                break;

            case View.Files:
                Columns(("Файл", 280, false), ("Размер", 100, true), ("Изменён", 140, false), ("Папка", 320, false));
                foreach (var f in files.Take(100))
                    Add(Path.GetFileName(f.Path), false, f.Path, ShellUtil.FormatSize(f.Size), Date(f.Modified), Path.GetDirectoryName(f.Path));
                break;

            case View.Folders:
                Columns(("Папка", 300, false), ("Размер", 100, true), ("Доля диска", 90, true), ("Файлов", 90, true), ("Изменена", 140, false));
                // Без «контейнеров», где почти всё в одной подпапке
                var heavy = dirs.Values.Where(d => d.Parent != null && !d.Children.Any(c => c.Size >= d.Size * 0.8))
                    .OrderByDescending(d => d.Size).Take(50);
                foreach (var d in heavy)
                    Add(d.Path, true, d.Path, ShellUtil.FormatSize(d.Size), ((double)d.Size / used).ToString("P1"), d.Files.ToString("N0"), Date(d.Modified));
                break;

            case View.Types:
            case View.Exts:
                var exts = SpaceScanner.LoadExts(scan.Id);
                if (view == View.Types)
                {
                    Columns(("Тип", 260, false), ("Размер", 110, true), ("Доля", 90, true), ("Файлов", 110, true));
                    foreach (var g in exts.GroupBy(e => SpaceScanner.Category(e.Ext)).OrderByDescending(g => g.Sum(e => e.Size)))
                    {
                        long size = g.Sum(e => e.Size);
                        Add(g.Key, false, null, ShellUtil.FormatSize(size), ((double)size / used).ToString("P1"), g.Sum(e => e.Count).ToString("N0"));
                    }
                }
                else
                {
                    Columns(("Расширение", 200, false), ("Тип", 160, false), ("Размер", 110, true), ("Доля", 90, true), ("Файлов", 110, true));
                    foreach (var e in exts.Take(300))
                    {
                        string ext = e.Ext.Length == 0 ? "без расширения" : e.Ext;
                        Add(ext, false, null, SpaceScanner.Category(e.Ext), ShellUtil.FormatSize(e.Size), ((double)e.Size / used).ToString("P1"), e.Count.ToString("N0"));
                    }
                }
                break;

            case View.Small:
                Columns(("Папка", 320, false), ("Файлов в ней", 120, true), ("Размер", 100, true), ("В среднем", 100, true));
                foreach (var d in dirs.Values.Where(d => d.OwnFiles >= 1000 && d.OwnSize / d.OwnFiles < 64 * 1024).OrderByDescending(d => d.OwnFiles).Take(200))
                    Add(d.Path, true, d.Path, d.OwnFiles.ToString("N0"), ShellUtil.FormatSize(d.OwnSize), ShellUtil.FormatSize(d.OwnSize / d.OwnFiles));
                break;

            case View.Old:
                Columns(("Файл", 280, false), ("Размер", 100, true), ("Изменён", 140, false), ("Папка", 320, false));
                foreach (var f in files.Where(f => f.Size >= 100L << 20 && f.Modified < DateTime.Now.AddYears(-1)).OrderByDescending(f => f.Size).Take(300))
                    Add(Path.GetFileName(f.Path), false, f.Path, ShellUtil.FormatSize(f.Size), Date(f.Modified), Path.GetDirectoryName(f.Path));
                break;

            case View.Changes:
                FillChanges();
                break;
        }
        list.EndUpdate();
        Theme.FitColumns(list);
    }

    // Сравнение с прошлым полным анализом
    void FillChanges()
    {
        changesNote = null;
        Columns(("Папка или файл", 320, false), ("Что", 120, false), ("Было", 100, true), ("Стало", 100, true), ("Разница", 110, true));
        var previous = SpaceScanner.History(scan.Drive).FirstOrDefault(s => s.Id != scan.Id && s.Complete && s.Time < scan.Time);
        if (previous == null)
        {
            changesNote = "Изменения появятся после второго анализа этого диска";
            return;
        }
        var old = SpaceScanner.LoadDirs(previous.Id);
        const long Threshold = 50L << 20;
        var rows = new List<(string Path, string What, long Before, long After)>();
        foreach (var d in dirs.Values)
        {
            if (d.Parent == null)
                continue;
            if (!old.TryGetValue(d.Path, out var before))
            {
                // Новая папка — только верхняя
                if (d.Size >= Threshold && old.ContainsKey(d.Parent))
                    rows.Add((d.Path, "Появилась", 0, d.Size));
                continue;
            }
            long delta = d.Size - before.Size;
            if (Math.Abs(delta) < Threshold)
                continue;
            // Рост целиком в одной подпапке — показываем её
            bool inChild = d.Children.Any(c =>
            {
                long childDelta = c.Size - (old.TryGetValue(c.Path, out var oc) ? oc.Size : 0);
                return Math.Sign(childDelta) == Math.Sign(delta) && Math.Abs(childDelta) >= Math.Abs(delta) * 0.8;
            });
            if (inChild)
                continue;
            rows.Add((d.Path, delta > 0 ? "Выросла" : "Уменьшилась", before.Size, d.Size));
        }
        foreach (var o in old.Values)
        {
            if (o.Parent != null && o.Size >= Threshold && !dirs.ContainsKey(o.Path) && dirs.ContainsKey(o.Parent) && Directory.Exists(o.Parent))
                rows.Add((o.Path, "Исчезла", o.Size, 0));
        }
        var oldFiles = SpaceScanner.LoadFiles(previous.Id).ToDictionary(f => f.Path, f => f.Size, StringComparer.OrdinalIgnoreCase);
        foreach (var f in files)
        {
            if (oldFiles.TryGetValue(f.Path, out long was) && f.Size - was >= Threshold && f.Size >= was * 1.5)
                rows.Add((f.Path, "Файл вырос", was, f.Size));
        }
        foreach (var r in rows.OrderByDescending(r => Math.Abs(r.After - r.Before)).Take(300))
        {
            long delta = r.After - r.Before;
            bool isDir = r.What != "Файл вырос";
            Add(r.Path, isDir, r.Path, r.What, r.Before == 0 ? "" : ShellUtil.FormatSize(r.Before), r.After == 0 ? "" : ShellUtil.FormatSize(r.After),
                (delta > 0 ? "+" : "−") + ShellUtil.FormatSize(Math.Abs(delta)));
        }
        long freeDelta = scan.Free - previous.Free;
        string when = ShellUtil.FormatDate(previous.Time);
        changesNote = $"С анализа {char.ToLower(when[0]) + when[1..]} свободное место {(freeDelta >= 0 ? "выросло" : "уменьшилось")} на {ShellUtil.FormatSize(Math.Abs(freeDelta))}";
    }

    string changesNote;

    void ShowSummary()
    {
        if (current == null)
            return;
        if (scanning != null && scanningDrive == current.Drive.Name)
            return;
        if (scan == null)
        {
            StatusChanged?.Invoke("");
            return;
        }
        var parts = new List<string>();
        if ((View)ViewIndex == View.Changes && changesNote != null)
            parts.Add(changesNote);
        else
        {
            parts.Add($"Учтено {ShellUtil.FormatSize(scan.Counted)} из {ShellUtil.FormatSize(scan.Total - scan.Free)} занятого, {scan.Files:N0} файлов");
            if (!scan.Complete)
                parts.Add("анализ остановлен, данные неполные");
            if (scan.Denied > 0)
                parts.Add($"нет доступа к {scan.Denied:N0} папкам, их размер не учтён");
        }
        StatusChanged?.Invoke(string.Join(", ", parts));
    }
}
