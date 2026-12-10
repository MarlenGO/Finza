using System.Security.Cryptography;

namespace Finza;

// Уборка Загрузок и Рабочего стола
class CleanupPanel : UserControl
{
    public event Action<string> StatusChanged;

    enum Mode { Files, Plan, Duplicates }

    static readonly int[] OldDays = { 30, 90, 365, 0 };

    readonly Choice folderSwitch = new Choice("Папка", "Загрузки", "Рабочий стол", "Другая папка…");
    readonly Choice oldSwitch = new Choice("Не трогали", "30 дней", "90 дней", "Год", "Не отмечать");
    readonly PillButton smartButton = new PillButton("Разложить по папкам", ButtonKind.Primary) { Glyph = Theme.GlyphSmart };
    readonly PillButton dupButton = new PillButton("Найти дубликаты", ButtonKind.Tinted) { Glyph = Theme.GlyphCopy };
    readonly PillButton rulesButton = new PillButton("Категории…", ButtonKind.Tinted);

    // Полоса режима: план или дубликаты
    readonly Toolbar modeBar = new Toolbar { Visible = false };
    readonly Label modeTitle = new Label { AutoSize = true, Font = Theme.Bold, ForeColor = Theme.Text, BackColor = Theme.Background };
    readonly PillButton applyButton = new PillButton("Разложить отмеченные", ButtonKind.Primary);
    readonly PillButton markButton = new PillButton("Отметить лишние", ButtonKind.Tinted);
    readonly PillButton deleteButton = new PillButton("В корзину", ButtonKind.Danger) { Glyph = Theme.GlyphDelete };
    readonly PillButton backButton = new PillButton("К файлам", ButtonKind.Subtle) { Glyph = Theme.GlyphBack };
    readonly EmptyView emptyLabel = new EmptyView(Theme.GlyphBroom) { Visible = false };

    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        HideSelection = false
    };
    readonly PreviewPane preview = new PreviewPane { Dock = DockStyle.Right };

    readonly string[] folders =
    {
        ShellIcons.DownloadsFolder(),
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        null
    };

    string folder;
    int lastFolderIndex;
    Mode mode;
    List<SortPlan> plans = new();
    bool activated;
    bool busy;

    public CleanupPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Уборка");
        header.AddAction(rulesButton);
        header.AddAction(dupButton);
        header.AddAction(smartButton);

        // Папка и подсветка старых
        var folderRow = new Toolbar();
        folderRow.AddLeft(folderSwitch).AddLeft(oldSwitch);

        // Режим: заголовок, действия, удаление справа
        modeBar.AddLeft(backButton).AddLeft(modeTitle).AddLeft(applyButton).AddLeft(markButton);
        modeBar.AddRight(deleteButton);

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        var listHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        listHost.Controls.Add(new ScrollHost(list));
        listHost.Controls.Add(emptyLabel);
        var gap = new PreviewSplitter(preview, "preview_width");
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        body.Controls.Add(listHost);
        body.Controls.Add(gap);
        body.Controls.Add(preview);

        Controls.Add(body);
        Controls.Add(modeBar);
        Controls.Add(folderRow);
        Controls.Add(header);

        int days = int.Parse(Db.GetSetting("old_days", "30"));
        oldSwitch.SelectedIndex = Math.Max(0, Array.IndexOf(OldDays, days));
        oldSwitch.Changed += index =>
        {
            Db.SetSetting("old_days", OldDays[index].ToString());
            if (mode == Mode.Files)
                ShowFiles();
        };
        folderSwitch.Changed += index => SelectFolder(index);
        smartButton.Click += (s, e) => StartSmartSort();
        dupButton.Click += (s, e) => FindDuplicates();
        rulesButton.Click += (s, e) => EditRules();
        markButton.Click += (s, e) => MarkExtra();
        applyButton.Click += (s, e) => ApplyPlan();
        deleteButton.Click += (s, e) => DeleteChecked();
        backButton.Click += (s, e) => ShowFiles();
        list.DoubleClick += (s, e) =>
        {
            string path = SelectedPath();
            if (path != null)
                ShellUtil.Open(path);
        };
        list.SelectedIndexChanged += (s, e) => preview.ShowFile(SelectedPath());

        var menu = new ContextMenuStrip();
        menu.Opening += (s, e) =>
        {
            e.Cancel = list.SelectedItems.Count == 0;
            BuildMenu(menu);
        };
        list.ContextMenuStrip = menu;

        folder = folders[0];
    }

    int Days => OldDays[oldSwitch.SelectedIndex];

    string SelectedPath()
    {
        if (list.SelectedItems.Count == 0)
            return null;
        return PathOf(list.SelectedItems[0]);
    }

    static string PathOf(ListViewItem item) => item.Tag is SortPlan plan ? plan.Path : (string)item.Tag;

    void BuildMenu(ContextMenuStrip menu)
    {
        menu.Items.Clear();
        menu.Items.Add("Открыть", null, (s, e) => ShellUtil.Open(SelectedPath()));
        menu.Items.Add("Показать в папке", null, (s, e) => ShellUtil.ShowInExplorer(SelectedPath()));
        menu.Items.Add("Копировать путь", null, (s, e) => Clipboard.SetText(SelectedPath()));
        if (mode != Mode.Plan)
            return;

        // В плане — сменить категорию
        menu.Items.Add(new ToolStripSeparator());
        var move = new ToolStripMenuItem("Положить в");
        foreach (string name in SmartSort.LoadRules().Select(r => r.Name).Append(SmartSort.Other))
        {
            string category = name;
            move.DropDownItems.Add(category, null, (s, e) =>
            {
                foreach (ListViewItem item in list.SelectedItems)
                {
                    var plan = (SortPlan)item.Tag;
                    plan.Category = category;
                    plan.Reason = "выбрано вами";
                }
                ShowPlan();
            });
        }
        menu.Items.Add(move);
    }

    void SelectFolder(int index)
    {
        if (busy)
        {
            folderSwitch.SelectedIndex = lastFolderIndex;
            return;
        }
        string path = folders[index];
        if (path == null)
        {
            using var dialog = new FolderBrowserDialog { SelectedPath = folder };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                folderSwitch.SelectedIndex = lastFolderIndex;
                return;
            }
            path = dialog.SelectedPath;
        }
        lastFolderIndex = index;
        folder = path;
        ShowFiles();
    }

    public void Activate()
    {
        if (!activated)
        {
            activated = true;
            ShowFiles();
        }
    }

    void SetMode(Mode value, string title)
    {
        mode = value;
        modeBar.Visible = value != Mode.Files;
        modeTitle.Text = title;
        applyButton.Visible = value == Mode.Plan;
        deleteButton.Visible = value == Mode.Duplicates;
        markButton.Visible = value == Mode.Duplicates;
        list.CheckBoxes = value != Mode.Files;
        emptyLabel.Visible = false;
        list.Parent.Visible = true;
        preview.ShowFile(null);
    }

    void ShowEmpty(string text)
    {
        emptyLabel.Text = text;
        emptyLabel.Visible = true;
        list.Parent.Visible = false;
    }

    // В каждой группе оставить самый старый
    void MarkExtra()
    {
        list.BeginUpdate();
        foreach (ListViewGroup group in list.Groups)
        {
            var items = group.Items.Cast<ListViewItem>().ToList();
            for (int i = 0; i < items.Count; i++)
                items[i].Checked = i > 0;
        }
        list.EndUpdate();
        StatusChanged?.Invoke($"Отмечено копий: {list.CheckedItems.Count}, самые старые файлы оставлены");
    }

    void ResetList(params (string Text, int Width, bool Right)[] columns)
    {
        list.Items.Clear();
        list.Groups.Clear();
        list.Columns.Clear();
        foreach (var c in columns)
            list.Columns.Add(c.Text, c.Width, c.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left);
    }

    // Файлы верхнего уровня, старые подсвечены
    void ShowFiles()
    {
        if (busy)
            return;
        list.BeginUpdate();
        SetMode(Mode.Files, "");
        ResetList(("Имя", 320, false), ("Размер", 90, true), ("Изменён", 140, false));

        if (!Directory.Exists(folder))
        {
            list.EndUpdate();
            StatusChanged?.Invoke("Папка не найдена");
            return;
        }

        var border = DateTime.Now.AddDays(-Days);
        int oldCount = 0;
        var entries = new DirectoryInfo(folder).EnumerateFileSystemInfos()
            .Where(i => (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
            .OrderBy(i => (i.Attributes & FileAttributes.Directory) == 0)
            .ThenBy(i => i.Name);

        foreach (var info in entries)
        {
            bool isDir = (info.Attributes & FileAttributes.Directory) != 0;
            var item = new ListViewItem(info.Name, ShellIcons.GetIndex(info.Name, isDir));
            item.SubItems.Add(isDir ? "" : ShellUtil.FormatSize(((FileInfo)info).Length));
            item.SubItems.Add(ShellUtil.FormatDate(info.LastWriteTime));
            item.Tag = info.FullName;
            // Старые: дата цветом
            if (!isDir && Days > 0 && info.LastWriteTime < border)
            {
                item.UseItemStyleForSubItems = false;
                item.SubItems[2].ForeColor = Theme.WarningText;
                oldCount++;
            }
            list.Items.Add(item);
        }
        list.EndUpdate();
        string old = Days > 0 ? $", давно не трогали: {oldCount}" : "";
        Theme.FitColumns(list);
        if (list.Items.Count == 0)
            ShowEmpty("Папка пуста");
        StatusChanged?.Invoke($"{folder}    объектов: {list.Items.Count}{old}");
    }

    void EditRules()
    {
        using var form = new SortRulesForm();
        if (form.ShowDialog(this) == DialogResult.OK && mode == Mode.Plan)
            StartSmartSort();
    }

    async void StartSmartSort()
    {
        if (busy || !Directory.Exists(folder))
            return;
        busy = true;
        smartButton.Busy = true;
        StatusChanged?.Invoke("Смотрю, что лежит в папке...");

        var rules = SmartSort.LoadRules();
        string target = folder;
        var result = await Task.Run(() => SmartSort.MakePlan(target, rules));
        string error = null;
        if (SmartSort.GeminiEnabled && result.Any(p => p.Category == SmartSort.Other))
        {
            StatusChanged?.Invoke("Спрашиваю Gemini про непонятные файлы...");
            error = await SmartSort.AskGemini(result, rules);
        }

        busy = false;
        smartButton.Busy = false;
        if (result.Count == 0)
        {
            StatusChanged?.Invoke("В папке нет файлов");
            return;
        }
        plans = result;
        ShowPlan();
        if (error != null)
            StatusChanged?.Invoke(error);
        else if (!SmartSort.GeminiEnabled && plans.Any(p => p.Category == SmartSort.Other))
            StatusChanged?.Invoke("Часть файлов попала в «Прочее». Добавьте правила или включите Gemini в «Своих категориях».");
    }

    // План: группы-папки, галочки, причина
    void ShowPlan()
    {
        // Галочки из прошлого показа
        foreach (ListViewItem item in list.Items)
        {
            if (item.Tag is SortPlan p)
                p.Skip = !item.Checked;
        }

        list.BeginUpdate();
        int count = plans.Count(p => !p.Skip);
        int groupsCount = plans.Select(p => p.Category).Distinct().Count();
        SetMode(Mode.Plan, $"План: файлов {plans.Count}, папок {groupsCount}");
        ResetList(("Имя", 300, false), ("Почему сюда", 170, false), ("Размер", 90, true));

        var order = SmartSort.LoadRules().Select(r => r.Name).Append(SmartSort.Other).ToList();
        foreach (var group in plans.GroupBy(p => p.Category).OrderBy(g => order.IndexOf(g.Key) < 0 ? 999 : order.IndexOf(g.Key)))
        {
            var lvGroup = new ListViewGroup($"{group.Key}   {group.Count()}");
            list.Groups.Add(lvGroup);
            foreach (var plan in group.OrderBy(p => Path.GetFileName(p.Path)))
            {
                string name = Path.GetFileName(plan.Path);
                var item = new ListViewItem(name, ShellIcons.GetIndex(name, false), lvGroup);
                item.SubItems.Add(plan.Reason);
                long size = 0;
                try { size = new FileInfo(plan.Path).Length; } catch { }
                item.SubItems.Add(ShellUtil.FormatSize(size));
                item.Tag = plan;
                item.Checked = !plan.Skip;
                list.Items.Add(item);
            }
        }
        list.EndUpdate();
        Theme.FitColumns(list);
        StatusChanged?.Invoke($"Отмечено: {count}");
    }

    void ApplyPlan()
    {
        var items = list.CheckedItems.Cast<ListViewItem>().ToList();
        if (items.Count == 0)
            return;
        if (!Dialog.Confirm(this, "Разложить по папкам", $"Файлов: {items.Count}. Они переедут в папки внутри «{Path.GetFileName(folder)}». Всё можно отменить в Журнале уборки.", "Разложить"))
            return;

        Cursor = Cursors.WaitCursor;
        int done = 0;
        var errors = new List<string>();
        foreach (var item in items)
        {
            var plan = (SortPlan)item.Tag;
            try
            {
                string dst = ShellUtil.UniquePath(Path.Combine(folder, Vault.SafeName(plan.Category), Path.GetFileName(plan.Path)));
                Journal.MoveFile(plan.Path, dst);
                done++;
            }
            catch (Exception ex)
            {
                errors.Add(Path.GetFileName(plan.Path) + ": " + ex.Message);
            }
        }
        Cursor = Cursors.Default;

        ShowFiles();
        StatusChanged?.Invoke($"Разложено файлов: {done}. Отменить можно в Журнале уборки.");
        if (errors.Count > 0)
            Dialog.Info(this, "Не удалось переместить", string.Join("\n", errors.Take(15)));
    }

    async void FindDuplicates()
    {
        if (busy || !Directory.Exists(folder))
            return;
        busy = true;
        dupButton.Busy = true;
        string target = folder;

        var progress = new Progress<string>(text => StatusChanged?.Invoke(text));
        var groups = await Task.Run(() => HashDuplicates(target, progress));

        busy = false;
        dupButton.Busy = false;
        ShowDuplicates(groups);
    }

    // Сначала по размеру, потом SHA-256
    static List<List<FileInfo>> HashDuplicates(string folder, IProgress<string> progress)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var bySize = new DirectoryInfo(folder).EnumerateFiles("*", options)
            .Where(f => f.Length > 0)
            .GroupBy(f => f.Length)
            .Where(g => g.Count() > 1)
            .ToList();

        int total = bySize.Sum(g => g.Count());
        int done = 0;
        var result = new List<List<FileInfo>>();
        foreach (var sameSize in bySize)
        {
            var byHash = new Dictionary<string, List<FileInfo>>();
            foreach (var file in sameSize)
            {
                done++;
                progress.Report($"Сравниваю файлы: {done} из {total}");
                try
                {
                    using var stream = file.OpenRead();
                    string hash = Convert.ToHexString(SHA256.HashData(stream));
                    if (!byHash.TryGetValue(hash, out var same))
                        byHash[hash] = same = new List<FileInfo>();
                    same.Add(file);
                }
                catch
                {
                    // файл занят
                }
            }
            result.AddRange(byHash.Values.Where(g => g.Count > 1));
        }
        return result.OrderByDescending(g => g[0].Length * (g.Count - 1)).ToList();
    }

    void ShowDuplicates(List<List<FileInfo>> groups)
    {
        list.BeginUpdate();
        SetMode(Mode.Duplicates, groups.Count == 0 ? "Дубликатов нет" : $"Дубликаты: {groups.Count} групп");
        ResetList(("Имя", 260, false), ("Размер", 90, true), ("Изменён", 140, false), ("Папка", 260, false));

        long wasted = 0;
        int number = 1;
        foreach (var group in groups)
        {
            var lvGroup = new ListViewGroup($"Группа {number++}: {group.Count} одинаковых, по {ShellUtil.FormatSize(group[0].Length)}");
            list.Groups.Add(lvGroup);
            foreach (var file in group.OrderBy(f => f.LastWriteTime))
            {
                var item = new ListViewItem(file.Name, ShellIcons.GetIndex(file.Name, false), lvGroup);
                item.SubItems.Add(ShellUtil.FormatSize(file.Length));
                item.SubItems.Add(ShellUtil.FormatDate(file.LastWriteTime));
                item.SubItems.Add(file.DirectoryName);
                item.Tag = file.FullName;
                list.Items.Add(item);
            }
            wasted += group[0].Length * (group.Count - 1);
        }
        list.EndUpdate();
        Theme.FitColumns(list);
        markButton.Enabled = deleteButton.Enabled = groups.Count > 0;
        if (groups.Count == 0)
            ShowEmpty("Одинаковых файлов нет");

        StatusChanged?.Invoke(groups.Count == 0
            ? "Одинаковых файлов не найдено"
            : $"Лишнее место: {ShellUtil.FormatSize(wasted)}. Отметьте копии, которые не нужны.");
    }

    void DeleteChecked()
    {
        var items = list.CheckedItems.Cast<ListViewItem>().ToList();
        if (items.Count == 0)
            return;

        // Хотя бы одна копия должна остаться
        foreach (ListViewGroup group in list.Groups)
        {
            if (group.Items.Cast<ListViewItem>().All(i => i.Checked))
            {
                Dialog.Info(this, "Оставьте одну копию", $"В «{group.Header}» отмечены все копии. Снимите отметку хотя бы с одной.");
                return;
            }
        }

        if (!Dialog.Confirm(this, "Удалить копии", $"Переместить в корзину файлов: {items.Count}? Удаление можно отменить в Журнале уборки.", "В корзину", true))
            return;

        int done = 0;
        foreach (var item in items)
        {
            try
            {
                Journal.DeleteToRecycleBin((string)item.Tag);
                list.Items.Remove(item);
                done++;
            }
            catch (Exception ex)
            {
                Dialog.Info(this, "Не удалось удалить", ex.Message);
                break;
            }
        }
        StatusChanged?.Invoke($"В корзину перемещено: {done}");
    }
}
