namespace Finza;

class MainForm : RoundForm
{
    readonly Indexer indexer = new Indexer();

    readonly Panel content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    readonly StatusBar statusBar = new StatusBar();

    readonly SearchPanel searchPanel = new SearchPanel { Dock = DockStyle.Fill };
    readonly PhotosPanel photosPanel = new PhotosPanel { Dock = DockStyle.Fill };
    readonly CleanupPanel cleanupPanel = new CleanupPanel { Dock = DockStyle.Fill };
    readonly JournalPanel journalPanel = new JournalPanel { Dock = DockStyle.Fill };
    readonly NotesPanel notesPanel = new NotesPanel { Dock = DockStyle.Fill };
    readonly ActivityPanel activityPanel = new ActivityPanel { Dock = DockStyle.Fill };
    readonly SpacePanel spacePanel = new SpacePanel { Dock = DockStyle.Fill };
    readonly InboxPanel inboxPanel = new InboxPanel { Dock = DockStyle.Fill };
    readonly SettingsPanel settingsPanel = new SettingsPanel { Dock = DockStyle.Fill };
    DateTime lastOverflow;

    readonly List<(NavButton Button, Control Page)> nav = new();
    readonly Label indexLabel = new Label { Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Theme.Sidebar, TextAlign = ContentAlignment.MiddleLeft };
    readonly BusyLine busyLine = new BusyLine { Dock = DockStyle.Top, BackColor = Theme.Sidebar, Visible = false };
    readonly PillButton rescanButton = new PillButton("", ButtonKind.Subtle) { Glyph = Theme.GlyphRefresh, Dock = DockStyle.Right };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly QuickSearchForm quick = new QuickSearchForm();
    readonly PillButton updateButton = new PillButton("", ButtonKind.Tinted) { Glyph = Theme.GlyphDownload, Dock = DockStyle.Fill };
    readonly Panel updateRow = new Panel { Dock = DockStyle.Top, BackColor = Theme.Sidebar, Visible = false };
    readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer { Interval = 60 * 60 * 1000 };
    Panel bottom;
    Updater.Release update;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    CaptionButtons caption;
    bool exiting;
    bool trayHintShown;

    public MainForm()
    {
        caption = new CaptionButtons(this, true) { BackColor = Theme.Background };
        Text = "Finza";
        Icon = Logo.MakeIcon(64);
        // Не больше рабочей области экрана
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Size = new Size(Math.Min(Theme.S(1200), area.Width * 92 / 100), Math.Min(Theme.S(760), area.Height * 92 / 100));
        MinimumSize = new Size(Math.Min(Theme.S(960), area.Width * 80 / 100), Math.Min(Theme.S(620), area.Height * 80 / 100));
        StartPosition = FormStartPosition.CenterScreen;
        Font = Theme.Base;
        BackColor = Theme.Sidebar;
        KeyPreview = true;
        Padding = new Padding(1);

        // Боковое меню
        var sidebar = new Panel { Dock = DockStyle.Left, Width = Theme.S(220), BackColor = Theme.Sidebar };
        // Значок и имя — в полосе заголовка
        var logo = new Panel { Dock = DockStyle.Top, Height = Theme.S(48), BackColor = Theme.Sidebar };
        logo.Paint += (s, e) =>
        {
            int size = Theme.S(18);
            Logo.Draw(e.Graphics, new Rectangle(Theme.S(20), (Theme.S(40) - size) / 2, size, size));
            TextRenderer.DrawText(e.Graphics, "Finza", Theme.Bold, new Rectangle(Theme.S(48), 0, Theme.S(150), Theme.S(40)), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        };
        MakeDraggable(logo);
        var divider = Theme.MakeDivider(DockStyle.Right);

        var navHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar };
        AddNav(Theme.GlyphSearch, "Поиск", searchPanel);
        AddNav(Theme.GlyphActivity, "Активность", activityPanel);
        AddNav(Theme.GlyphInbox, "Входящие", inboxPanel);
        AddNav(Theme.GlyphPhoto, "Фото", photosPanel);
        AddNav(Theme.GlyphBroom, "Уборка", cleanupPanel);
        AddNav(Theme.GlyphDrive, "Пространство", spacePanel);
        AddNav(Theme.GlyphHistory, "Журнал уборки", journalPanel);
        AddNav(Theme.GlyphVault, "Хранилище", notesPanel);
        // Dock=Top кладёт последний сверху
        for (int i = nav.Count - 1; i >= 0; i--)
            navHost.Controls.Add(nav[i].Button);

        // Низ: настройки и состояние индекса
        AddNav(Theme.GlyphSettings, "Настройки", settingsPanel);
        var settingsButton = nav[^1].Button;
        var indexRow = new Panel { Dock = DockStyle.Bottom, Height = Theme.S(52), BackColor = Theme.Sidebar, Padding = new Padding(Theme.S(20), Theme.S(6), Theme.S(10), Theme.S(10)) };
        rescanButton.Height = rescanButton.Width = Theme.S(28);
        Theme.Tip(rescanButton, "Обновить индекс");
        var rescanHolder = new Panel { Dock = DockStyle.Right, Width = Theme.S(28), BackColor = Theme.Sidebar, Padding = new Padding(0, Theme.S(4), 0, Theme.S(4)) };
        rescanHolder.Controls.Add(rescanButton);
        indexRow.Controls.Add(indexLabel);
        indexRow.Controls.Add(rescanHolder);
        bottom = new Panel { Dock = DockStyle.Bottom, Height = settingsButton.Height + Theme.S(8) + indexRow.Height + busyLine.Height, BackColor = Theme.Sidebar };
        var line = new Panel { Dock = DockStyle.Top, Height = Theme.S(8), BackColor = Theme.Sidebar };
        line.Paint += (s, e) =>
        {
            using var pen = new Pen(Theme.Separator);
            e.Graphics.DrawLine(pen, Theme.S(16), Theme.S(4), line.Width - Theme.S(16), Theme.S(4));
        };
        bottom.Controls.Add(indexRow);
        bottom.Controls.Add(busyLine);
        bottom.Controls.Add(settingsButton);
        bottom.Controls.Add(line);
        // Доступна новая версия
        updateRow.Height = Theme.ControlHeight + Theme.S(12);
        updateRow.Padding = new Padding(Theme.S(12), Theme.S(4), Theme.S(12), Theme.S(8));
        updateRow.Controls.Add(updateButton);
        bottom.Controls.Add(updateRow);
        updateButton.Click += (s, e) => InstallUpdate();
        updateTimer.Tick += (s, e) => CheckUpdate(false);
        busyLine.Dock = DockStyle.Bottom;

        sidebar.Controls.Add(navHost);
        sidebar.Controls.Add(bottom);
        sidebar.Controls.Add(logo);
        sidebar.Controls.Add(divider);

        // Страница: полоса заголовка, поля, строка состояния
        content.Padding = new Padding(Theme.PagePadding, CaptionButtons.ButtonHeight, Theme.PagePadding, 0);
        MakeDraggable(content);
        foreach (Control page in new Control[] { searchPanel, activityPanel, inboxPanel, photosPanel, cleanupPanel, spacePanel, journalPanel, notesPanel, settingsPanel })
        {
            page.Visible = false;
            content.Controls.Add(page);
        }
        var main = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        main.Controls.Add(content);
        main.Controls.Add(statusBar);

        Controls.Add(main);
        Controls.Add(sidebar);
        Controls.Add(caption);
        caption.BringToFront();

        // Трей
        tray.Icon = Icon;
        tray.Text = "Finza";
        tray.Visible = true;
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Открыть", null, (s, e) => ShowFromTray());
        trayMenu.Items.Add("Быстрый поиск   Alt+Shift+F", null, (s, e) => quick.Toggle());
        trayMenu.Items.Add("Обновить индекс", null, (s, e) => indexer.StartFullScan());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Выход", null, (s, e) => ExitApp());
        tray.ContextMenuStrip = trayMenu;
        tray.DoubleClick += (s, e) => ShowFromTray();

        // События
        searchPanel.StatusChanged += text => statusBar.Text = text;
        photosPanel.StatusChanged += text => statusBar.Text = text;
        cleanupPanel.StatusChanged += text => statusBar.Text = text;
        notesPanel.StatusChanged += text => statusBar.Text = text;
        journalPanel.StatusChanged += text => statusBar.Text = text;
        activityPanel.StatusChanged += text => statusBar.Text = text;
        inboxPanel.StatusChanged += text => { if (inboxPanel.Visible) statusBar.Text = text; };
        Inbox.Changed += () => BeginInvoke(UpdateInboxBadge);
        settingsPanel.StatusChanged += text => statusBar.Text = text;
        settingsPanel.RestartRequested += RestartApp;
        settingsPanel.RootsRequested += EditRoots;
        settingsPanel.RescanRequested += () => indexer.StartFullScan();
        settingsPanel.UpdateRequested += () => CheckUpdate(true);
        indexer.Overflow += () => BeginInvoke(OnOverflow);
        spacePanel.StatusChanged += text => { if (spacePanel.Visible) statusBar.Text = text; };
        rescanButton.Click += (s, e) => indexer.StartFullScan();

        indexer.Progress += (count, dir) => BeginInvoke(() =>
        {
            if (indexer.IsScanning)
                indexLabel.Text = $"Индексирую\r\n{count:N0} файлов";
        });
        indexer.ScanStarted += () => BeginInvoke(() =>
        {
            busyLine.Running = true;
            rescanButton.Enabled = false;
            indexLabel.Text = "Индексирую диски";
        });
        indexer.ScanFinished += () => BeginInvoke(() =>
        {
            busyLine.Running = false;
            rescanButton.Enabled = true;
            UpdateIndexInfo();
        });

        Shown += (s, e) => OnFirstShown();

        // Finza.exe photos|cleanup|journal|vault — открыть сразу раздел
        string start = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault() ?? "";
        SelectPage(start switch
        {
            "photos" => photosPanel,
            "cleanup" => cleanupPanel,
            "journal" => journalPanel,
            "vault" => notesPanel,
            "activity" => activityPanel,
            "space" => spacePanel,
            "inbox" => inboxPanel,
            "settings" => settingsPanel,
            _ => searchPanel
        });
    }

    void AddNav(string glyph, string text, Control page)
    {
        var button = new NavButton(glyph, text);
        button.Click += (s, e) => SelectPage(page);
        nav.Add((button, page));
    }

    void SelectPage(Control page)
    {
        // Без мигания при смене страницы
        content.SuspendLayout();
        foreach (var (button, p) in nav)
        {
            button.Selected = p == page;
            p.Visible = p == page;
        }
        content.ResumeLayout();
        statusBar.Text = "";

        if (page == searchPanel)
            searchPanel.Activate();
        else if (page == photosPanel)
            photosPanel.Activate();
        else if (page == cleanupPanel)
            cleanupPanel.Activate();
        else if (page == journalPanel)
            journalPanel.Reload();
        else if (page == notesPanel)
            notesPanel.Reload();
        else if (page == activityPanel)
            activityPanel.Activate();
        else if (page == spacePanel)
            spacePanel.Activate();
        else if (page == inboxPanel)
            inboxPanel.Activate();
        else if (page == settingsPanel)
            settingsPanel.Activate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Alt+Shift+F из любого окна
        RegisterHotKey(Handle, 1, 0x0001 | 0x0004 | 0x4000, (uint)Keys.F);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UnregisterHotKey(Handle, 1);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam == (IntPtr)1)
        {
            quick.Toggle();
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // Развёрнуто — без рамки
        Padding = WindowState == FormWindowState.Maximized ? Padding.Empty : new Padding(1);
        // Кнопки окна в правом углу
        if (caption != null)
            caption.Location = new Point(ClientSize.Width - Padding.Right - caption.Width, Padding.Top);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Ctrl+F — сразу к поиску
        if (keyData == (Keys.Control | Keys.F))
        {
            SelectPage(searchPanel);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    async void UpdateIndexInfo()
    {
        long count = await Task.Run(() =>
        {
            using var conn = Db.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM files";
            return (long)cmd.ExecuteScalar();
        });
        string last = Db.GetSetting("last_scan");
        string date = last == null ? "" : ShellUtil.FormatDate(DateTime.Parse(last));
        string when = date == "" ? "" : "\r\nОбновлён " + char.ToLower(date[0]) + date[1..];
        indexLabel.Text = $"{count:N0} файлов{when}";
    }

    // Windows потеряла часть событий
    void OnOverflow()
    {
        if (DateTime.Now - lastOverflow < TimeSpan.FromMinutes(10))
            return;
        lastOverflow = DateTime.Now;
        statusBar.Text = "Изменений было слишком много, Windows сообщила не обо всех. Обновляю индекс.";
        indexer.StartFullScan();
    }

    void RestartApp()
    {
        System.Diagnostics.Process.Start(Environment.ProcessPath, "settings --restart");
        ExitApp();
    }

    async void UpdateInboxBadge()
    {
        int count = await Task.Run(Inbox.NewCount);
        var button = nav.FirstOrDefault(n => n.Page == inboxPanel).Button;
        if (button != null)
            button.Badge = count;
    }

    void OnFirstShown()
    {
        var roots = Indexer.GetRoots();
        if (roots.Count == 0)
        {
            // Первый запуск
            using var dialog = new IndexSettingsForm(roots);
            if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Roots.Count > 0)
            {
                Indexer.SetRoots(dialog.Roots);
                indexer.StartFullScan();
            }
        }
        else if (Db.GetSetting("last_scan") == null)
            indexer.StartFullScan();
        else
            UpdateIndexInfo();

        indexer.StartWatching();
        ActivityLog.Start(indexer);
        Inbox.Restart();
        ContentIndex.Start(indexer);
        searchPanel.UpdateDrives();
        UpdateInboxBadge();
        if (searchPanel.Visible)
            searchPanel.Activate();
        updateTimer.Start();
        CheckUpdate(false);
    }

    // Сами — тихо, по кнопке — с ответом
    async void CheckUpdate(bool manual)
    {
#if DEBUG
        if (!manual)
            return;
#endif
        if (!manual && !Updater.Due())
            return;
        try
        {
            var found = await Updater.CheckAsync();
            if (found != null)
                ShowUpdate(found);
            if (manual && found == null)
                Dialog.Info(this, "Обновления", $"Установлена последняя версия Finza {Updater.CurrentText}.");
            else if (manual)
                InstallUpdate();
        }
        catch (Exception ex)
        {
            if (manual)
                Dialog.Info(this, "Обновления", "Не удалось проверить обновления. " + ex.Message);
        }
    }

    void ShowUpdate(Updater.Release found)
    {
        update = found;
        updateButton.Text = $"Обновить до {found.Version.ToString(3)}…";
        if (!updateRow.Visible)
        {
            updateRow.Visible = true;
            bottom.Height += updateRow.Height;
        }
    }

    async void InstallUpdate()
    {
        if (update == null || updateButton.Busy)
            return;
        string notes = update.Notes.Trim();
        if (notes.Length > 600)
            notes = notes[..600] + "…";
        string text = $"Доступна версия {update.Version.ToString(3)}, установлена {Updater.CurrentText}. Finza закроется, установит обновление и откроется снова.";
        if (notes.Length > 0)
            text += "\r\n\r\n" + notes;
        if (!Dialog.Confirm(this, "Обновление Finza", text, "Обновить"))
            return;
        updateButton.Busy = true;
        try
        {
            string msi = await Updater.DownloadAsync(update);
            Updater.StartInstall(msi);
            ExitApp();
        }
        catch (Exception ex)
        {
            updateButton.Busy = false;
            Dialog.Info(this, "Обновление Finza", "Не удалось скачать обновление. " + ex.Message);
        }
    }

    void EditRoots()
    {
        using var dialog = new IndexSettingsForm(Indexer.GetRoots());
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        Indexer.SetRoots(dialog.Roots);
        indexer.StartWatching();
        searchPanel.UpdateDrives();
        if (settingsPanel.Visible)
            settingsPanel.Activate();
        if (Dialog.Confirm(this, "Диски для поиска", "Перестроить индекс сейчас?", "Перестроить"))
            indexer.StartFullScan();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized)
            RestoreWindow();
        Activate();
    }

    void ExitApp()
    {
        exiting = true;
        indexer.CancelScan();
        indexer.StopWatching();
        tray.Visible = false;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Крестик — свернуть в трей
        if (!exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            photosPanel.ClearMemory();
            if (!trayHintShown)
            {
                trayHintShown = true;
                tray.ShowBalloonTip(3000, "Finza", "Finza продолжает следить за изменениями файлов. Выход — через значок в трее.", ToolTipIcon.Info);
            }
            return;
        }
        tray.Visible = false;
        base.OnFormClosing(e);
    }
}

// Строка состояния под страницей
class StatusBar : Control
{
    public StatusBar()
    {
        Dock = DockStyle.Bottom;
        Height = Theme.S(30);
        BackColor = Theme.Background;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        using (var pen = new Pen(Theme.Separator))
            g.DrawLine(pen, 0, 0, Width, 0);
        TextRenderer.DrawText(g, Text, Theme.Small, new Rectangle(Theme.PagePadding, 1, Width - 2 * Theme.PagePadding, Height - 1), Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }
}
