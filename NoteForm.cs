namespace Finza;

// Диалог добавления/изменения записи
class NoteForm : RoundForm
{
    const int RowHeight = 46;

    readonly TextBox titleBox = MakeBox();
    readonly TextBox tagsBox = MakeBox();
    readonly Segmented categorySwitch = new Segmented(Vault.Categories);
    readonly Label heroTitle = new Label { AutoSize = false, Font = new Font(Theme.Title.FontFamily, 18f, FontStyle.Bold), ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    readonly Panel heroTile = new Panel { Size = new Size(44, 44), Location = new Point(0, 8) };

    // Пароль
    readonly Panel passwordPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    readonly TextBox loginBox = MakeBox();
    readonly TextBox passwordBox = MakeBox();

    // Текст (код, шаблон)
    readonly Panel modeRow = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Background };
    readonly Segmented modeSwitch = new Segmented("Текст", "Файл или папка");
    readonly Panel textPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    readonly TextBox textBox = new TextBox
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        AcceptsReturn = true,
        AcceptsTab = true,
        ScrollBars = ScrollBars.None,
        WordWrap = true,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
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
        Size = new Size(660, 650);
        MinimumSize = new Size(540, 560);
        Padding = new Padding(4);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(28, 0, 28, 0) };

        // Плитка и заголовок
        var hero = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.Background };
        heroTile.Paint += (s, e) =>
        {
            var (glyph, color) = Look(Category);
            Theme.DrawTile(e.Graphics, new Rectangle(0, 0, 43, 43), color, glyph, Theme.Icons);
        };
        heroTitle.Location = new Point(58, 8);
        heroTitle.Size = new Size(500, 44);
        hero.Resize += (s, e) => heroTitle.Width = hero.Width - 60;
        hero.Controls.Add(heroTile);
        hero.Controls.Add(heroTitle);
        MakeDraggable(hero);
        MakeDraggable(heroTitle);

        var categoryRow = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Theme.Background, Padding = new Padding(0, 6, 0, 10) };
        categorySwitch.Dock = DockStyle.Fill;
        categoryRow.Controls.Add(categorySwitch);

        var mainCard = MakeCard(Row("Название", titleBox), Row("Теги", tagsBox, true));

        // Пароль: логин и скрытый пароль с «глазом»
        passwordBox.UseSystemPasswordChar = true;
        var eye = new Label
        {
            Text = Theme.GlyphEye,
            Font = Theme.IconsSmall,
            ForeColor = Theme.Muted,
            Dock = DockStyle.Right,
            Width = 32,
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            BackColor = Theme.Surface
        };
        eye.Click += (s, e) =>
        {
            passwordBox.UseSystemPasswordChar = !passwordBox.UseSystemPasswordChar;
            eye.ForeColor = passwordBox.UseSystemPasswordChar ? Theme.Muted : Theme.Accent;
        };
        var passwordRow = Row("Пароль", passwordBox, true);
        passwordRow.Controls.Add(eye);
        passwordPanel.Controls.Add(MakeCard(Row("Логин", loginBox), passwordRow));

        // Текст
        var textCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Radius = 12, Padding = new Padding(14, 12, 4, 10) };
        textCard.Controls.Add(textBox);
        textBox.TextChanged += (s, e) => UpdateScroll();
        textBox.Resize += (s, e) => UpdateScroll();
        textPanel.Controls.Add(textCard);

        // Файл
        var pickFile = new PillButton("Файл…", ButtonKind.Tinted) { Dock = DockStyle.Right, Height = 30 };
        var pickFolder = new PillButton("Папка…", ButtonKind.Tinted) { Dock = DockStyle.Right, Height = 30 };
        var sourceRow = Row("Откуда", sourceLabel);
        var buttonsHost = new Panel { Dock = DockStyle.Right, Width = pickFile.Width + pickFolder.Width + 8, BackColor = Theme.Surface, Padding = new Padding(0, 8, 0, 8) };
        var space = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Theme.Surface };
        buttonsHost.Controls.Add(pickFile);
        buttonsHost.Controls.Add(space);
        buttonsHost.Controls.Add(pickFolder);
        sourceRow.Controls.Add(buttonsHost);
        originalSwitch.Dock = DockStyle.Right;
        originalSwitch.SelectedIndex = 1;
        var originalHost = new Panel { BackColor = Theme.Surface, Padding = new Padding(0, 7, 0, 7) };
        originalHost.Controls.Add(originalSwitch);
        originalRow = Row("Оригинал", originalHost, true);
        filePanel.Controls.Add(MakeCard(sourceRow, originalRow));

        modeSwitch.Dock = DockStyle.Left;
        var modePad = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(0, 0, 0, 14) };
        modePad.Controls.Add(modeSwitch);
        modeRow.Controls.Add(modePad);

        var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        contentHost.Controls.Add(passwordPanel);
        contentHost.Controls.Add(filePanel);
        contentHost.Controls.Add(textPanel);
        contentHost.Controls.Add(modeRow);

        var spacer = new Panel { Dock = DockStyle.Top, Height = 18, BackColor = Theme.Background };
        body.Controls.Add(contentHost);
        body.Controls.Add(spacer);
        body.Controls.Add(mainCard);
        body.Controls.Add(categoryRow);
        body.Controls.Add(hero);

        // Кнопки внизу
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 74, BackColor = Theme.Background, Padding = new Padding(28, 20, 28, 20) };
        var ok = new PillButton("Сохранить", ButtonKind.Primary) { Dock = DockStyle.Right };
        var cancel = new PillButton("Отмена", ButtonKind.Gray) { Dock = DockStyle.Right, DialogResult = DialogResult.Cancel };
        footer.Controls.Add(errorLabel);
        footer.Controls.Add(cancel);
        footer.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 10, BackColor = Theme.Background });
        footer.Controls.Add(ok);
        CancelButton = cancel;

        Controls.Add(body);
        Controls.Add(footer);
        AddTitleBar("");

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

    static (string Glyph, Color Color) Look(string category) => category switch
    {
        Vault.Password => (Theme.GlyphKey, Theme.Green),
        Vault.Code => (Theme.GlyphCode, Theme.Indigo),
        Vault.Template => (Theme.GlyphTemplate, Theme.Orange),
        _ => (Theme.GlyphFile, Theme.Teal)
    };

    // Строка как в Настройках iPhone
    static Panel Row(string label, Control field, bool last = false)
    {
        var row = new Panel { Dock = DockStyle.Top, Height = RowHeight, BackColor = Theme.Surface, Padding = new Padding(16, 0, 10, 1) };
        var caption = new Label { Text = label, Dock = DockStyle.Left, Width = 104, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Text, BackColor = Theme.Surface };
        Control holder = field;
        if (field is TextBox)
        {
            // Поле по центру строки
            holder = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(0, (RowHeight - field.PreferredSize.Height) / 2 + 1, 0, 0) };
            holder.Controls.Add(field);
            caption.Click += (s, e) => field.Focus();
            holder.Click += (s, e) => field.Focus();
        }
        holder.Dock = DockStyle.Fill;
        row.Controls.Add(holder);
        row.Controls.Add(caption);
        if (!last)
        {
            row.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.Separator);
                e.Graphics.DrawLine(pen, 16, row.Height - 1, row.Width, row.Height - 1);
            };
        }
        return row;
    }

    static RoundPanel MakeCard(params Panel[] rows)
    {
        var card = new RoundPanel { Dock = DockStyle.Top, BackColor = Theme.Surface, Radius = 12, Padding = new Padding(6, 4, 6, 4) };
        card.Height = rows.Length * RowHeight + 8;
        for (int i = rows.Length - 1; i >= 0; i--)
            card.Controls.Add(rows[i]);
        return card;
    }

    // Прокрутка только когда нужна
    void UpdateScroll()
    {
        int lines = textBox.GetLineFromCharIndex(textBox.TextLength) + 1;
        var want = lines * textBox.Font.Height > textBox.ClientSize.Height ? ScrollBars.Vertical : ScrollBars.None;
        if (textBox.ScrollBars != want)
            textBox.ScrollBars = want;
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
        filePanel.Controls[0].Height = (Category == Vault.FileItem ? 2 : 1) * RowHeight + 8;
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
        heroTile.Invalidate();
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
