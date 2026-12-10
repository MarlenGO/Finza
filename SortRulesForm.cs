namespace Finza;

// Свои категории для уборки и настройка Gemini
class SortRulesForm : RoundForm
{
    readonly TextBox rulesBox = new TextBox
    {
        Multiline = true,
        AcceptsReturn = true,
        ScrollBars = ScrollBars.Vertical,
        WordWrap = false,
        Font = Theme.Mono,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text
    };
    readonly Toggle geminiToggle = new Toggle("") { Dock = DockStyle.Right, Width = 46 };
    readonly TextBox keyBox = new TextBox { Dock = DockStyle.Fill, UseSystemPasswordChar = true, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text };
    readonly TextBox modelBox = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text };

    public SortRulesForm()
    {
        Text = "Правила уборки";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        MaximizeBox = false;
        Size = new Size(760, 720);
        MinimumSize = new Size(580, 600);
        Padding = new Padding(4);
        Font = Theme.Base;
        BackColor = Theme.Background;

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(28, 8, 28, 0) };

        // Категории
        var rulesTitle = MakeCaption("Категории");
        var format = new Label { Text = "Название: слова, .расширения, сайты", Dock = DockStyle.Top, Height = 26, Font = Theme.Small, ForeColor = Theme.Muted, Padding = new Padding(22, 0, 0, 4) };
        var rulesCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Radius = 12, Padding = new Padding(22, 12, 2, 12) };
        rulesCard.Controls.Add(new ScrollHost(rulesBox));

        // Gemini: строки как в Настройках
        var togglePanel = new Panel { BackColor = Theme.Surface };
        togglePanel.Controls.Add(geminiToggle);
        var keyRow = Theme.MakeRow("Ключ API", keyBox, false, 140);
        var getKey = new LinkLabel
        {
            Text = "Получить ключ",
            Dock = DockStyle.Right,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight,
            LinkColor = Theme.Accent,
            ActiveLinkColor = Theme.AccentDark,
            LinkBehavior = LinkBehavior.HoverUnderline,
            BackColor = Theme.Surface
        };
        getKey.Width = TextRenderer.MeasureText(getKey.Text, Theme.Base).Width + 8;
        getKey.Click += (s, e) => ShellUtil.Open("https://aistudio.google.com/apikey");
        keyRow.Controls.Add(getKey);
        getKey.SendToBack();   // докуется первым
        var geminiCard = Theme.MakeGroup(
            Theme.MakeRow("Помощь Gemini", togglePanel, false, 140),
            keyRow,
            Theme.MakeRow("Модель", modelBox, true, 140));
        var privacy = new Label
        {
            Text = "В Google уходят только имена файлов и адреса сайтов. Содержимое файлов и Хранилище остаются на компьютере.",
            Dock = DockStyle.Top,
            Height = 46,
            Font = Theme.Small,
            ForeColor = Theme.Muted,
            Padding = new Padding(22, 6, 22, 0)
        };
        var gemini = new Panel { Dock = DockStyle.Bottom, BackColor = Theme.Background };
        var geminiTitle = MakeCaption("Gemini");
        geminiTitle.Height += 10;
        geminiTitle.Padding = new Padding(22, 10, 0, 4);
        gemini.Height = geminiTitle.Height + geminiCard.Height + privacy.Height;
        gemini.Controls.Add(privacy);
        gemini.Controls.Add(geminiCard);
        gemini.Controls.Add(geminiTitle);

        body.Controls.Add(rulesCard);
        body.Controls.Add(format);
        body.Controls.Add(rulesTitle);
        body.Controls.Add(gemini);

        // Кнопки внизу
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 72, BackColor = Theme.Background, Padding = new Padding(28, 20, 28, 20) };
        var save = new PillButton("Сохранить", ButtonKind.Primary) { Dock = DockStyle.Right };
        var cancel = new PillButton("Отмена", ButtonKind.Gray) { Dock = DockStyle.Right, DialogResult = DialogResult.Cancel };
        var reset = new PillButton("Вернуть стандартные", ButtonKind.Gray) { Dock = DockStyle.Left };
        footer.Controls.Add(cancel);
        footer.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Gap, BackColor = Theme.Background });
        footer.Controls.Add(save);
        footer.Controls.Add(reset);
        CancelButton = cancel;

        Controls.Add(body);
        Controls.Add(footer);
        AddTitleBar(Text);

        rulesBox.Text = SmartSort.RulesText;
        // Без выделения всего текста
        Shown += (s, e) => rulesBox.Select(0, 0);
        geminiToggle.Checked = Db.GetSetting("gemini_on") == "1";
        keyBox.Text = SmartSort.GeminiKey();
        modelBox.Text = Db.GetSetting("gemini_model", SmartSort.DefaultModel);

        reset.Click += (s, e) => rulesBox.Text = SmartSort.DefaultRules;
        save.Click += (s, e) =>
        {
            Db.SetSetting("sort_rules", rulesBox.Text.Trim());
            Db.SetSetting("gemini_on", geminiToggle.Checked ? "1" : "0");
            Db.SetSetting("gemini_model", modelBox.Text.Trim().Length > 0 ? modelBox.Text.Trim() : SmartSort.DefaultModel);
            SmartSort.SaveGeminiKey(keyBox.Text.Trim());
            DialogResult = DialogResult.OK;
        };
    }

    // Заголовок группы
    static Label MakeCaption(string text)
    {
        return new Label { Text = text, Dock = DockStyle.Top, Height = 28, Font = Theme.Headline, ForeColor = Theme.Text, Padding = new Padding(22, 0, 0, 0), TextAlign = ContentAlignment.BottomLeft };
    }
}
