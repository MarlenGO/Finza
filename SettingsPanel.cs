namespace Finza;

// Настройки новых разделов
class SettingsPanel : UserControl
{
    public event Action<string> StatusChanged;
    public event Action RestartRequested;

    static readonly string[] ThemeKeys = { "system", "light", "dark" };
    static readonly int[] KeepDays = { 30, 90, 180, 365 };
    static readonly string[] AiKeys = { "off", "local", "cloud" };
    const int LabelWidth = 190;

    readonly Segmented themeSwitch = new Segmented("Как в Windows", "Светлая", "Тёмная");
    readonly Toggle activityToggle = new Toggle("");
    readonly Segmented keepSwitch = new Segmented("30 дней", "90 дней", "Полгода", "Год");
    readonly Label excludeLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, BackColor = Theme.Surface };
    readonly Label inboxLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, BackColor = Theme.Surface, AutoEllipsis = true };
    readonly TextBox masksBox = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text, Font = Theme.Base };
    readonly Toggle autoToggle = new Toggle("");
    readonly Toggle contentToggle = new Toggle("");
    readonly Label contentLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, BackColor = Theme.Surface, AutoEllipsis = true };
    readonly Segmented aiSwitch = new Segmented("Выключен", "На компьютере", "Gemini");
    readonly Label geminiLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, BackColor = Theme.Surface };
    readonly System.Windows.Forms.Timer statsTimer = new System.Windows.Forms.Timer { Interval = 2000 };
    bool loading;

    public SettingsPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Настройки");

        var page = new Panel { BackColor = Theme.Background, AutoScroll = true, Padding = new Padding(0, 0, 24, 24) };
        var blocks = new List<Control>
        {
            Caption("Оформление"),
            Theme.MakeGroup(Theme.MakeRow("Тема", Hold(themeSwitch), true, LabelWidth)),
            Caption("Активность"),
            Theme.MakeGroup(
                Theme.MakeRow("Записывать", Hold(activityToggle), false, LabelWidth),
                Theme.MakeRow("Хранить", Hold(keepSwitch), false, LabelWidth),
                Theme.MakeRow("Без слежения", WithButton(excludeLabel, "Папки…", EditExcluded), false, LabelWidth),
                Theme.MakeRow("История", WithButton(new Label { Dock = DockStyle.Fill, BackColor = Theme.Surface }, "Очистить историю", ClearHistory, ButtonKind.Danger), true, LabelWidth)),
            Caption("Входящие"),
            Theme.MakeGroup(
                Theme.MakeRow("Папки", WithButton(inboxLabel, "Папки…", EditInboxFolders), false, LabelWidth),
                Theme.MakeRow("Не показывать", masksBox, false, LabelWidth),
                Theme.MakeRow("Раскладывать сами", Hold(autoToggle), true, LabelWidth)),
            Caption("Поиск по тексту"),
            Theme.MakeGroup(
                Theme.MakeRow("Индексировать", Hold(contentToggle), false, LabelWidth),
                Theme.MakeRow("Состояние", WithButton(contentLabel, "Переиндексировать всё", () =>
                {
                    ContentIndex.ReindexAll();
                    UpdateStats();
                }), true, LabelWidth)),
            Caption("Умный поиск"),
            Theme.MakeGroup(
                Theme.MakeRow("Режим", Hold(aiSwitch), false, LabelWidth),
                Theme.MakeRow("Gemini", WithButton(geminiLabel, "Ключ и модель…", EditGemini), true, LabelWidth))
        };
        for (int i = blocks.Count - 1; i >= 0; i--)
            page.Controls.Add(blocks[i]);
        // Высота для прокрутки
        page.AutoScrollMinSize = new Size(0, blocks.Sum(b => b.Height) + page.Padding.Bottom);

        Controls.Add(new ScrollHost(page));
        Controls.Add(header);

        themeSwitch.Changed += i =>
        {
            if (loading)
                return;
            Db.SetSetting("theme", ThemeKeys[i]);
            if (MessageBox.Show(this, "Тема применится после перезапуска Finza. Перезапустить сейчас?", "Тема",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                RestartRequested?.Invoke();
        };
        activityToggle.Changed += () => Db.SetSetting("activity_on", activityToggle.Checked ? "1" : "0");
        keepSwitch.Changed += i => Db.SetSetting("activity_days", KeepDays[i].ToString());
        masksBox.Leave += (s, e) => SaveMasks();
        masksBox.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SaveMasks();
            }
        };
        autoToggle.Changed += () =>
        {
            if (autoToggle.Checked && MessageBox.Show(this, "Finza будет сама переносить новые файлы, подходящие под правила, в папки категорий. Всё попадёт в Журнал уборки. Включить?",
                    "Входящие", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            {
                autoToggle.Checked = false;
                return;
            }
            Db.SetSetting("inbox_auto", autoToggle.Checked ? "1" : "0");
            Inbox.Restart();
        };
        contentToggle.Changed += () =>
        {
            Db.SetSetting("content_on", contentToggle.Checked ? "1" : "0");
            ContentIndex.Wake();
            UpdateStats();
        };
        aiSwitch.Changed += i =>
        {
            if (loading)
                return;
            if (i == 2 && MessageBox.Show(this, "В Gemini будет уходить только текст запроса, без имён файлов, их содержимого и истории. Включить?",
                    "Умный поиск", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            {
                loading = true;
                aiSwitch.SelectedIndex = Math.Max(0, Array.IndexOf(AiKeys, QueryParser.AiMode));
                loading = false;
                return;
            }
            Db.SetSetting("ai_mode", AiKeys[i]);
        };
        statsTimer.Tick += (s, e) => UpdateStats();
        VisibleChanged += (s, e) => statsTimer.Enabled = Visible;
    }

    static Label Caption(string text)
    {
        return new Label { Text = text, Dock = DockStyle.Top, Height = 40, Font = Theme.Headline, ForeColor = Theme.Text, Padding = new Padding(16, 0, 0, 6), TextAlign = ContentAlignment.BottomLeft };
    }

    // Переключатель по центру строки
    static Panel Hold(Control control)
    {
        var holder = new Panel { BackColor = Theme.Surface, Padding = new Padding(0, (Theme.RowHeight - control.Height) / 2, 0, 0) };
        control.Dock = DockStyle.Left;
        holder.Controls.Add(control);
        return holder;
    }

    static Panel WithButton(Label label, string text, Action click, ButtonKind kind = ButtonKind.Tinted)
    {
        var holder = new Panel { BackColor = Theme.Surface, Padding = new Padding(0, (Theme.RowHeight - Theme.ControlHeight) / 2, 0, (Theme.RowHeight - Theme.ControlHeight) / 2 - 1) };
        var button = new PillButton(text, kind) { Dock = DockStyle.Right };
        button.Click += (s, e) => click();
        holder.Controls.Add(label);
        holder.Controls.Add(button);
        return holder;
    }

    public void Activate()
    {
        loading = true;
        themeSwitch.SelectedIndex = Math.Max(0, Array.IndexOf(ThemeKeys, Db.GetSetting("theme", "system")));
        loading = false;
        activityToggle.Checked = ActivityLog.Enabled;
        keepSwitch.SelectedIndex = Math.Max(0, Array.IndexOf(KeepDays, int.Parse(Db.GetSetting("activity_days", "180"))));
        masksBox.Text = Inbox.ExcludeText;
        autoToggle.Checked = Inbox.AutoSort;
        contentToggle.Checked = ContentIndex.Enabled;
        loading = true;
        aiSwitch.SelectedIndex = Math.Max(0, Array.IndexOf(AiKeys, QueryParser.AiMode));
        loading = false;
        geminiLabel.Text = SmartSort.GeminiKey().Length > 0 ? "Ключ сохранён" : "Ключа нет";
        UpdateLabels();
        UpdateStats();
    }

    void UpdateLabels()
    {
        int excluded = ActivityLog.Excluded().Count;
        excludeLabel.Text = excluded == 0 ? "Нет" : $"Папок: {excluded}";
        var paused = Inbox.Paused();
        var folders = Inbox.Folders();
        string names = string.Join(", ", folders.Select(f => Path.GetFileName(f.TrimEnd('\\')) + (paused.Contains(f) ? " (пауза)" : "")));
        inboxLabel.Text = folders.Count == 0 ? "Нет" : names;
    }

    async void UpdateStats()
    {
        if (!IsHandleCreated)
            return;
        var stats = await Task.Run(ContentIndex.Stats);
        long get(string key) => stats.TryGetValue(key, out long v) ? v : 0;
        string text = $"Документов: {get("ok"):N0}";
        if (get("pending") > 0)
            text += $", в очереди {get("pending"):N0}";
        if (get("error") + get("locked") > 0)
            text += $", не прочитано {get("error") + get("locked"):N0}";
        if (!ContentIndex.Enabled)
            text += ", выключено";
        contentLabel.Text = text;
    }

    void SaveMasks()
    {
        string value = masksBox.Text.Trim();
        if (value == Inbox.ExcludeText)
            return;
        Db.SetSetting("inbox_exclude", value);
        Inbox.Restart();
        StatusChanged?.Invoke("Исключения сохранены");
    }

    void EditExcluded()
    {
        using var form = new FolderListForm("Без слежения", ActivityLog.Excluded(), null);
        if (form.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        ActivityLog.SetExcluded(form.Folders);
        UpdateLabels();
    }

    void EditInboxFolders()
    {
        var folders = Inbox.Folders();
        var paused = Inbox.Paused();
        var active = new HashSet<string>(folders.Where(f => !paused.Contains(f)), StringComparer.OrdinalIgnoreCase);
        using var form = new FolderListForm("Папки Входящих", folders, active);
        if (form.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        Inbox.SetFolders(form.Folders, form.Folders.Where(f => !form.Marked.Contains(f)));
        UpdateLabels();
    }

    void ClearHistory()
    {
        if (MessageBox.Show(this, "Удалить всю историю активности? Сами файлы не затрагиваются.", "Активность",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
            return;
        ActivityLog.Clear();
        StatusChanged?.Invoke("История очищена");
    }

    void EditGemini()
    {
        using var form = new SortRulesForm();
        form.ShowDialog(FindForm());
        geminiLabel.Text = SmartSort.GeminiKey().Length > 0 ? "Ключ сохранён" : "Ключа нет";
    }
}

// Список папок: добавить, убрать, отметить
class FolderListForm : RoundForm
{
    readonly ListBox list = new ListBox
    {
        Dock = DockStyle.Fill,
        DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = Theme.RowHeight,
        IntegralHeight = false,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        Font = Theme.Base
    };

    public List<string> Folders = new();
    public readonly HashSet<string> Marked;
    readonly bool checks;

    public FolderListForm(string title, List<string> folders, HashSet<string> marked)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        Resizable = false;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Size = new Size(560, 420);
        Padding = new Padding(4);
        checks = marked != null;
        Marked = marked ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string f in folders)
            list.Items.Add(f);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(28, 8, 28, 0) };
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Radius = 12, Padding = new Padding(6, 4, 2, 4) };
        card.Controls.Add(new ScrollHost(list));
        body.Controls.Add(card);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 72, BackColor = Theme.Background, Padding = new Padding(28, 20, 28, 20) };
        var ok = new PillButton("Готово", ButtonKind.Primary) { Dock = DockStyle.Right, DialogResult = DialogResult.OK };
        var cancel = new PillButton("Отмена", ButtonKind.Gray) { Dock = DockStyle.Right, DialogResult = DialogResult.Cancel };
        var add = new PillButton("Добавить…", ButtonKind.Tinted) { Dock = DockStyle.Left };
        var remove = new PillButton("Убрать", ButtonKind.Gray) { Dock = DockStyle.Left, Enabled = false };
        footer.Controls.Add(cancel);
        footer.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Gap, BackColor = Theme.Background });
        footer.Controls.Add(ok);
        footer.Controls.Add(remove);
        footer.Controls.Add(new Panel { Dock = DockStyle.Left, Width = Theme.Gap, BackColor = Theme.Background });
        footer.Controls.Add(add);
        AcceptButton = ok;
        CancelButton = cancel;

        Controls.Add(body);
        Controls.Add(footer);
        AddTitleBar(title);

        list.DrawItem += DrawRow;
        list.SelectedIndexChanged += (s, e) => { remove.Enabled = list.SelectedIndex >= 0; list.Invalidate(); };
        list.MouseDown += (s, e) =>
        {
            int index = list.IndexFromPoint(e.Location);
            // Клик по кружку — отметка
            if (!checks || index < 0 || e.X > 56)
                return;
            string f = (string)list.Items[index];
            if (!Marked.Remove(f))
                Marked.Add(f);
            list.Invalidate();
        };
        add.Click += (s, e) =>
        {
            using var dialog = new FolderBrowserDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK && !list.Items.Contains(dialog.SelectedPath))
            {
                list.Items.Add(dialog.SelectedPath);
                Marked.Add(dialog.SelectedPath);
            }
        };
        remove.Click += (s, e) =>
        {
            if (list.SelectedIndex < 0)
                return;
            Marked.Remove((string)list.SelectedItem);
            list.Items.RemoveAt(list.SelectedIndex);
        };
        ok.Click += (s, e) => Folders = list.Items.Cast<string>().ToList();
    }

    void DrawRow(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0)
            return;
        var g = e.Graphics;
        var r = e.Bounds;
        string folder = (string)list.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var back = new SolidBrush(selected ? Theme.Hover : Theme.Surface))
            g.FillRectangle(back, r);
        int x = r.X + 16;
        if (checks)
        {
            Theme.DrawCheck(g, new Rectangle(x, r.Y + (r.Height - 20) / 2, 20, 20), Marked.Contains(folder), false);
            x += 34;
        }
        var icons = ShellIcons.Small;
        int iconIndex = ShellIcons.GetIndex(folder, true);
        if (iconIndex >= 0 && iconIndex < icons.Images.Count)
        {
            icons.Draw(g, x, r.Y + (r.Height - icons.ImageSize.Height) / 2, iconIndex);
            x += icons.ImageSize.Width + 10;
        }
        TextRenderer.DrawText(g, folder, Theme.Base, new Rectangle(x, r.Y, r.Right - x - 12, r.Height), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
        if (e.Index < list.Items.Count - 1)
        {
            using var pen = new Pen(Theme.Separator);
            g.DrawLine(pen, x, r.Bottom - 1, r.Right, r.Bottom - 1);
        }
    }
}
