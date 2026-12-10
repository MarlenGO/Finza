namespace Finza;

// Единый центр новых файлов
class InboxPanel : UserControl
{
    public event Action<string> StatusChanged;

    static readonly string[] TypeKeys = { null, "doc", "img", "video", "zip", "exe" };

    readonly Segmented statusSwitch = new Segmented("Новые", "Отложенные", "Избранное", "Все");
    readonly Segmented dateSwitch = new Segmented("Сегодня", "7 дней", "30 дней", "Всё время");
    readonly Segmented typeSwitch = new Segmented("Все типы", "Документы", "Картинки", "Видео", "Архивы", "Программы");
    readonly Panel folderHolder = new Panel { Dock = DockStyle.Right, BackColor = Theme.Background };
    readonly PillButton sortButton = new PillButton("Разобрать по категориям", ButtonKind.Primary);
    readonly PillButton moveButton = new PillButton("Переместить…", ButtonKind.Tinted);
    readonly PillButton renameButton = new PillButton("Переименовать…", ButtonKind.Tinted);
    readonly PillButton keepButton = new PillButton("Оставить", ButtonKind.Gray);
    readonly PillButton snoozeButton = new PillButton("Отложить", ButtonKind.Gray);
    readonly PillButton starButton = new PillButton("В избранное", ButtonKind.Gray);
    readonly PillButton deleteButton = new PillButton("Удалить", ButtonKind.Danger);
    readonly PillButton geminiButton = new PillButton("Спросить Gemini", ButtonKind.Tinted);
    readonly PillButton moreButton = new PillButton("Ещё…", ButtonKind.Gray);
    readonly ListView list = new ListView { Dock = DockStyle.Fill, View = View.Details, HideSelection = false, CheckBoxes = true };
    readonly Label emptyLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.Large, ForeColor = Theme.Muted, BackColor = Theme.Surface };
    readonly PreviewPane preview = new PreviewPane { Dock = DockStyle.Right };
    readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer { Interval = 400 };

    readonly Dictionary<string, (string Category, string Reason)> overrides = new(StringComparer.OrdinalIgnoreCase);
    Segmented folderSwitch;
    List<string> folders = new();
    List<InboxItem> items = new();
    int version;

    public InboxPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Входящие");

        var row1 = new Panel { Dock = DockStyle.Top, Height = Theme.ControlHeight, BackColor = Theme.Background };
        statusSwitch.Dock = DockStyle.Left;
        row1.Controls.Add(statusSwitch);
        row1.Controls.Add(folderHolder);

        var row2 = new Panel { Dock = DockStyle.Top, Height = Theme.ControlHeight + Theme.RowGap, Padding = new Padding(0, Theme.RowGap, 0, 0), BackColor = Theme.Background };
        typeSwitch.Dock = DockStyle.Left;
        dateSwitch.Dock = DockStyle.Right;
        row2.Controls.Add(typeSwitch);
        row2.Controls.Add(dateSwitch);
        dateSwitch.SelectedIndex = 3;

        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.ControlHeight + 2 * Theme.RowGap, Padding = new Padding(0, Theme.RowGap, 0, 0), BackColor = Theme.Background, WrapContents = false };
        // Редкие действия — в меню
        foreach (var b in new[] { sortButton, moveButton, keepButton, snoozeButton, deleteButton, moreButton })
            actions.Controls.Add(b);
        moreButton.Click += (s, e) =>
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Переименовать…", null, (s2, e2) => RenameTarget()).Enabled = renameButton.Enabled;
            menu.Items.Add(Selected()?.Favorite == true ? "Убрать из избранного" : "В избранное", null, (s2, e2) => ToggleStar()).Enabled = starButton.Enabled;
            if (geminiButton.Visible)
                menu.Items.Add("Спросить Gemini", null, (s2, e2) => AskGemini()).Enabled = geminiButton.Enabled;
            menu.Show(moreButton, new Point(0, moreButton.Height + 4));
        };

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Имя", 280);
        list.Columns.Add("Категория", 150);
        list.Columns.Add("Размер", 90, HorizontalAlignment.Right);
        list.Columns.Add("Появился", 130);
        list.Columns.Add("Папка", 200);
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(6, 8, 6, 8) };
        card.Controls.Add(new ScrollHost(list));
        card.Controls.Add(emptyLabel);
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        body.Controls.Add(card);
        body.Controls.Add(new PreviewSplitter(preview, "preview_width"));
        body.Controls.Add(preview);

        Controls.Add(body);
        Controls.Add(actions);
        Controls.Add(row2);
        Controls.Add(row1);
        Controls.Add(header);

        statusSwitch.Changed += i => ShowRows();
        dateSwitch.Changed += i => ShowRows();
        typeSwitch.Changed += i => ShowRows();
        sortButton.Click += (s, e) => SortTargets();
        moveButton.Click += (s, e) => MoveTargets();
        renameButton.Click += (s, e) => RenameTarget();
        keepButton.Click += (s, e) => { Inbox.SetStatus(Targets().Select(i => i.Path), "kept"); };
        snoozeButton.Click += (s, e) => { Inbox.SetStatus(Targets().Select(i => i.Path), "snoozed", DateTime.Now.AddDays(1)); };
        starButton.Click += (s, e) => ToggleStar();
        deleteButton.Click += (s, e) => DeleteTargets();
        geminiButton.Click += (s, e) => AskGemini();
        list.DoubleClick += (s, e) => { if (Selected() is { } i) ShellUtil.Open(i.Path); };
        list.SelectedIndexChanged += (s, e) => { preview.ShowFile(Selected()?.Path); UpdateButtons(); };
        list.ItemChecked += (s, e) => UpdateButtons();
        refresh.Tick += (s, e) => { refresh.Stop(); Reload(); };
        Inbox.Changed += () =>
        {
            if (IsHandleCreated)
                BeginInvoke(() => { refresh.Stop(); refresh.Start(); });
        };

        var menu = new ContextMenuStrip { Font = Theme.Base };
        menu.Opening += (s, e) =>
        {
            e.Cancel = Selected() == null;
            BuildMenu(menu);
        };
        list.ContextMenuStrip = menu;
    }

    void ToggleStar()
    {
        var targets = Targets();
        if (targets.Count > 0)
            Inbox.SetFavorite(targets.Select(i => i.Path), !targets.All(i => i.Favorite));
    }

    public void Activate()
    {
        UpdateFolders();
        Reload();
    }

    void UpdateFolders()
    {
        var active = Inbox.ActiveFolders();
        if (folderSwitch != null && active.SequenceEqual(folders))
            return;
        folders = active;
        folderHolder.Controls.Clear();
        folderSwitch = new Segmented(folders.Select(ShortName).Prepend("Все папки").ToArray()) { Dock = DockStyle.Right };
        folderSwitch.Changed += i => ShowRows();
        folderHolder.Width = folders.Count > 1 ? folderSwitch.Width : 0;
        if (folders.Count > 1)
            folderHolder.Controls.Add(folderSwitch);
    }

    static string ShortName(string folder)
    {
        if (string.Equals(folder, ShellIcons.DownloadsFolder(), StringComparison.OrdinalIgnoreCase))
            return "Загрузки";
        if (string.Equals(folder, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), StringComparison.OrdinalIgnoreCase))
            return "Рабочий стол";
        if (string.Equals(folder, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), StringComparison.OrdinalIgnoreCase))
            return "Документы";
        return Path.GetFileName(folder.TrimEnd('\\'));
    }

    async void Reload()
    {
        int my = ++version;
        List<InboxItem> loaded;
        try
        {
            loaded = await Task.Run(Inbox.Load);
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("Ошибка: " + ex.Message);
            return;
        }
        if (my != version)
            return;
        foreach (var item in loaded)
        {
            if (overrides.TryGetValue(item.Path, out var o))
            {
                item.Category = o.Category;
                item.Reason = o.Reason;
            }
        }
        items = loaded;
        ShowRows();
    }

    IEnumerable<InboxItem> Filtered()
    {
        var today = DateTime.Today;
        DateTime? from = dateSwitch.SelectedIndex switch { 0 => today, 1 => today.AddDays(-7), 2 => today.AddDays(-30), _ => null };
        string type = TypeKeys[typeSwitch.SelectedIndex];
        string folder = folderSwitch != null && folderSwitch.SelectedIndex > 0 ? folders[folderSwitch.SelectedIndex - 1] : null;
        foreach (var item in items)
        {
            bool statusOk = statusSwitch.SelectedIndex switch
            {
                0 => item.Status == "new",
                1 => item.Status == "snoozed",
                2 => item.Favorite,
                _ => true
            };
            if (!statusOk)
                continue;
            if (from != null && item.FirstSeen < from)
                continue;
            if (folder != null && !string.Equals(item.Folder, folder, StringComparison.OrdinalIgnoreCase))
                continue;
            if (type != null && !TypeExts(type).Contains(Path.GetExtension(item.Path).ToLowerInvariant()))
                continue;
            yield return item;
        }
    }

    static string[] TypeExts(string type) => type switch
    {
        "doc" => FileTypes.Documents,
        "img" => FileTypes.Images,
        "video" => FileTypes.Video,
        "zip" => FileTypes.Archives,
        _ => FileTypes.Installers
    };

    void ShowRows()
    {
        var checkedPaths = new HashSet<string>(list.CheckedItems.Cast<ListViewItem>().Select(i => ((InboxItem)i.Tag).Path), StringComparer.OrdinalIgnoreCase);
        string selected = Selected()?.Path;
        var rows = Filtered().OrderByDescending(i => i.FirstSeen).ToList();
        list.BeginUpdate();
        list.Items.Clear();
        foreach (var item in rows)
        {
            string name = Path.GetFileName(item.Path);
            var lv = new ListViewItem(name, ShellIcons.GetIndex(name, false));
            lv.SubItems.Add((item.Favorite ? "★ " : "") + item.Category);
            lv.SubItems.Add(ShellUtil.FormatSize(item.Size));
            lv.SubItems.Add(item.Status == "snoozed" ? "Отложен до " + item.Until.ToString("d MMM, HH:mm") : ShellUtil.FormatDate(item.FirstSeen));
            lv.SubItems.Add(ShortName(item.Folder));
            lv.Tag = item;
            lv.Checked = checkedPaths.Contains(item.Path);
            if (item.Category == SmartSort.Other)
                lv.SubItems[1].ForeColor = Theme.Muted;
            list.Items.Add(lv);
            if (item.Path == selected)
                lv.Selected = true;
        }
        list.EndUpdate();
        Theme.FitColumns(list);
        list.Parent.Visible = rows.Count > 0;
        emptyLabel.Visible = rows.Count == 0;
        emptyLabel.Text = Inbox.ActiveFolders().Count == 0 ? "Нет папок для наблюдения" : statusSwitch.SelectedIndex == 0 ? "Новых файлов нет" : "Пусто";
        geminiButton.Visible = SmartSort.GeminiEnabled;
        UpdateButtons();
        int fresh = items.Count(i => i.Status == "new");
        StatusChanged?.Invoke($"Необработанных: {fresh}" + (Inbox.AutoSort ? "    Подходящие под правила раскладываются сами" : ""));
    }

    InboxItem Selected() => list.SelectedItems.Count == 0 ? null : (InboxItem)list.SelectedItems[0].Tag;

    // Отмеченные, иначе выделенные
    List<InboxItem> Targets()
    {
        var source = list.CheckedItems.Count > 0 ? list.CheckedItems.Cast<ListViewItem>() : list.SelectedItems.Cast<ListViewItem>();
        return source.Select(i => (InboxItem)i.Tag).ToList();
    }

    void UpdateButtons()
    {
        int count = list.CheckedItems.Count > 0 ? list.CheckedItems.Count : list.SelectedItems.Count;
        foreach (var b in new[] { sortButton, moveButton, keepButton, snoozeButton, starButton, deleteButton })
            b.Enabled = count > 0;
        renameButton.Enabled = count == 1;
        sortButton.Text = count > 1 ? $"Разобрать {count} по категориям" : "Разобрать по категориям";
    }

    void BuildMenu(ContextMenuStrip menu)
    {
        menu.Items.Clear();
        menu.Items.Add("Открыть", null, (s, e) => { if (Selected() is { } i) ShellUtil.Open(i.Path); });
        menu.Items.Add("Показать в папке", null, (s, e) => { if (Selected() is { } i) ShellUtil.ShowInExplorer(i.Path); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Разобрать по категориям", null, (s, e) => SortTargets());
        menu.Items.Add("Переместить…", null, (s, e) => MoveTargets());
        menu.Items.Add("Переименовать…", null, (s, e) => RenameTarget());
        var category = new ToolStripMenuItem("Категория");
        foreach (string name in SmartSort.LoadRules().Select(r => r.Name).Append(SmartSort.Other))
        {
            string chosen = name;
            category.DropDownItems.Add(chosen, null, (s, e) =>
            {
                foreach (var item in Targets())
                {
                    overrides[item.Path] = (chosen, "выбрано вами");
                    item.Category = chosen;
                }
                ShowRows();
            });
        }
        menu.Items.Add(category);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Оставить", null, (s, e) => keepButton.PerformClick());
        menu.Items.Add("Отложить на день", null, (s, e) => snoozeButton.PerformClick());
        menu.Items.Add("Отложить на неделю", null, (s, e) => Inbox.SetStatus(Targets().Select(i => i.Path), "snoozed", DateTime.Now.AddDays(7)));
        menu.Items.Add(Selected()?.Favorite == true ? "Убрать из избранного" : "В избранное", null, (s, e) => ToggleStar());
        if (Selected()?.Status != "new")
            menu.Items.Add("Снова в новые", null, (s, e) => Inbox.SetStatus(Targets().Select(i => i.Path), "new"));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Удалить", null, (s, e) => DeleteTargets());
    }

    void SortTargets()
    {
        var targets = Targets();
        var ops = targets.Where(i => i.Category != SmartSort.Other)
            .Select(i => new InboxOp { Src = i.Path, Dst = Path.Combine(i.Folder, Vault.SafeName(i.Category), Path.GetFileName(i.Path)) })
            .ToList();
        int skipped = targets.Count - ops.Count;
        if (ops.Count == 0)
        {
            StatusChanged?.Invoke("У отмеченных файлов нет категории. Выберите её в меню или добавьте правило в Уборке.");
            return;
        }
        RunPlan(ops, skipped > 0 ? $"Без категории останутся на месте: {skipped}" : null);
    }

    void MoveTargets()
    {
        var targets = Targets();
        if (targets.Count == 0)
            return;
        using var dialog = new FolderBrowserDialog { SelectedPath = targets[0].Folder };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        var ops = targets.Select(i => new InboxOp { Src = i.Path, Dst = Path.Combine(dialog.SelectedPath, Path.GetFileName(i.Path)) }).ToList();
        RunPlan(ops, null);
    }

    void RenameTarget()
    {
        var item = Targets().FirstOrDefault();
        if (item == null)
            return;
        string name = TextPromptForm.Ask(FindForm(), "Переименовать", "Новое имя", Path.GetFileName(item.Path));
        if (string.IsNullOrWhiteSpace(name) || name == Path.GetFileName(item.Path))
            return;
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            StatusChanged?.Invoke("В имени есть недопустимые символы");
            return;
        }
        RunPlan(new List<InboxOp> { new InboxOp { Src = item.Path, Dst = Path.Combine(Path.GetDirectoryName(item.Path), name) } }, null);
    }

    void RunPlan(List<InboxOp> ops, string note)
    {
        using var form = new InboxPlanForm(ops, note);
        if (form.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var errors = Inbox.Apply(ops);
        StatusChanged?.Invoke($"Готово: {ops.Count - errors.Count}. Отменить можно в Журнале уборки.");
        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors.Take(15)), "Не всё получилось", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    void DeleteTargets()
    {
        var targets = Targets();
        if (targets.Count == 0)
            return;
        if (MessageBox.Show(this, $"Переместить в корзину файлов: {targets.Count}?\nВернуть можно в Журнале уборки.", "Входящие",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        var errors = Inbox.Delete(targets.Select(i => i.Path));
        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors.Take(15)), "Не всё удалено", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // Только имена и сайты, без содержимого
    async void AskGemini()
    {
        var unknown = Filtered().Where(i => i.Category == SmartSort.Other).ToList();
        if (unknown.Count == 0)
        {
            StatusChanged?.Invoke("Все файлы уже в категориях");
            return;
        }
        geminiButton.Enabled = false;
        StatusChanged?.Invoke("Спрашиваю Gemini...");
        var rules = SmartSort.LoadRules();
        var plans = unknown.Select(i => SmartSort.Classify(i.Path, rules)).ToList();
        string error = await SmartSort.AskGemini(plans, rules);
        geminiButton.Enabled = true;
        foreach (var plan in plans.Where(p => p.Category != SmartSort.Other))
            overrides[plan.Path] = (plan.Category, plan.Reason);
        Reload();
        if (error != null)
            StatusChanged?.Invoke(error);
    }
}

// План: что, откуда, куда
class InboxPlanForm : RoundForm
{
    public InboxPlanForm(List<InboxOp> ops, string note)
    {
        Text = "План";
        Size = new Size(900, 540);
        Padding = new Padding(4);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;

        var list = new ListView { Dock = DockStyle.Fill, View = View.Details };
        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Файл", 220);
        list.Columns.Add("Откуда", 200);
        list.Columns.Add("Куда", 200);
        list.Columns.Add("Новое имя", 160);
        list.Columns.Add("Конфликт", 200);

        // Конфликты имён заранее
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int conflicts = 0;
        foreach (var op in ops)
        {
            string dst = op.Dst;
            string dir = Path.GetDirectoryName(dst);
            string stem = Path.GetFileNameWithoutExtension(dst), ext = Path.GetExtension(dst);
            for (int n = 2; File.Exists(dst) || Directory.Exists(dst) || taken.Contains(dst); n++)
                dst = Path.Combine(dir, $"{stem} ({n}){ext}");
            taken.Add(dst);
            string conflict = dst != op.Dst ? "Имя занято, будет «" + Path.GetFileName(dst) + "»" : "";
            if (conflict.Length > 0)
                conflicts++;
            string name = Path.GetFileName(op.Src);
            var item = new ListViewItem(name, ShellIcons.GetIndex(name, false));
            item.SubItems.Add(Path.GetDirectoryName(op.Src));
            item.SubItems.Add(dir);
            item.SubItems.Add(Path.GetFileName(dst) != name ? Path.GetFileName(dst) : "");
            item.SubItems.Add(conflict);
            if (conflict.Length > 0)
                item.SubItems[4].ForeColor = Theme.Orange;
            list.Items.Add(item);
        }

        var bar = AddTitleBar("План");
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(28, 4, 28, 0) };
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Radius = 12, Padding = new Padding(6, 8, 6, 8) };
        card.Controls.Add(new ScrollHost(list));
        body.Controls.Add(card);

        var parts = new List<string> { $"Действий: {ops.Count}" };
        if (conflicts > 0)
            parts.Add($"конфликтов имён: {conflicts}");
        if (note != null)
            parts.Add(note);
        parts.Add("всё можно отменить в Журнале уборки");
        var info = new Label { Text = string.Join(", ", parts), Dock = DockStyle.Bottom, Height = 34, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(28, 0, 0, 0) };

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Theme.Background, Padding = new Padding(28, 12, 28, 20) };
        var ok = Theme.MakeButton("Выполнить", true);
        var cancel = new PillButton("Отмена", ButtonKind.Gray);
        ok.Dock = DockStyle.Right;
        cancel.Dock = DockStyle.Right;
        ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (s, e) => Close();
        footer.Controls.Add(cancel);
        footer.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Gap, BackColor = Theme.Background });
        footer.Controls.Add(ok);

        Controls.Add(body);
        Controls.Add(info);
        Controls.Add(footer);
        bar.SendToBack();
        AcceptButton = ok;
        CancelButton = cancel;
    }
}

// Ввод одной строки
class TextPromptForm : RoundForm
{
    readonly TextBox box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text, Font = Theme.Base };

    TextPromptForm(string title, string label, string value)
    {
        Text = title;
        Size = new Size(480, 220);
        Padding = new Padding(4);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;
        Resizable = false;
        box.Text = value;

        var bar = AddTitleBar(title);
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(28, 8, 28, 0) };
        body.Controls.Add(Theme.MakeGroup(Theme.MakeRow(label, box, true)));

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 72, BackColor = Theme.Background, Padding = new Padding(28, 20, 28, 20) };
        var ok = Theme.MakeButton("Готово", true);
        var cancel = new PillButton("Отмена", ButtonKind.Gray);
        ok.Dock = DockStyle.Right;
        cancel.Dock = DockStyle.Right;
        ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (s, e) => Close();
        footer.Controls.Add(cancel);
        footer.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Gap, BackColor = Theme.Background });
        footer.Controls.Add(ok);

        Controls.Add(body);
        Controls.Add(footer);
        bar.SendToBack();
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (s, e) =>
        {
            box.Focus();
            // Имя без расширения выделено
            int dot = value.LastIndexOf('.');
            box.Select(0, dot > 0 ? dot : value.Length);
        };
    }

    public static string Ask(IWin32Window owner, string title, string label, string value)
    {
        using var form = new TextPromptForm(title, label, value);
        return form.ShowDialog(owner) == DialogResult.OK ? form.box.Text.Trim() : null;
    }
}
