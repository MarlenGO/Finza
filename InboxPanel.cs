namespace Finza;

// Единый центр новых файлов
class InboxPanel : UserControl
{
    public event Action<string> StatusChanged;

    static readonly string[] TypeKeys = { null, "doc", "img", "video", "zip", "exe" };

    readonly Segmented statusSwitch = new Segmented("Новые", "Отложенные", "Избранное", "Все");
    readonly Choice dateSwitch = new Choice("Появились", "Сегодня", "7 дней", "30 дней", "Всё время") { DefaultIndex = 3 };
    readonly Choice typeSwitch = new Choice("Тип", "Все", "Документы", "Картинки", "Видео", "Архивы", "Программы");
    readonly Choice folderSwitch = new Choice("Папка", "Все") { Visible = false };
    readonly PillButton sortButton = new PillButton("Разобрать по категориям", ButtonKind.Primary);
    readonly PillButton moveButton = new PillButton("Переместить…", ButtonKind.Tinted);
    readonly PillButton renameButton = new PillButton("Переименовать…", ButtonKind.Tinted);
    readonly PillButton keepButton = new PillButton("Оставить", ButtonKind.Tinted);
    readonly PillButton snoozeButton = new PillButton("Отложить", ButtonKind.Tinted);
    readonly PillButton starButton = new PillButton("В избранное", ButtonKind.Tinted);
    readonly PillButton deleteButton = new PillButton("Удалить", ButtonKind.Danger) { Glyph = Theme.GlyphDelete };
    readonly PillButton geminiButton = new PillButton("Спросить Gemini", ButtonKind.Tinted);
    readonly PillButton moreButton = new PillButton("", ButtonKind.Subtle) { Glyph = Theme.GlyphMore };
    readonly ListView list = new ListView { Dock = DockStyle.Fill, View = View.Details, HideSelection = false, CheckBoxes = true };
    readonly EmptyView emptyLabel = new EmptyView(Theme.GlyphInbox);
    readonly PreviewPane preview = new PreviewPane { Dock = DockStyle.Right };
    readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer { Interval = 400 };

    readonly Dictionary<string, (string Category, string Reason)> overrides = new(StringComparer.OrdinalIgnoreCase);
    List<string> folders = new();
    List<InboxItem> items = new();
    int version;

    public InboxPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Входящие");

        // Что показать: вкладки слева, фильтры справа
        var row1 = new Toolbar();
        row1.AddLeft(statusSwitch);
        row1.AddRight(dateSwitch).AddRight(typeSwitch).AddRight(folderSwitch);
        dateSwitch.SelectedIndex = 3;

        // Действия над отмеченными, удаление отдельно
        var actions = new Toolbar();
        actions.AddLeft(sortButton).AddLeft(moveButton).AddLeft(keepButton).AddLeft(snoozeButton).AddLeft(moreButton);
        actions.AddRight(deleteButton);
        Theme.Tip(moreButton, "Ещё");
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
        var listHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        listHost.Controls.Add(new ScrollHost(list));
        listHost.Controls.Add(emptyLabel);
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        body.Controls.Add(listHost);
        body.Controls.Add(new PreviewSplitter(preview, "preview_width"));
        body.Controls.Add(preview);

        Controls.Add(body);
        Controls.Add(actions);
        Controls.Add(row1);
        Controls.Add(header);

        folderSwitch.Changed += i => ShowRows();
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

        var menu = new ContextMenuStrip();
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
        if (active.SequenceEqual(folders))
            return;
        folders = active;
        folderSwitch.SetItems(folders.Select(ShortName).Prepend("Все").ToArray());
        folderSwitch.Visible = folders.Count > 1;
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
        string folder = folderSwitch.SelectedIndex > 0 && folderSwitch.SelectedIndex <= folders.Count ? folders[folderSwitch.SelectedIndex - 1] : null;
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
            Dialog.Info(this, "Не всё получилось", string.Join("\n", errors.Take(15)));
    }

    void DeleteTargets()
    {
        var targets = Targets();
        if (targets.Count == 0)
            return;
        if (!Dialog.Confirm(this, "Удалить файлы", $"Переместить в корзину файлов: {targets.Count}? Вернуть можно в Журнале уборки.", "В корзину", true))
            return;
        var errors = Inbox.Delete(targets.Select(i => i.Path));
        if (errors.Count > 0)
            Dialog.Info(this, "Не всё удалено", string.Join("\n", errors.Take(15)));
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
        Padding = new Padding(1);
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
            {
                item.UseItemStyleForSubItems = false;
                item.SubItems[4].ForeColor = Theme.WarningText;
            }
            list.Items.Add(item);
        }

        var bar = AddTitleBar("План действий");
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(Theme.S(12), 0, Theme.S(12), 0) };
        body.Controls.Add(new ScrollHost(list));

        var parts = new List<string> { $"Действий: {ops.Count}" };
        if (conflicts > 0)
            parts.Add($"конфликтов имён: {conflicts}");
        if (note != null)
            parts.Add(note);
        parts.Add("всё можно отменить в Журнале уборки");
        var info = new Label { Text = string.Join(", ", parts), AutoSize = true, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Theme.Sidebar };

        var footer = new DialogFooter();
        var ok = Theme.MakeButton("Выполнить", true);
        var cancel = new PillButton("Отмена", ButtonKind.Tinted);
        ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (s, e) => Close();
        footer.AddLeft(info);
        footer.AddRight(cancel).AddRight(ok);

        Controls.Add(body);
        Controls.Add(footer);
        bar.SendToBack();
        AcceptButton = ok;
        CancelButton = cancel;
        Size = new Size(Theme.S(920), Theme.S(560));
    }
}

// Ввод одной строки
class TextPromptForm : RoundForm
{
    readonly TextBox box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text, Font = Theme.Base };

    TextPromptForm(string title, string label, string value)
    {
        Text = title;
        Padding = new Padding(1);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;
        Resizable = false;
        box.Text = value;

        var bar = AddTitleBar(title);
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(Theme.S(20), Theme.S(4), Theme.S(20), 0) };
        var caption = new Label { Text = label, Dock = DockStyle.Top, Height = Theme.S(24), ForeColor = Theme.SecondaryText, BackColor = Theme.Background };
        var field = Theme.MakeField(box);
        field.Dock = DockStyle.Top;
        body.Controls.Add(field);
        body.Controls.Add(caption);

        var footer = new DialogFooter();
        var ok = Theme.MakeButton("Готово", true);
        var cancel = new PillButton("Отмена", ButtonKind.Tinted);
        ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (s, e) => Close();
        footer.AddRight(cancel).AddRight(ok);

        Controls.Add(body);
        Controls.Add(footer);
        Size = new Size(Theme.S(460), Theme.S(48 + 80) + footer.Height);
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
