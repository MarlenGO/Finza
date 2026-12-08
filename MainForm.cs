namespace Finza;

class MainForm : Form
{
    readonly Indexer indexer = new Indexer();

    readonly TreeView tree = new TreeView
    {
        Dock = DockStyle.Fill,
        HideSelection = false,
        ShowLines = false,
        FullRowSelect = true,
        BorderStyle = BorderStyle.None
    };
    readonly Panel content = new Panel { Dock = DockStyle.Fill };

    readonly SearchPanel searchPanel = new SearchPanel { Dock = DockStyle.Fill };
    readonly PhotosPanel photosPanel = new PhotosPanel { Dock = DockStyle.Fill };
    readonly CleanupPanel cleanupPanel = new CleanupPanel { Dock = DockStyle.Fill };
    readonly JournalPanel journalPanel = new JournalPanel { Dock = DockStyle.Fill };
    readonly NotesPanel notesPanel = new NotesPanel { Dock = DockStyle.Fill };

    readonly ToolStripTextBox searchBox = new ToolStripTextBox { Alignment = ToolStripItemAlignment.Right, AutoSize = false, Width = 260 };
    readonly ToolStripStatusLabel statusLabel = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    readonly ToolStripStatusLabel indexLabel = new ToolStripStatusLabel();
    readonly ToolStripProgressBar progressBar = new ToolStripProgressBar { Style = ProgressBarStyle.Marquee, Visible = false };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly System.Windows.Forms.Timer searchTimer = new System.Windows.Forms.Timer { Interval = 250 };

    TreeNode searchNode, photosNode, cleanupNode, journalNode, notesNode;
    string searchScope;
    bool exiting;
    bool trayHintShown;

    public MainForm()
    {
        Text = "Finza";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Size = new Size(1100, 680);
        StartPosition = FormStartPosition.CenterScreen;

        // Панель инструментов
        var toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
        var rescanButton = new ToolStripButton("Переиндексировать");
        var rootsButton = new ToolStripButton("Папки индекса...");
        searchBox.TextBox.PlaceholderText = "Поиск по индексу";
        toolbar.Items.Add(rescanButton);
        toolbar.Items.Add(rootsButton);
        toolbar.Items.Add(searchBox);

        // Строка состояния
        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(statusLabel);
        statusStrip.Items.Add(progressBar);
        statusStrip.Items.Add(indexLabel);

        // Дерево слева
        tree.ImageList = ShellIcons.Small;
        BuildTree();

        var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
        split.Panel1.Controls.Add(tree);
        split.Panel2.Controls.Add(content);

        foreach (Control panel in new Control[] { searchPanel, photosPanel, cleanupPanel, journalPanel, notesPanel })
        {
            panel.Visible = false;
            content.Controls.Add(panel);
        }

        Controls.Add(split);
        Controls.Add(toolbar);
        Controls.Add(statusStrip);
        Load += (s, e) => split.SplitterDistance = 210;

        // Трей
        tray.Icon = Icon;
        tray.Text = "Finza";
        tray.Visible = true;
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Открыть", null, (s, e) => ShowFromTray());
        trayMenu.Items.Add("Переиндексировать", null, (s, e) => indexer.StartFullScan());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Выход", null, (s, e) => ExitApp());
        tray.ContextMenuStrip = trayMenu;
        tray.DoubleClick += (s, e) => ShowFromTray();

        // События
        tree.AfterSelect += (s, e) => OnTreeSelect(e.Node);
        searchBox.TextChanged += (s, e) =>
        {
            searchTimer.Stop();
            searchTimer.Start();
        };
        searchBox.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                searchTimer.Stop();
                RunSearch();
            }
        };
        searchTimer.Tick += (s, e) =>
        {
            searchTimer.Stop();
            RunSearch();
        };
        searchPanel.StatusChanged += text => statusLabel.Text = text;
        photosPanel.StatusChanged += text => statusLabel.Text = text;
        cleanupPanel.StatusChanged += text => statusLabel.Text = text;
        notesPanel.StatusChanged += text => statusLabel.Text = text;

        rescanButton.Click += (s, e) => indexer.StartFullScan();
        rootsButton.Click += (s, e) => EditRoots();

        indexer.Progress += (count, dir) => BeginInvoke(() =>
        {
            indexLabel.Text = indexer.IsScanning
                ? $"Индексирование: {count:N0} — {dir}"
                : $"Проиндексировано: {count:N0}";
        });
        indexer.ScanFinished += () => BeginInvoke(() =>
        {
            progressBar.Visible = false;
            rescanButton.Enabled = true;
            RunSearch();
        });
        indexer.ScanStarted += () => BeginInvoke(() =>
        {
            progressBar.Visible = true;
            rescanButton.Enabled = false;
            indexLabel.Text = "Индексирование...";
        });

        Shown += (s, e) => OnFirstShown();
        tree.SelectedNode = searchNode;
    }

    void BuildTree()
    {
        string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        string downloads = ShellIcons.DownloadsFolder();

        searchNode = AddNode(tree.Nodes, "Поиск", ShellIcons.GetStockIndex(ShellIcons.StockFind));
        photosNode = AddNode(tree.Nodes, "Фото", ShellIcons.GetPathIndex(pictures));
        cleanupNode = AddNode(tree.Nodes, "Уборка", ShellIcons.GetPathIndex(downloads));
        journalNode = AddNode(cleanupNode.Nodes, "Журнал", ShellIcons.GetStockIndex(ShellIcons.StockInfo));
        notesNode = AddNode(tree.Nodes, "Шпаргалка", ShellIcons.GetStockIndex(ShellIcons.StockKey));

        var drivesNode = AddNode(tree.Nodes, "Диски", ShellIcons.GetStockIndex(ShellIcons.StockDriveFixed));
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady)
                continue;
            string root = drive.RootDirectory.FullName;
            var node = AddNode(drivesNode.Nodes, ShellIcons.GetDisplayName(root), ShellIcons.GetPathIndex(root));
            node.Tag = root;
        }
        cleanupNode.Expand();
        drivesNode.Expand();
    }

    static TreeNode AddNode(TreeNodeCollection nodes, string text, int image)
    {
        var node = nodes.Add(text);
        node.ImageIndex = image;
        node.SelectedImageIndex = image;
        return node;
    }

    void OnTreeSelect(TreeNode node)
    {
        Control panel = searchPanel;
        if (node == photosNode)
            panel = photosPanel;
        else if (node == cleanupNode)
            panel = cleanupPanel;
        else if (node == journalNode)
            panel = journalPanel;
        else if (node == notesNode)
            panel = notesPanel;

        // Диск — поиск только по нему
        if (node == searchNode)
            searchScope = null;
        else if (node.Tag is string root)
            searchScope = root;

        foreach (Control c in content.Controls)
            c.Visible = c == panel;
        statusLabel.Text = "";

        if (panel == searchPanel)
            RunSearch();
        else if (panel == photosPanel)
            photosPanel.Activate();
        else if (panel == cleanupPanel)
            cleanupPanel.Activate();
        else if (panel == journalPanel)
            journalPanel.Reload();
        else if (panel == notesPanel)
            notesPanel.Reload();
    }

    void RunSearch()
    {
        if (!searchPanel.Visible)
        {
            if (searchBox.Text.Trim().Length == 0)
                return;
            tree.SelectedNode = searchNode; // вызовет поиск
            return;
        }
        searchPanel.Search(searchBox.Text, searchScope);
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
        else
        {
            string last = Db.GetSetting("last_scan");
            indexLabel.Text = last == null ? "Индекс не построен" : "Индекс от " + DateTime.Parse(last).ToString("dd.MM.yyyy HH:mm");
            if (last == null)
                indexer.StartFullScan();
        }
        indexer.StartWatching();
        searchBox.Focus();
    }

    void EditRoots()
    {
        using var dialog = new IndexSettingsForm(Indexer.GetRoots());
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        Indexer.SetRoots(dialog.Roots);
        indexer.StartWatching();
        if (MessageBox.Show(this, "Перестроить индекс сейчас?", "Finza",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            indexer.StartFullScan();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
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
                tray.ShowBalloonTip(3000, "Finza", "Приложение продолжает следить за изменениями файлов. Выход — через значок в трее.", ToolTipIcon.Info);
            }
            return;
        }
        tray.Visible = false;
        base.OnFormClosing(e);
    }
}
