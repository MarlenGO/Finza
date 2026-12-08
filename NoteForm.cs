namespace Finza;

// Диалог добавления/изменения записи
class NoteForm : Form
{
    readonly TextBox titleBox = new TextBox { Dock = DockStyle.Fill };
    readonly ComboBox categoryBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly TextBox tagsBox = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "через запятую" };

    // Пароль
    readonly Panel passwordPanel = new Panel { Dock = DockStyle.Fill };
    readonly TextBox loginBox = new TextBox { Dock = DockStyle.Top };
    readonly TextBox passwordBox = new TextBox { Dock = DockStyle.Top, UseSystemPasswordChar = true };
    readonly CheckBox showPassword = new CheckBox { Text = "Показать пароль", Dock = DockStyle.Top };

    // Текст (код, шаблон)
    readonly Panel textPanel = new Panel { Dock = DockStyle.Fill };
    readonly RadioButton textMode = new RadioButton { Text = "Текст", AutoSize = true, Checked = true };
    readonly RadioButton fileMode = new RadioButton { Text = "Файл или папка", AutoSize = true };
    readonly FlowLayoutPanel modePanel = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
    readonly TextBox textBox = new TextBox
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        AcceptsReturn = true,
        AcceptsTab = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        Font = new Font("Consolas", 10f)
    };

    // Файл
    readonly Panel filePanel = new Panel { Dock = DockStyle.Fill };
    readonly TextBox sourceBox = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
    readonly ComboBox originalBox = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Label originalLabel = new Label { Text = "Что сделать с оригиналом:", Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.BottomLeft };

    readonly Note note;

    public string SourcePath;          // выбранный файл/папка, null — без изменений
    public int OriginalAction;         // 0 оставить, 1 ярлык, 2 в корзину
    public bool KeepsFile;             // запись с файлом/папкой

    public NoteForm(Note note)
    {
        this.note = note;
        string kind = note.Category switch
        {
            Vault.Password => "пароль",
            Vault.Code => "код",
            Vault.Template => "шаблон",
            _ => "файл"
        };
        Text = note.Id == 0 ? "Сохранить " + kind : "Изменить: " + note.Title;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(600, 480);
        MinimumSize = new Size(420, 360);
        Padding = new Padding(10);

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.Controls.Add(MakeLabel("Название:"), 0, 0);
        table.Controls.Add(titleBox, 1, 0);
        table.Controls.Add(MakeLabel("Категория:"), 0, 1);
        table.Controls.Add(categoryBox, 1, 1);
        table.Controls.Add(MakeLabel("Теги:"), 0, 2);
        table.Controls.Add(tagsBox, 1, 2);

        var contentHost = new Panel { Dock = DockStyle.Fill };
        table.Controls.Add(contentHost, 0, 3);
        table.SetColumnSpan(contentHost, 2);

        // Пароль: порядок Dock=Top обратный
        passwordPanel.Controls.Add(showPassword);
        passwordPanel.Controls.Add(passwordBox);
        passwordPanel.Controls.Add(new Label { Text = "Пароль (хранится зашифрованным):", Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.BottomLeft });
        passwordPanel.Controls.Add(loginBox);
        passwordPanel.Controls.Add(new Label { Text = "Логин или заметка (не шифруется):", Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.BottomLeft });

        modePanel.Controls.Add(textMode);
        modePanel.Controls.Add(fileMode);
        textPanel.Controls.Add(textBox);
        textPanel.Controls.Add(modePanel);

        var sourceRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 32, ColumnCount = 3 };
        sourceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sourceRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        sourceRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var pickFile = new Button { Text = "Файл...", AutoSize = true };
        var pickFolder = new Button { Text = "Папка...", AutoSize = true };
        sourceRow.Controls.Add(sourceBox, 0, 0);
        sourceRow.Controls.Add(pickFile, 1, 0);
        sourceRow.Controls.Add(pickFolder, 2, 0);
        originalBox.Items.AddRange(new object[] { "Оставить на месте", "Заменить ярлыком", "Переместить в корзину" });
        originalBox.SelectedIndex = 1;
        filePanel.Controls.Add(originalBox);
        filePanel.Controls.Add(originalLabel);
        filePanel.Controls.Add(sourceRow);
        filePanel.Controls.Add(new Label { Text = "Исходный файл или папка (будет скопирован в хранилище):", Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.BottomLeft });

        contentHost.Controls.Add(passwordPanel);
        contentHost.Controls.Add(filePanel);
        contentHost.Controls.Add(textPanel);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, Padding = new Padding(0, 8, 0, 0) };
        var ok = new Button { Text = "ОК" };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        CancelButton = cancel;

        Controls.Add(table);
        Controls.Add(buttons);

        // Заполнение
        categoryBox.Items.AddRange(Vault.Categories);
        categoryBox.SelectedItem = note.Category;
        titleBox.Text = note.Title;
        tagsBox.Text = note.Tags;
        if (note.Category == Vault.Password)
        {
            loginBox.Text = note.Content ?? "";
            passwordBox.Text = Vault.Decrypt(note.Secret);
        }
        else if (note.Content != null)
        {
            textBox.Text = note.Content;
        }
        if (note.FileName != null)
        {
            fileMode.Checked = true;
            sourceBox.Text = "В хранилище: " + note.FileName;
        }

        categoryBox.SelectedIndexChanged += (s, e) => UpdateLayout();
        textMode.CheckedChanged += (s, e) => UpdateLayout();
        showPassword.CheckedChanged += (s, e) => passwordBox.UseSystemPasswordChar = !showPassword.Checked;
        pickFile.Click += (s, e) =>
        {
            using var dialog = new OpenFileDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK)
                SetSource(dialog.FileName);
        };
        pickFolder.Click += (s, e) =>
        {
            using var dialog = new FolderBrowserDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK)
                SetSource(dialog.SelectedPath);
        };
        ok.Click += (s, e) => Accept();
        UpdateLayout();
        Theme.ApplyToForm(this);
        ok.Text = "Сохранить";
        ok.BackColor = Theme.Accent;
        ok.ForeColor = Color.White;
        ok.FlatAppearance.BorderColor = Theme.Accent;
        ok.FlatAppearance.MouseOverBackColor = Theme.AccentDark;
    }

    static Label MakeLabel(string text)
    {
        return new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    }

    string Category => (string)categoryBox.SelectedItem;

    void SetSource(string path)
    {
        SourcePath = path;
        sourceBox.Text = path;
        if (titleBox.Text.Trim().Length == 0)
            titleBox.Text = Path.GetFileNameWithoutExtension(path);
    }

    void UpdateLayout()
    {
        bool isTemplate = Category == Vault.Template;
        bool templateFile = isTemplate && fileMode.Checked;

        passwordPanel.Visible = Category == Vault.Password;
        filePanel.Visible = Category == Vault.FileItem || templateFile;
        textPanel.Visible = Category == Vault.Code || (isTemplate && !templateFile);
        modePanel.Visible = isTemplate;

        // Для шаблона выбор режима сверху
        if (templateFile)
        {
            modePanel.Parent = filePanel;
            modePanel.SendToBack();
        }
        else if (modePanel.Parent != textPanel)
        {
            modePanel.Parent = textPanel;
            modePanel.SendToBack();
        }
        originalBox.Visible = Category == Vault.FileItem;
        originalLabel.Visible = Category == Vault.FileItem;
    }

    void Accept()
    {
        if (titleBox.Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "Придумайте название — по нему потом будет легко найти запись.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            titleBox.Focus();
            return;
        }

        bool needsFile = Category == Vault.FileItem || (Category == Vault.Template && fileMode.Checked);
        if (needsFile && SourcePath == null && note.FileName == null)
        {
            MessageBox.Show(this, "Выберите файл или папку.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        note.Title = titleBox.Text.Trim();
        note.Category = Category;
        note.Tags = string.Join(", ", tagsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        note.Secret = null;
        note.Content = null;

        if (Category == Vault.Password)
        {
            note.Content = loginBox.Text;
            note.Secret = Vault.Encrypt(passwordBox.Text);
        }
        else if (!needsFile)
        {
            note.Content = textBox.Text;
            SourcePath = null;
        }

        KeepsFile = needsFile;
        OriginalAction = Category == Vault.FileItem ? originalBox.SelectedIndex : 0;
        DialogResult = DialogResult.OK;
    }
}
