using Microsoft.VisualBasic.FileIO;

namespace Finza;

// Хранилище: пароли, код, шаблоны, файлы
class NotesPanel : UserControl
{
    public event Action<string> StatusChanged;

    readonly TextBox searchBox;
    static readonly string[] FilterCategories = { null, Vault.Password, Vault.Code, Vault.Template, Vault.FileItem };
    readonly Segmented categorySwitch = new Segmented("Все", "Пароли", "Код", "Шаблоны", "Файлы");
    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        HideSelection = false,
        MultiSelect = false
    };
    readonly Label emptyLabel = new Label
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = Theme.Large,
        ForeColor = Theme.Muted,
        BackColor = Theme.Surface
    };

    // Карточка выбранной записи
    readonly Label detailTitle = new Label { Dock = DockStyle.Top, Height = 30, Font = Theme.Headline, ForeColor = Theme.Text, AutoEllipsis = true };
    readonly Label detailInfo = new Label { Dock = DockStyle.Top, Height = 50, Font = Theme.Small, ForeColor = Theme.Muted };
    readonly TextBox detailText = new TextBox
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        ScrollBars = ScrollBars.Vertical,
        Font = Theme.Mono,
        BackColor = Theme.FieldOnCard,
        ForeColor = Theme.Text
    };
    readonly FlowLayoutPanel detailButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 96, BackColor = Theme.Surface, Padding = new Padding(0, 14, 0, 0) };
    readonly Label detailEmpty = new Label
    {
        Dock = DockStyle.Fill,
        Text = "",
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = Theme.Muted,
        BackColor = Theme.Surface
    };
    readonly Panel detailBody = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };

    readonly System.Windows.Forms.Timer clipboardTimer = new System.Windows.Forms.Timer { Interval = 30000 };
    string clipboardSecret;   // для очистки буфера

    List<Note> notes = new();
    string categoryFilter;
    bool passwordVisible;

    public NotesPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Хранилище");

        // Что можно сохранить
        var cards = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 60, BackColor = Theme.Background, WrapContents = false };
        Theme.StretchCards(cards, 4);
        AddCard(cards, Theme.GlyphKey, "Новый пароль", "", Vault.Password, Theme.Green);
        AddCard(cards, Theme.GlyphCode, "Новый код", "", Vault.Code, Theme.Indigo);
        AddCard(cards, Theme.GlyphTemplate, "Новый шаблон", "", Vault.Template, Theme.Orange);
        AddCard(cards, Theme.GlyphFile, "Новый файл", "", Vault.FileItem, Theme.Teal);

        // Поиск и фильтр
        var searchPanel = Theme.MakeSearchBox(out searchBox);
        searchPanel.Width = 300;
        searchPanel.Margin = new Padding(0, 0, 12, 0);
        var filters = new Panel { Dock = DockStyle.Top, Height = Theme.ControlHeight + 2 * Theme.RowGap, BackColor = Theme.Background, Padding = new Padding(0, Theme.RowGap, 0, Theme.RowGap) };
        searchPanel.Dock = DockStyle.Fill;
        categorySwitch.Dock = DockStyle.Right;
        var filterGap = new Panel { Dock = DockStyle.Right, Width = 12, BackColor = Theme.Background };
        filters.Controls.Add(searchPanel);
        filters.Controls.Add(filterGap);
        filters.Controls.Add(categorySwitch);
        categorySwitch.Changed += i =>
        {
            categoryFilter = FilterCategories[i];
            Fill();
        };

        // Список слева
        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Название", 240);
        list.Columns.Add("Что это", 90);
        list.Columns.Add("Открыто", 120);
        var listCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(6, 8, 6, 8) };
        listCard.Controls.Add(new ScrollHost(list));
        listCard.Controls.Add(emptyLabel);

        // Подробности справа
        var detailCard = new RoundPanel { Dock = DockStyle.Right, Width = 380, BackColor = Theme.Surface, Padding = new Padding(18, 14, 18, 14) };
        // Текст записи в сером поле
        var textCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.FieldOnCard, Radius = 10, Padding = new Padding(12, 10, 2, 10) };
        textCard.Controls.Add(new ScrollHost(detailText));
        detailBody.Controls.Add(textCard);
        detailBody.Controls.Add(detailButtons);
        detailBody.Controls.Add(detailInfo);
        detailBody.Controls.Add(detailTitle);
        detailCard.Controls.Add(detailBody);
        detailCard.Controls.Add(detailEmpty);
        var gap = new Panel { Dock = DockStyle.Right, Width = 12, BackColor = Theme.Background };

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        body.Controls.Add(listCard);
        body.Controls.Add(gap);
        body.Controls.Add(detailCard);

        Controls.Add(body);
        Controls.Add(filters);
        Controls.Add(cards);
        Controls.Add(header);

        searchBox.TextChanged += (s, e) => Fill();
        list.DoubleClick += (s, e) => EditNote();
        list.SelectedIndexChanged += (s, e) =>
        {
            passwordVisible = false;
            ShowSelected();
        };
        list.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Delete)
                DeleteNote();
        };

        // Пароль в буфере — только 30 секунд
        clipboardTimer.Tick += (s, e) =>
        {
            clipboardTimer.Stop();
            try
            {
                if (clipboardSecret != null && Clipboard.ContainsText() && Clipboard.GetText() == clipboardSecret)
                    Clipboard.Clear();
            }
            catch
            {
            }
            clipboardSecret = null;
        };

        ShowSelected();
    }

    void AddCard(FlowLayoutPanel panel, string glyph, string title, string description, string category, Color color)
    {
        var card = new ActionCard(glyph, title, "", color);
        card.Click += (s, e) => EditInDialog(new Note { Category = category });
        panel.Controls.Add(card);
    }

    Note Selected()
    {
        if (list.SelectedItems.Count == 0)
            return null;
        return (Note)list.SelectedItems[0].Tag;
    }

    public void Reload()
    {
        notes = Vault.Load();
        Fill();
    }

    // Фильтр в памяти, свежие сверху
    void Fill()
    {
        long selectedId = Selected()?.Id ?? 0;
        string text = searchBox.Text.Trim();

        var shown = notes
            .Where(n => categoryFilter == null || n.Category == categoryFilter)
            .Where(n => text.Length == 0
                     || n.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                     || n.Tags.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(n => n.LastUsed)
            .ToList();

        list.BeginUpdate();
        list.Items.Clear();
        foreach (var note in shown)
        {
            var item = new ListViewItem(note.Title, IconFor(note));
            item.SubItems.Add(note.Category);
            item.SubItems.Add(ShellUtil.FormatDate(note.LastUsed));
            item.Tag = note;
            list.Items.Add(item);
            if (note.Id == selectedId)
                item.Selected = true;
        }
        list.EndUpdate();

        list.Parent.Visible = shown.Count > 0;
        emptyLabel.Visible = shown.Count == 0;
        emptyLabel.Text = notes.Count == 0
            ? "Здесь пока пусто"
            : "Ничего не найдено";
        StatusChanged?.Invoke("Записей: " + shown.Count);
        ShowSelected();
    }

    static int IconFor(Note note)
    {
        if (note.Category == Vault.Password)
            return ShellIcons.GetIndex("key.pfx", false);
        if (note.FileName == null)
            return ShellIcons.GetIndex("note.txt", false);
        bool isDir = Directory.Exists(Vault.StoredPath(note));
        return ShellIcons.GetIndex(note.FileName, isDir);
    }

    // Справа: что это и что с ним можно сделать
    void ShowSelected()
    {
        var note = Selected();
        detailBody.Visible = note != null;
        detailEmpty.Visible = note == null;
        detailButtons.Controls.Clear();
        if (note == null)
            return;

        detailTitle.Text = note.Title;
        string tags = note.Tags.Length > 0 ? ", " + note.Tags : "";
        detailInfo.Text = note.Category + tags + "\r\nСоздано " + ShellUtil.FormatDate(note.Created);

        if (note.Category == Vault.Password)
        {
            string login = string.IsNullOrEmpty(note.Content) ? "" : "Логин: " + note.Content + "\r\n\r\n";
            string password = passwordVisible ? Vault.Decrypt(note.Secret) : "••••••••••";
            detailText.Text = login + "Пароль: " + password;
            AddDetailButton("Скопировать пароль", true, CopySelected);
            if (!string.IsNullOrEmpty(note.Content))
                AddDetailButton("Скопировать логин", false, () => CopyText(note, note.Content));
            AddDetailButton(passwordVisible ? "Скрыть" : "Показать", false, () =>
            {
                passwordVisible = !passwordVisible;
                ShowSelected();
            });
        }
        else if (note.FileName != null)
        {
            detailText.Text = "Хранится в Finza:\r\n" + Vault.StoredPath(note);
            if (note.Category == Vault.Template)
                AddDetailButton("Создать копию в папке…", true, CreateFromTemplate);
            else
            {
                AddDetailButton("Открыть", true, () =>
                {
                    Vault.Touch(note);
                    ShellUtil.Open(Vault.StoredPath(note));
                });
                AddDetailButton("Сохранить копию…", false, CopyStoredTo);
            }
            AddDetailButton("Показать в папке", false, () => ShellUtil.ShowInExplorer(Vault.StoredPath(note)));
        }
        else
        {
            detailText.Text = note.Content ?? "";
            AddDetailButton("Скопировать", true, CopySelected);
            if (note.Category == Vault.Template)
                AddDetailButton("Сохранить в файл…", false, CreateFromTemplate);
        }

        AddDetailButton("Изменить", false, EditNote);
        AddDetailButton("Удалить", false, DeleteNote, true);
    }

    void AddDetailButton(string text, bool primary, Action action, bool danger = false)
    {
        var button = Theme.MakeButton(text, primary);
        if (danger)
            button.Kind = ButtonKind.Danger;
        button.Margin = new Padding(0, 0, 8, 8);
        button.Click += (s, e) => action();
        detailButtons.Controls.Add(button);
    }

    void CopySelected()
    {
        var note = Selected();
        if (note == null)
            return;

        if (note.Category == Vault.Password)
        {
            // Копируем, не показывая на экране
            string password = Vault.Decrypt(note.Secret);
            if (password.Length == 0)
                return;
            Clipboard.SetText(password);
            clipboardSecret = password;
            clipboardTimer.Stop();
            clipboardTimer.Start();
            Vault.Touch(note);
            StatusChanged?.Invoke("Пароль скопирован. Буфер обмена очистится через 30 секунд.");
        }
        else
        {
            CopyText(note, note.Content);
        }
    }

    void CopyText(Note note, string text)
    {
        if (string.IsNullOrEmpty(text))
            return;
        Clipboard.SetText(text);
        Vault.Touch(note);
        StatusChanged?.Invoke("Скопировано: " + note.Title);
    }

    void EditNote()
    {
        var note = Selected();
        if (note != null)
            EditInDialog(note);
    }

    void EditInDialog(Note note)
    {
        using var form = new NoteForm(note);
        if (form.ShowDialog(this) != DialogResult.OK)
        {
            Reload(); // отменить правки в объекте
            return;
        }

        try
        {
            // Запись больше без файла — убрать из хранилища
            if (!form.KeepsFile && note.FileName != null)
            {
                string dir = Vault.StorageDir(note);
                if (Directory.Exists(dir))
                    FileSystem.DeleteDirectory(dir, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                note.FileName = null;
            }

            Vault.Save(note);
            if (form.SourcePath != null)
            {
                Vault.Import(note, form.SourcePath);
                HandleOriginal(form.SourcePath, form.OriginalAction, Vault.StoredPath(note));
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Хранилище", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        Reload();
        SelectNote(note.Id);
    }

    void SelectNote(long id)
    {
        foreach (ListViewItem item in list.Items)
        {
            if (((Note)item.Tag).Id == id)
            {
                item.Selected = true;
                item.EnsureVisible();
            }
        }
    }

    // Оригинал: оставить / ярлык / в корзину
    static void HandleOriginal(string source, int action, string stored)
    {
        if (action == 0)
            return;

        bool isDir = Directory.Exists(source);
        if (isDir)
            FileSystem.DeleteDirectory(source, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        else
            FileSystem.DeleteFile(source, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);

        if (action == 1)
        {
            string folder = Path.GetDirectoryName(source);
            string link = ShellUtil.UniquePath(Path.Combine(folder, Path.GetFileNameWithoutExtension(source) + ".lnk"));
            Vault.CreateShortcut(link, stored);
        }
    }

    void DeleteNote()
    {
        var note = Selected();
        if (note == null)
            return;
        string extra = note.FileName != null ? "\nСохранённый файл будет перемещён в корзину." : "";
        if (MessageBox.Show(this, $"Удалить «{note.Title}»?{extra}", "Хранилище",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        Vault.Delete(note);
        Reload();
    }

    void CreateFromTemplate()
    {
        var note = Selected();
        if (note == null)
            return;

        try
        {
            if (note.FileName == null)
            {
                // Текстовый шаблон — в новый файл
                using var dialog = new SaveFileDialog { FileName = Vault.SafeName(note.Title) + ".txt", Filter = "Все файлы|*.*" };
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                File.WriteAllText(dialog.FileName, note.Content ?? "");
                Vault.Touch(note);
                ShellUtil.ShowInExplorer(dialog.FileName);
            }
            else
            {
                using var dialog = new FolderBrowserDialog { Description = "Куда положить копию шаблона" };
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                string target = Vault.CopyTo(note, dialog.SelectedPath);
                ShellUtil.ShowInExplorer(target);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Хранилище", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        Fill();
    }

    void CopyStoredTo()
    {
        var note = Selected();
        if (note == null)
            return;
        using var dialog = new FolderBrowserDialog { Description = "Куда сохранить копию" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            ShellUtil.ShowInExplorer(Vault.CopyTo(note, dialog.SelectedPath));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Хранилище", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        Fill();
    }
}
