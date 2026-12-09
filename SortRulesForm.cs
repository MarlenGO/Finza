namespace Finza;

// Свои категории для уборки и настройка Gemini
class SortRulesForm : RoundForm
{
    readonly TextBox rulesBox = new TextBox
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        AcceptsReturn = true,
        ScrollBars = ScrollBars.Vertical,
        WordWrap = false,
        Font = Theme.Mono,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface
    };
    readonly Toggle geminiToggle = new Toggle("Спрашивать Gemini про файлы, которые не подошли под правила");
    readonly TextBox keyBox = new TextBox { Width = 330, UseSystemPasswordChar = true, BorderStyle = BorderStyle.FixedSingle };
    readonly TextBox modelBox = new TextBox { Width = 200, BorderStyle = BorderStyle.FixedSingle };

    public SortRulesForm()
    {
        Text = "Правила уборки";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        MaximizeBox = false;
        Size = new Size(800, 720);
        MinimumSize = new Size(580, 540);
        Padding = new Padding(22, 4, 22, 16);
        Font = Theme.Base;
        BackColor = Theme.Background;

        var title = Theme.MakeLabel("Категории", Theme.Headline);
        var hint = Theme.MakeLabel(
            "Одна строка — одна категория:  Название: слова, .расширения, сайты\r\n" +
            "Слово ищется в имени файла и в адресе сайта, откуда файл скачан.\r\n" +
            "Файл попадает в первую подходящую строку. Например:  Мамины: мама, рецепт, одноклассники",
            Theme.Small, Theme.Muted);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 100, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Background };
        top.Controls.Add(title);
        top.Controls.Add(hint);

        var rulesCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(14, 12, 6, 12) };
        rulesCard.Controls.Add(rulesBox);

        // Gemini
        var gemini = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 200, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Background, Padding = new Padding(0, 14, 0, 0) };
        geminiToggle.Width = 700;
        var keyRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Background, Margin = new Padding(0, 6, 0, 0) };
        var keyLabel = Theme.MakeLabel("Ключ API:");
        keyLabel.Margin = new Padding(0, 4, 8, 0);
        keyRow.Controls.Add(keyLabel);
        keyRow.Controls.Add(keyBox);
        var getKey = new LinkLabel { Text = "Получить бесплатный ключ", AutoSize = true, LinkColor = Theme.Accent, LinkBehavior = LinkBehavior.HoverUnderline, Margin = new Padding(12, 4, 0, 0) };
        getKey.Click += (s, e) => ShellUtil.Open("https://aistudio.google.com/apikey");
        keyRow.Controls.Add(getKey);
        var modelRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Background, Margin = new Padding(0, 6, 0, 0) };
        var modelLabel = Theme.MakeLabel("Модель:");
        modelLabel.Margin = new Padding(0, 4, 22, 0);
        modelRow.Controls.Add(modelLabel);
        modelRow.Controls.Add(modelBox);
        var privacy = Theme.MakeLabel("В Google уходят только имена файлов и сайты, откуда они скачаны.\r\nСодержимое файлов и записи Хранилища не отправляются никогда.", Theme.Small, Theme.Muted);
        privacy.Margin = new Padding(0, 10, 0, 0);
        gemini.Controls.Add(geminiToggle);
        gemini.Controls.Add(keyRow);
        gemini.Controls.Add(modelRow);
        gemini.Controls.Add(privacy);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.Background, Padding = new Padding(0, 12, 0, 0) };
        var save = new PillButton("Сохранить", ButtonKind.Primary);
        var cancel = new PillButton("Отмена", ButtonKind.Gray) { DialogResult = DialogResult.Cancel };
        var reset = new PillButton("Как было по умолчанию", ButtonKind.Gray);
        save.Margin = new Padding(8, 0, 0, 0);
        cancel.Margin = new Padding(8, 0, 0, 0);
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(reset);
        CancelButton = cancel;

        Controls.Add(rulesCard);
        Controls.Add(top);
        Controls.Add(gemini);
        Controls.Add(buttons);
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
}
