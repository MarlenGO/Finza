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
    readonly Toggle geminiToggle = new Toggle("");
    readonly TextBox keyBox = new TextBox { Dock = DockStyle.Fill, UseSystemPasswordChar = true, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text };
    readonly TextBox modelBox = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text };

    public SortRulesForm()
    {
        Text = "Правила уборки";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        MaximizeBox = false;
        Size = new Size(Theme.S(720), Theme.S(700));
        MinimumSize = new Size(Theme.S(560), Theme.S(580));
        Padding = new Padding(1);
        Font = Theme.Base;
        BackColor = Theme.Background;

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(Theme.S(20), 0, Theme.S(20), Theme.S(12)) };

        // Категории
        var rulesTitle = MakeCaption("Категории");
        var format = new Label { Text = "Название: слова, .расширения, сайты", Dock = DockStyle.Top, Height = Theme.S(24), Font = Theme.Small, ForeColor = Theme.Muted, Padding = new Padding(Theme.S(2), 0, 0, Theme.S(4)) };
        var rulesCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, BorderColor = Theme.Border, Padding = new Padding(Theme.S(12), Theme.S(10), 1, Theme.S(10)) };
        rulesCard.Controls.Add(new ScrollHost(rulesBox));

        // Gemini: строки как в Настройках
        var togglePanel = new Panel { BackColor = Theme.Surface, Padding = new Padding(0, (Theme.RowHeight - geminiToggle.Height) / 2, 0, 0) };
        geminiToggle.Dock = DockStyle.Left;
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
        getKey.Width = TextRenderer.MeasureText(getKey.Text, Theme.Base).Width + Theme.S(12);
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
            Height = Theme.S(44),
            Font = Theme.Small,
            ForeColor = Theme.Muted,
            Padding = new Padding(Theme.S(2), Theme.S(6), Theme.S(2), 0)
        };
        var gemini = new Panel { Dock = DockStyle.Bottom, BackColor = Theme.Background };
        var geminiTitle = MakeCaption("Gemini");
        geminiTitle.Height += Theme.S(12);
        gemini.Height = geminiTitle.Height + geminiCard.Height + privacy.Height;
        gemini.Controls.Add(privacy);
        gemini.Controls.Add(geminiCard);
        gemini.Controls.Add(geminiTitle);

        body.Controls.Add(rulesCard);
        body.Controls.Add(format);
        body.Controls.Add(rulesTitle);
        body.Controls.Add(gemini);

        // Кнопки внизу
        var footer = new DialogFooter();
        var save = new PillButton("Сохранить", ButtonKind.Primary);
        var cancel = new PillButton("Отмена", ButtonKind.Tinted) { DialogResult = DialogResult.Cancel };
        var reset = new PillButton("Вернуть стандартные", ButtonKind.Subtle);
        footer.AddLeft(reset);
        footer.AddRight(cancel).AddRight(save);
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
        return new Label { Text = text, Dock = DockStyle.Top, Height = Theme.S(28), Font = Theme.Bold, ForeColor = Theme.Text, Padding = new Padding(Theme.S(2), 0, 0, Theme.S(4)), TextAlign = ContentAlignment.BottomLeft };
    }
}
