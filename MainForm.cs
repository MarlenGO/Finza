namespace Finza;

class MainForm : RoundForm
{
    readonly Indexer indexer = new Indexer();

    readonly Panel content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(30, 22, 26, 6) };
    readonly Label statusLabel = new Label { Dock = DockStyle.Bottom, Height = 26, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };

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
    readonly Label indexLabel = new Label { Dock = DockStyle.Top, Height = 44, Font = Theme.Small, ForeColor = Theme.Muted, Padding = new Padding(17, 0, 10, 4) };
    readonly ProgressBar progressBar = new ProgressBar { Dock = DockStyle.Top, Height = 4, Style = ProgressBarStyle.Marquee, Visible = false };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly QuickSearchForm quick = new QuickSearchForm();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    CaptionButtons caption;
    bool exiting;
    bool trayHintShown;

    public MainForm()
    {
        caption = new CaptionButtons(this, true);
        Text = "Finza";
        Icon = Logo.MakeIcon(64);
        Size = new Size(1180, 740);
        MinimumSize = new Size(900, 640);
        StartPosition = FormStartPosition.CenterScreen;
        Font = Theme.Base;
        BackColor = Theme.Background;
        KeyPreview = true;
        Padding = new Padding(4);

        // Боковое меню
        var sidebar = new Panel { Dock = DockStyle.Left, Width = 230, BackColor = Theme.Sidebar };
        // Логотип на уровне заголовка
        var logo = new Panel { Dock = DockStyle.Top, Height = 82, BackColor = Theme.Sidebar };
        var logoFont = new Font(Theme.Title.FontFamily, 17f, FontStyle.Bold);
        logo.Paint += (s, e) =>
        {
            Logo.Draw(e.Graphics, new Rectangle(18, 24, 36, 36));
            TextRenderer.DrawText(e.Graphics, "Finza", logoFont, new Rectangle(64, 24, 150, 36), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        };
        MakeDraggable(logo);
        MakeDraggable(content);
        // Тонкая линия между меню и страницей
        var divider = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = Theme.Border };

        var navHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar };
        AddNav(Theme.GlyphSearch, "Поиск", searchPanel, Theme.Accent);
        AddNav(Theme.GlyphActivity, "Активность", activityPanel, Theme.Orange);
        AddNav(Theme.GlyphInbox, "Входящие", inboxPanel, Theme.Indigo);
        AddNav(Theme.GlyphPhoto, "Фото", photosPanel, Theme.Pink);
        AddNav(Theme.GlyphBroom, "Уборка", cleanupPanel, Theme.Purple);
        AddNav(Theme.GlyphDrive, "Пространство", spacePanel, Theme.Teal);
        AddNav(Theme.GlyphHistory, "Журнал уборки", journalPanel, Theme.Gray);
        AddNav(Theme.GlyphVault, "Хранилище", notesPanel, Theme.Green);
        AddNav(Theme.GlyphSettings, "Настройки", settingsPanel, Theme.Gray);
        // Dock=Top кладёт последний сверху
        for (int i = nav.Count - 1; i >= 0; i--)
            navHost.Controls.Add(nav[i].Button);

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 130, BackColor = Theme.Sidebar, Padding = new Padding(0, 0, 0, 12) };
        var rescanLink = MakeSideLink("Обновить индекс");
        var rootsLink = MakeSideLink("Диски для поиска");
        bottom.Controls.Add(rootsLink);
        bottom.Controls.Add(rescanLink);
        bottom.Controls.Add(progressBar);
        bottom.Controls.Add(indexLabel);

        sidebar.Controls.Add(navHost);
        sidebar.Controls.Add(bottom);
        sidebar.Controls.Add(logo);
        sidebar.Controls.Add(divider);

        foreach (Control page in new Control[] { searchPanel, activityPanel, inboxPanel, photosPanel, cleanupPanel, spacePanel, journalPanel, notesPanel, settingsPanel })
        {
            page.Visible = false;
            content.Controls.Add(page);
        }
        content.Controls.Add(statusLabel);

        Controls.Add(content);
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
        searchPanel.StatusChanged += text => statusLabel.Text = text;
        photosPanel.StatusChanged += text => statusLabel.Text = text;
        cleanupPanel.StatusChanged += text => statusLabel.Text = text;
        notesPanel.StatusChanged += text => statusLabel.Text = text;
        activityPanel.StatusChanged += text => statusLabel.Text = text;
        inboxPanel.StatusChanged += text => { if (inboxPanel.Visible) statusLabel.Text = text; };
        Inbox.Changed += () => BeginInvoke(UpdateInboxBadge);
        settingsPanel.StatusChanged += text => statusLabel.Text = text;
        settingsPanel.RestartRequested += RestartApp;
        indexer.Overflow += () => BeginInvoke(OnOverflow);
        spacePanel.StatusChanged += text => { if (spacePanel.Visible) statusLabel.Text = text; };
        rescanLink.Click += (s, e) => indexer.StartFullScan();
        rootsLink.Click += (s, e) => EditRoots();

        indexer.Progress += (count, dir) => BeginInvoke(() =>
        {
            if (indexer.IsScanning)
                indexLabel.Text = $"Индексирую\r\n{count:N0} файлов";
        });
        indexer.ScanStarted += () => BeginInvoke(() =>
        {
            progressBar.Visible = true;
            rescanLink.Enabled = false;
            indexLabel.Text = "Индексирую диски";
        });
        indexer.ScanFinished += () => BeginInvoke(() =>
        {
            progressBar.Visible = false;
            rescanLink.Enabled = true;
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

    void AddNav(string glyph, string text, Control page, Color color)
    {
        var button = new NavButton(glyph, text, color);
        button.Click += (s, e) => SelectPage(page);
        nav.Add((button, page));
    }

    static LinkLabel MakeSideLink(string text)
    {
        return new LinkLabel
        {
            Text = text,
            Dock = DockStyle.Top,
            Height = 26,
            Font = Theme.Small,
            Padding = new Padding(17, 0, 0, 0),
            LinkColor = Theme.Accent,
            ActiveLinkColor = Theme.AccentDark,
            LinkBehavior = LinkBehavior.HoverUnderline,
            BackColor = Theme.Sidebar
        };
    }

    void SelectPage(Control page)
    {
        foreach (var (button, p) in nav)
        {
            button.Selected = p == page;
            p.Visible = p == page;
        }
        statusLabel.Text = "";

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
        // Развёрнуто — без полей
        Padding = WindowState == FormWindowState.Maximized ? Padding.Empty : new Padding(4);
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
        indexLabel.Text = $"{count:N0} файлов в индексе{when}";
    }

    // Windows потеряла часть событий
    void OnOverflow()
    {
        if (DateTime.Now - lastOverflow < TimeSpan.FromMinutes(10))
            return;
        lastOverflow = DateTime.Now;
        statusLabel.Text = "Изменений было слишком много, Windows сообщила не обо всех. Обновляю индекс.";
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
        if (searchPanel.Visible)
            searchPanel.Activate();
    }

    void EditRoots()
    {
        using var dialog = new IndexSettingsForm(Indexer.GetRoots());
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        Indexer.SetRoots(dialog.Roots);
        indexer.StartWatching();
        searchPanel.UpdateDrives();
        if (MessageBox.Show(this, "Перестроить индекс сейчас?", "Finza",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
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
