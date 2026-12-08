using Microsoft.VisualBasic.FileIO;

namespace Finza;

// Шпаргалка: пароли, код, шаблоны, файлы
class NotesPanel : UserControl
{
    public event Action<string> StatusChanged;

    readonly TextBox searchBox = new TextBox { Width = 260, PlaceholderText = "Поиск по названию и тегам" };
    readonly ComboBox categoryFilter = new ComboBox { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        HideSelection = false,
        MultiSelect = false,
        BorderStyle = BorderStyle.None
    };

    // Просмотр выбранной записи
    readonly TextBox preview = new TextBox
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        Font = new Font("Consolas", 10f)
    };
    readonly Button copyButton = new Button { Text = "Скопировать", AutoSize = true };
    readonly Button showButton = new Button { Text = "Показать", AutoSize = true };
    readonly Button createButton = new Button { Text = "Создать здесь...", AutoSize = true };
    readonly Button openButton = new Button { Text = "Открыть", AutoSize = true };
    readonly Button saveCopyButton = new Button { Text = "Сохранить копию в...", AutoSize = true };
    readonly Button revealButton = new Button { Text = "Показать в проводнике", AutoSize = true };

    readonly System.Windows.Forms.Timer clipboardTimer = new System.Windows.Forms.Timer { Interval = 30000 };
    string clipboardSecret;   // для очистки буфера

    List<Note> notes = new();
    bool passwordVisible;

    public NotesPanel()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
        var addButton = new Button { Text = "Добавить...", AutoSize = true };
        var editButton = new Button { Text = "Изменить...", AutoSize = true };
        var deleteButton = new Button { Text = "Удалить", AutoSize = true };
        bar.Controls.Add(searchBox);
        bar.Controls.Add(categoryFilter);
        bar.Controls.Add(addButton);
        bar.Controls.Add(editButton);
        bar.Controls.Add(deleteButton);

        categoryFilter.Items.Add("Все");
        categoryFilter.Items.AddRange(Vault.Categories);
        categoryFilter.SelectedIndex = 0;

        list.SmallImageList = ShellIcons.Small;
        list.Columns.Add("Название", 260);
        list.Columns.Add("Категория", 90);
        list.Columns.Add("Теги", 200);
        list.Columns.Add("Создано", 120);
        list.Columns.Add("Использовано", 120);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
        actions.Controls.AddRange(new Control[] { copyButton, showButton, createButton, openButton, saveCopyButton, revealButton });
        var bottom = new Panel { Dock = DockStyle.Fill };
        bottom.Controls.Add(preview);
        bottom.Controls.Add(actions);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        split.Panel1.Controls.Add(list);
        split.Panel2.Controls.Add(bottom);
        Controls.Add(split);
        Controls.Add(bar);
        Load += (s, e) => split.SplitterDistance = Math.Max(100, Height / 2);

        searchBox.TextChanged += (s, e) => Fill();
        categoryFilter.SelectedIndexChanged += (s, e) => Fill();
        addButton.Click += (s, e) => AddNote();
        editButton.Click += (s, e) => EditNote();
        deleteButton.Click += (s, e) => DeleteNote();
        list.DoubleClick += (s, e) => EditNote();
        list.SelectedIndexChanged += (s, e) =>
        {
            passwordVisible = false;
            ShowSelected();
        };

        copyButton.Click += (s, e) => CopySelected();
        showButton.Click += (s, e) =>
        {
            passwordVisible = !passwordVisible;
            ShowSelected();
        };
        createButton.Click += (s, e) => CreateFromTemplate();
        openButton.Click += (s, e) =>
        {
            var note = Selected();
            if (note == null)
                return;
            Vault.Touch(note);
            ShellUtil.Open(Vault.StoredPath(note));
        };
        saveCopyButton.Click += (s, e) => CopyStoredTo();
        revealButton.Click += (s, e) =>
        {
            var note = Selected();
            if (note != null)
                ShellUtil.ShowInExplorer(Vault.StoredPath(note));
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
        string category = categoryFilter.SelectedIndex > 0 ? (string)categoryFilter.SelectedItem : null;

        var shown = notes
            .Where(n => category == null || n.Category == category)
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
            item.SubItems.Add(note.Tags);
            item.SubItems.Add(ShellUtil.FormatDate(note.Created));
            item.SubItems.Add(ShellUtil.FormatDate(note.LastUsed));
            item.Tag = note;
            list.Items.Add(item);
            if (note.Id == selectedId)
                item.Selected = true;
        }
        list.EndUpdate();
        StatusChanged?.Invoke("Записей: " + shown.Count);
        ShowSelected();
    }

    static int IconFor(Note note)
    {
        if (note.Category == Vault.Password)
            return ShellIcons.GetStockIndex(ShellIcons.StockKey);
        if (note.FileName == null)
            return ShellIcons.GetIndex("note.txt", false);
        bool isDir = Directory.Exists(Vault.StoredPath(note));
        return ShellIcons.GetIndex(note.FileName, isDir);
    }

    void ShowSelected()
    {
        var note = Selected();
        bool isPassword = note?.Category == Vault.Password;
        bool hasFile = note?.FileName != null;

        copyButton.Visible = note != null && !hasFile;
        showButton.Visible = isPassword;
        showButton.Text = passwordVisible ? "Скрыть" : "Показать";
        createButton.Visible = note?.Category == Vault.Template;
        openButton.Visible = hasFile && note.Category == Vault.FileItem;
        saveCopyButton.Visible = hasFile && note.Category == Vault.FileItem;
        revealButton.Visible = hasFile;

        if (note == null)
            preview.Text = "";
        else if (isPassword)
        {
            string login = string.IsNullOrEmpty(note.Content) ? "" : "Логин: " + note.Content + "\r\n";
            string password = passwordVisible ? Vault.Decrypt(note.Secret) : "••••••••";
            preview.Text = login + "Пароль: " + password;
        }
        else if (hasFile)
            preview.Text = "Хранится в: " + Vault.StoredPath(note);
        else
            preview.Text = note.Content ?? "";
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
            StatusChanged?.Invoke("Пароль скопирован. Буфер обмена очистится через 30 секунд.");
        }
        else
        {
            if (string.IsNullOrEmpty(note.Content))
                return;
            Clipboard.SetText(note.Content);
            StatusChanged?.Invoke("Скопировано: " + note.Title);
        }
        Vault.Touch(note);
        Fill();
    }

    void AddNote()
    {
        var note = new Note();
        if (categoryFilter.SelectedIndex > 0)
            note.Category = (string)categoryFilter.SelectedItem;
        EditInDialog(note);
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
            MessageBox.Show(this, ex.Message, "Шпаргалка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        Reload();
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
        if (MessageBox.Show(this, $"Удалить запись «{note.Title}»?{extra}", "Шпаргалка",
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
                using var dialog = new FolderBrowserDialog { Description = "Куда скопировать шаблон" };
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                string target = Vault.CopyTo(note, dialog.SelectedPath);
                ShellUtil.ShowInExplorer(target);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Шпаргалка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            MessageBox.Show(this, ex.Message, "Шпаргалка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        Fill();
    }
}
