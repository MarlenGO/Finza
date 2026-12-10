namespace Finza;

// Диалог добавления/изменения записи
class NoteForm : RoundForm
{

    readonly TextBox titleBox = MakeBox();
    readonly TextBox tagsBox = MakeBox();
    readonly Segmented categorySwitch = new Segmented(Vault.Categories);
    Label heroTitle;

    // Пароль
    readonly Panel passwordPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    readonly TextBox loginBox = MakeBox();
    readonly TextBox passwordBox = MakeBox();

    // Текст (код, шаблон)
    readonly Toolbar modeRow = new Toolbar();
    readonly Segmented modeSwitch = new Segmented("Текст", "Файл или папка");
    readonly Panel textPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    readonly TextBox textBox = new TextBox
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        AcceptsReturn = true,
        AcceptsTab = true,
        ScrollBars = ScrollBars.Vertical,
        WordWrap = true,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        Font = Theme.Mono
    };

    // Файл
    readonly Panel filePanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    readonly Label sourceLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, BackColor = Theme.Surface };
    readonly Segmented originalSwitch = new Segmented("Оставить", "Заменить ярлыком", "В корзину");
    readonly Panel originalRow;

    readonly Label errorLabel = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Danger, TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Background };
    readonly Note note;

    public string SourcePath;          // выбранный файл/папка, null — без изменений
    public int OriginalAction;         // 0 оставить, 1 ярлык, 2 в корзину
    public bool KeepsFile;             // запись с файлом/папкой

    public NoteForm(Note note)
    {
        this.note = note;
        Text = note.Id == 0 ? "Новая запись" : note.Title;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Size = new Size(Theme.S(640), Theme.S(620));
        MinimumSize = new Size(Theme.S(520), Theme.S(540));
        Padding = new Padding(1);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(Theme.S(20), Theme.S(4), Theme.S(20), Theme.S(16)) };

        var categoryRow = new Toolbar();
        categoryRow.AddLeft(categorySwitch);

        var mainCard = Theme.MakeGroup(Theme.MakeRow("Название", titleBox), Theme.MakeRow("Теги", tagsBox, true));

        // Пароль: логин и скрытый пароль с «глазом»
        passwordBox.UseSystemPasswordChar = true;
        var eye = new Label
        {
            Text = Theme.GlyphEye,
            Font = Theme.IconsSmall,
            ForeColor = Theme.Muted,
            Dock = DockStyle.Right,
            Width = Theme.S(32),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            BackColor = Theme.Surface
        };
        Theme.Tip(eye, "Показать или скрыть");
        eye.Click += (s, e) =>
        {
            passwordBox.UseSystemPasswordChar = !passwordBox.UseSystemPasswordChar;
            eye.ForeColor = passwordBox.UseSystemPasswordChar ? Theme.Muted : Theme.Accent;
        };
        var passwordRow = Theme.MakeRow("Пароль", passwordBox, true);
        passwordRow.Controls.Add(eye);
        passwordPanel.Controls.Add(Theme.MakeGroup(Theme.MakeRow("Логин", loginBox), passwordRow));

        // Текст
        var textCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, BorderColor = Theme.Border, Padding = new Padding(Theme.S(12), Theme.S(10), 1, Theme.S(10)) };
        textCard.Controls.Add(new ScrollHost(textBox));
        textPanel.Controls.Add(textCard);

        // Файл
        var pickFile = new PillButton("Файл…", ButtonKind.Tinted) { Dock = DockStyle.Right };
        var pickFolder = new PillButton("Папка…", ButtonKind.Tinted) { Dock = DockStyle.Right };
        var sourceRow = Theme.MakeRow("Откуда", sourceLabel);
        int pad = (Theme.RowHeight - Theme.ControlHeight) / 2;
        var buttonsHost = new Panel { Dock = DockStyle.Right, Width = pickFile.Width + pickFolder.Width + Theme.Gap, BackColor = Theme.Surface, Padding = new Padding(0, pad, 0, pad) };
        var space = new Panel { Dock = DockStyle.Right, Width = Theme.Gap, BackColor = Theme.Surface };
        buttonsHost.Controls.Add(pickFile);
        buttonsHost.Controls.Add(space);
        buttonsHost.Controls.Add(pickFolder);
        sourceRow.Controls.Add(buttonsHost);
        originalSwitch.Dock = DockStyle.Right;
        originalSwitch.SelectedIndex = 1;
        var originalHost = new Panel { BackColor = Theme.Surface, Padding = new Padding(0, pad, 0, pad) };
        originalHost.Controls.Add(originalSwitch);
        originalRow = Theme.MakeRow("Оригинал", originalHost, true);
        filePanel.Controls.Add(Theme.MakeGroup(sourceRow, originalRow));

        modeRow.AddLeft(modeSwitch);

        var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        contentHost.Controls.Add(passwordPanel);
        contentHost.Controls.Add(filePanel);
        contentHost.Controls.Add(textPanel);
        contentHost.Controls.Add(modeRow);

        var spacer = new Panel { Dock = DockStyle.Top, Height = Theme.S(16), BackColor = Theme.Background };
        body.Controls.Add(contentHost);
        body.Controls.Add(spacer);
        body.Controls.Add(mainCard);
        body.Controls.Add(categoryRow);

        // Кнопки внизу, ошибка слева
        var footer = new DialogFooter();
        var ok = new PillButton("Сохранить", ButtonKind.Primary);
        var cancel = new PillButton("Отмена", ButtonKind.Tinted) { DialogResult = DialogResult.Cancel };
        errorLabel.Dock = DockStyle.None;
        errorLabel.AutoSize = true;
        errorLabel.BackColor = Theme.Sidebar;
        footer.AddLeft(errorLabel);
        footer.AddRight(cancel).AddRight(ok);
        CancelButton = cancel;

        Controls.Add(body);
        Controls.Add(footer);
        var bar = AddTitleBar("");
        heroTitle = (Label)bar.Controls[1];
        heroTitle.Font = Theme.Headline;

        // Заполнение
        categorySwitch.SelectedIndex = Math.Max(0, Array.IndexOf(Vault.Categories, note.Category));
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
            modeSwitch.SelectedIndex = 1;
            sourceLabel.Text = "В хранилище: " + note.FileName;
        }

        categorySwitch.Changed += i => UpdateLayout();
        modeSwitch.Changed += i => UpdateLayout();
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
        Shown += (s, e) => titleBox.Focus();
        UpdateLayout();
    }

    static TextBox MakeBox()
    {
        return new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text, Font = Theme.Base };
    }

    string Category => Vault.Categories[categorySwitch.SelectedIndex];

    void SetSource(string path)
    {
        SourcePath = path;
        sourceLabel.Text = path;
        sourceLabel.ForeColor = Theme.Text;
        if (titleBox.Text.Trim().Length == 0)
            titleBox.Text = Path.GetFileNameWithoutExtension(path);
    }

    void UpdateLayout()
    {
        bool isTemplate = Category == Vault.Template;
        bool templateFile = isTemplate && modeSwitch.SelectedIndex == 1;

        passwordPanel.Visible = Category == Vault.Password;
        filePanel.Visible = Category == Vault.FileItem || templateFile;
        textPanel.Visible = Category == Vault.Code || (isTemplate && !templateFile);
        modeRow.Visible = isTemplate;
        originalRow.Visible = Category == Vault.FileItem;
        filePanel.Controls[0].Height = (Category == Vault.FileItem ? 2 : 1) * Theme.RowHeight + 2;
        if (sourceLabel.Text.Length == 0)
        {
            sourceLabel.Text = "Не выбрано";
            sourceLabel.ForeColor = Theme.Muted;
        }

        string kind = Category switch
        {
            Vault.Password => "пароль",
            Vault.Code => "код",
            Vault.Template => "шаблон",
            _ => "файл"
        };
        heroTitle.Text = note.Id == 0 ? "Новый " + kind : note.Title;
        errorLabel.Text = "";
    }

    void Accept()
    {
        if (titleBox.Text.Trim().Length == 0)
        {
            errorLabel.Text = "Нужно название";
            titleBox.Focus();
            return;
        }

        bool needsFile = Category == Vault.FileItem || (Category == Vault.Template && modeSwitch.SelectedIndex == 1);
        if (needsFile && SourcePath == null && note.FileName == null)
        {
            errorLabel.Text = "Выберите файл или папку";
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
        OriginalAction = Category == Vault.FileItem ? originalSwitch.SelectedIndex : 0;
        DialogResult = DialogResult.OK;
    }
}
