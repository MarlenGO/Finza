using System.Security.Cryptography;

namespace Finza;

// Уборка Загрузок и Рабочего стола
class CleanupPanel : UserControl
{
    public event Action<string> StatusChanged;

    enum Mode { Files, Plan, Duplicates }

    static readonly int[] OldDays = { 30, 90, 365, 0 };

    readonly Segmented folderSwitch = new Segmented("Загрузки", "Рабочий стол", "Другая папка…");
    readonly Segmented oldSwitch = new Segmented("30 дней", "90 дней", "Год", "Нет");
    readonly ActionCard smartCard = new ActionCard(Theme.GlyphSmart, "Разложить по смыслу",
        "Работа, торренты, Telegram — по папкам", Theme.Purple);
    readonly ActionCard dupCard = new ActionCard(Theme.GlyphCopy, "Найти дубликаты",
        "Одинаковые файлы — вы выберете, что удалить", Theme.Orange);
    readonly ActionCard rulesCard = new ActionCard(Theme.GlyphRules, "Свои категории",
        "«Работа», «Мамины»… и помощь Gemini", Theme.Indigo);

    readonly Panel modeBar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Theme.Background, Visible = false };
    readonly Label modeTitle = Theme.MakeLabel("", Theme.Headline);
    readonly PillButton applyButton = new PillButton("Разложить отмеченные", ButtonKind.Primary);
    readonly PillButton deleteButton = new PillButton("Удалить отмеченные", ButtonKind.Danger);
    readonly PillButton backButton = new PillButton("Назад к файлам", ButtonKind.Gray);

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
        var header = Theme.MakeHeader("Уборка", "Порядок в Загрузках и на Рабочем столе. Любое действие можно отменить в «Журнале уборки».");

        // Папка и подсветка старых
        var folderRow = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Background };
        var folderFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Background, WrapContents = false };
        folderFlow.Controls.Add(folderSwitch);
        var oldFlow = new FlowLayoutPanel { Dock = DockStyle.Right, Width = oldSwitch.Width + 95, BackColor = Theme.Background, WrapContents = false };
        var oldLabel = Theme.MakeLabel("Старые:", Theme.Base, Theme.Muted);
        oldLabel.Margin = new Padding(0, 7, 8, 0);
        oldFlow.Controls.Add(oldLabel);
        oldFlow.Controls.Add(oldSwitch);
        oldSwitch.Margin = new Padding(0);
        folderRow.Controls.Add(folderFlow);
        folderRow.Controls.Add(oldFlow);

        // Действия
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 114, BackColor = Theme.Background, WrapContents = false };
        actions.Controls.Add(smartCard);
        actions.Controls.Add(dupCard);
        actions.Controls.Add(rulesCard);
        Theme.StretchCards(actions, 3);

        // Полоса режима: план или дубликаты
        var modeFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Background, WrapContents = false, Padding = new Padding(0, 4, 0, 0) };
        modeTitle.Margin = new Padding(0, 7, 16, 0);
        modeFlow.Controls.Add(modeTitle);
        modeFlow.Controls.Add(applyButton);
        modeFlow.Controls.Add(deleteButton);
        modeFlow.Controls.Add(backButton);
        modeBar.Controls.Add(modeFlow);

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(6, 8, 6, 8) };
        card.Controls.Add(list);
        var gap = new Panel { Dock = DockStyle.Right, Width = 12, BackColor = Theme.Background };
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        body.Controls.Add(card);
        body.Controls.Add(gap);
        body.Controls.Add(preview);

        Controls.Add(body);
        Controls.Add(modeBar);
        Controls.Add(actions);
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
        smartCard.Click += (s, e) => StartSmartSort();
        dupCard.Click += (s, e) => FindDuplicates();
        rulesCard.Click += (s, e) => EditRules();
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

        var menu = new ContextMenuStrip { Font = Theme.Base };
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
        list.CheckBoxes = value != Mode.Files;
        preview.ShowFile(null);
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
            if (!isDir && Days > 0 && info.LastWriteTime < border)
            {
                item.BackColor = Theme.Warning;
                oldCount++;
            }
            list.Items.Add(item);
        }
        list.EndUpdate();
        string old = Days > 0 ? $", давно не трогали: {oldCount} (подсвечены)" : "";
        Theme.FitColumns(list);
        StatusChanged?.Invoke($"{folder} · объектов: {list.Items.Count}{old}");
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
        smartCard.Enabled = false;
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
        smartCard.Enabled = true;
        if (result.Count == 0)
        {
            StatusChanged?.Invoke("Раскладывать нечего — в папке нет файлов.");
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
        SetMode(Mode.Plan, $"План: {plans.Count} файлов → {groupsCount} папок");
        ResetList(("Имя", 300, false), ("Почему сюда", 170, false), ("Размер", 90, true));

        var order = SmartSort.LoadRules().Select(r => r.Name).Append(SmartSort.Other).ToList();
        foreach (var group in plans.GroupBy(p => p.Category).OrderBy(g => order.IndexOf(g.Key) < 0 ? 999 : order.IndexOf(g.Key)))
        {
            var lvGroup = new ListViewGroup($"{group.Key} — {group.Count()}");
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
        StatusChanged?.Invoke($"Отмечено {count}. Снимите галочки с того, что трогать не нужно. Правый клик — положить в другую папку.");
    }

    void ApplyPlan()
    {
        var items = list.CheckedItems.Cast<ListViewItem>().ToList();
        if (items.Count == 0)
            return;
        if (MessageBox.Show(this, $"Разложить {items.Count} файлов по папкам внутри «{Path.GetFileName(folder)}»?\nВсё можно отменить в Журнале уборки.",
                "Уборка", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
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
            MessageBox.Show(this, "Не удалось переместить:\n" + string.Join("\n", errors.Take(15)), "Уборка",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    async void FindDuplicates()
    {
        if (busy || !Directory.Exists(folder))
            return;
        busy = true;
        dupCard.Enabled = false;
        string target = folder;

        var progress = new Progress<string>(text => StatusChanged?.Invoke(text));
        var groups = await Task.Run(() => HashDuplicates(target, progress));

        busy = false;
        dupCard.Enabled = true;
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
                progress.Report($"Сравниваю файлы: {done} из {total} — {file.Name}");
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
                MessageBox.Show(this, $"В «{group.Header}» отмечены все копии. Оставьте хотя бы одну.",
                    "Уборка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        if (MessageBox.Show(this, $"Переместить в корзину {items.Count} файлов?\nУдаление можно отменить в Журнале.",
                "Уборка", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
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
                MessageBox.Show(this, ex.Message, "Не удалось удалить", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                break;
            }
        }
        StatusChanged?.Invoke($"В корзину перемещено: {done}");
    }
}
