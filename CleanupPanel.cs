using System.Security.Cryptography;

namespace Finza;

// Уборка Загрузок и Рабочего стола
class CleanupPanel : UserControl
{
    public event Action<string> StatusChanged;

    static readonly Dictionary<string, string[]> Groups = new()
    {
        ["Документы"] = FileTypes.Documents,
        ["Картинки"] = FileTypes.Images,
        ["Архивы"] = FileTypes.Archives,
        ["Установщики"] = FileTypes.Installers,
        ["Видео"] = FileTypes.Video,
    };

    readonly NumericUpDown daysBox = new NumericUpDown { Minimum = 1, Maximum = 3650, Value = 30, Width = 60, Font = Theme.Base, Margin = new Padding(0, 4, 6, 0) };
    readonly Label folderLabel = Theme.MakeLabel("", Theme.Small, Theme.Muted);
    readonly List<(Chip Chip, string Path)> folderChips = new();
    readonly ActionCard sortCard = new ActionCard(Theme.GlyphFolder, "Разложить по папкам", "Документы, картинки, архивы, видео — каждые в свою папку");
    readonly ActionCard dupCard = new ActionCard(Theme.GlyphCopy, "Найти дубликаты", "Одинаковые файлы — вы выберете, что удалить");
    readonly Panel dupBar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Background, Visible = false };
    readonly Button deleteButton = Theme.MakeButton("Удалить отмеченные", true);
    readonly Button backButton = Theme.MakeButton("Назад к файлам");

    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        HideSelection = false
    };

    string folder;
    bool activated;
    bool busy;

    public CleanupPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Уборка", "Порядок в Загрузках и на Рабочем столе. Любое действие можно отменить в «Журнале уборки».");

        // Какую папку убираем
        var folders = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Background, WrapContents = false };
        AddFolderChip(folders, "Загрузки", ShellIcons.DownloadsFolder());
        AddFolderChip(folders, "Рабочий стол", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        var otherChip = new Chip("Другая папка...");
        otherChip.Click += (s, e) => PickOtherFolder(otherChip);
        folderChips.Add((otherChip, null));
        folders.Controls.Add(otherChip);
        folderLabel.Margin = new Padding(10, 8, 0, 0);
        folders.Controls.Add(folderLabel);

        // Действия
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 114, BackColor = Theme.Background, WrapContents = false };
        Theme.StretchCards(actions, 3);
        sortCard.Width = 300;
        dupCard.Width = 300;
        actions.Controls.Add(sortCard);
        actions.Controls.Add(dupCard);
        var oldPanel = new FlowLayoutPanel { Width = 300, Height = 100, BackColor = Theme.Background, Padding = new Padding(4, 14, 0, 0) };
        oldPanel.Controls.Add(Theme.MakeLabel("Подсвечивать файлы старше", Theme.Base));
        oldPanel.Controls.Add(daysBox);
        oldPanel.Controls.Add(Theme.MakeLabel("дней", Theme.Base));
        actions.Controls.Add(oldPanel);

        // Панель режима дубликатов
        var dupFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        dupFlow.Controls.Add(deleteButton);
        dupFlow.Controls.Add(backButton);
        dupBar.Controls.Add(dupFlow);

        Theme.StyleList(list);
        list.SmallImageList = ShellIcons.Small;
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(8) };
        card.Controls.Add(list);

        Controls.Add(card);
        Controls.Add(dupBar);
        Controls.Add(actions);
        Controls.Add(folders);
        Controls.Add(header);

        daysBox.Value = int.Parse(Db.GetSetting("old_days", "30"));
        daysBox.ValueChanged += (s, e) =>
        {
            Db.SetSetting("old_days", daysBox.Value.ToString());
            if (!dupBar.Visible)
                ShowFiles();
        };
        sortCard.Click += (s, e) => SortByType();
        dupCard.Click += (s, e) => FindDuplicates();
        deleteButton.Click += (s, e) => DeleteChecked();
        backButton.Click += (s, e) => ShowFiles();
        list.DoubleClick += (s, e) =>
        {
            if (list.SelectedItems.Count > 0)
                ShellUtil.Open((string)list.SelectedItems[0].Tag);
        };

        var menu = new ContextMenuStrip { Font = Theme.Base };
        menu.Items.Add("Открыть", null, (s, e) => ShellUtil.Open((string)list.SelectedItems[0].Tag));
        menu.Items.Add("Показать в папке", null, (s, e) => ShellUtil.ShowInExplorer((string)list.SelectedItems[0].Tag));
        menu.Items.Add("Копировать путь", null, (s, e) => Clipboard.SetText((string)list.SelectedItems[0].Tag));
        menu.Opening += (s, e) => e.Cancel = list.SelectedItems.Count == 0;
        list.ContextMenuStrip = menu;

        SelectFolder(folderChips[0].Chip, folderChips[0].Path, false);
    }

    void AddFolderChip(FlowLayoutPanel panel, string text, string path)
    {
        var chip = new Chip(text);
        chip.Click += (s, e) => SelectFolder(chip, path, true);
        folderChips.Add((chip, path));
        panel.Controls.Add(chip);
    }

    void PickOtherFolder(Chip chip)
    {
        using var dialog = new FolderBrowserDialog { SelectedPath = folder };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            SelectFolder(chip, dialog.SelectedPath, true);
    }

    void SelectFolder(Chip selected, string path, bool show)
    {
        foreach (var c in folderChips)
            c.Chip.Selected = c.Chip == selected;
        folder = path;
        folderLabel.Text = path;
        if (show)
            ShowFiles();
    }

    string Folder => folder;

    public void Activate()
    {
        if (!activated)
        {
            activated = true;
            ShowFiles();
        }
    }

    // Файлы верхнего уровня, старые подсвечены
    void ShowFiles()
    {
        if (busy)
            return;
        dupBar.Visible = false;
        list.BeginUpdate();
        list.Items.Clear();
        list.Groups.Clear();
        list.CheckBoxes = false;
        list.Columns.Clear();
        list.Columns.Add("Имя", 300);
        list.Columns.Add("Тип", 150);
        list.Columns.Add("Размер", 110, HorizontalAlignment.Right);
        list.Columns.Add("Изменён", 140);

        if (!Directory.Exists(Folder))
        {
            list.EndUpdate();
            StatusChanged?.Invoke("Папка не найдена");
            return;
        }

        var border = DateTime.Now.AddDays(-(double)daysBox.Value);
        int oldCount = 0;
        var entries = new DirectoryInfo(Folder).EnumerateFileSystemInfos()
            .Where(i => (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
            .OrderBy(i => (i.Attributes & FileAttributes.Directory) == 0)
            .ThenBy(i => i.Name);

        foreach (var info in entries)
        {
            bool isDir = (info.Attributes & FileAttributes.Directory) != 0;
            var item = new ListViewItem(info.Name, ShellIcons.GetIndex(info.Name, isDir));
            item.SubItems.Add(ShellIcons.GetTypeName(info.Name, isDir));
            item.SubItems.Add(isDir ? "" : ShellUtil.FormatSize(((FileInfo)info).Length));
            item.SubItems.Add(ShellUtil.FormatDate(info.LastWriteTime));
            item.Tag = info.FullName;
            if (!isDir && info.LastWriteTime < border)
            {
                item.BackColor = Theme.Warning;
                oldCount++;
            }
            list.Items.Add(item);
        }
        list.EndUpdate();
        StatusChanged?.Invoke($"Объектов: {list.Items.Count}, старше {daysBox.Value} дн.: {oldCount}");
    }

    static string GroupFor(string fileName)
    {
        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        foreach (var pair in Groups)
        {
            if (pair.Value.Contains(ext))
                return pair.Key;
        }
        return null;
    }

    void SortByType()
    {
        if (!Directory.Exists(Folder))
            return;

        var moves = new List<(string Src, string Group)>();
        foreach (string file in Directory.EnumerateFiles(Folder))
        {
            var attr = File.GetAttributes(file);
            if ((attr & (FileAttributes.Hidden | FileAttributes.System)) != 0)
                continue;
            string group = GroupFor(file);
            if (group != null)
                moves.Add((file, group));
        }
        if (moves.Count == 0)
        {
            MessageBox.Show(this, "Нечего раскладывать.", "Уборка", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string summary = string.Join("\n", moves.GroupBy(m => m.Group).Select(g => $"{g.Key}: {g.Count()}"));
        if (MessageBox.Show(this, $"Разложить {moves.Count} файлов по подпапкам?\n\n{summary}\n\nВсё можно отменить в Журнале.",
                "Уборка", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;

        Cursor = Cursors.WaitCursor;
        int done = 0;
        var errors = new List<string>();
        foreach (var (src, group) in moves)
        {
            try
            {
                string dst = ShellUtil.UniquePath(Path.Combine(Folder, group, Path.GetFileName(src)));
                Journal.MoveFile(src, dst);
                done++;
            }
            catch (Exception ex)
            {
                errors.Add(Path.GetFileName(src) + ": " + ex.Message);
            }
        }
        Cursor = Cursors.Default;

        ShowFiles();
        StatusChanged?.Invoke($"Перемещено: {done}");
        if (errors.Count > 0)
            MessageBox.Show(this, "Не удалось переместить:\n" + string.Join("\n", errors.Take(15)), "Уборка",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    async void FindDuplicates()
    {
        if (busy || !Directory.Exists(Folder))
            return;
        busy = true;
        dupCard.Enabled = false;
        string folder = Folder;

        var progress = new Progress<string>(text => StatusChanged?.Invoke(text));
        var groups = await Task.Run(() => HashDuplicates(folder, progress));

        busy = false;
        dupCard.Enabled = true;
        ShowDuplicates(groups);
    }

    // Сначала по размеру, потом SHA-256
    static List<List<FileInfo>> HashDuplicates(string folder, IProgress<string> progress)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var bySize = new DirectoryInfo(folder).EnumerateFiles("*", options)
            .Where(f => f.Length > 0)
            .GroupBy(f => f.Length)
            .Where(g => g.Count() > 1)
            .ToList();

        int total = bySize.Sum(g => g.Count());
        int done = 0;
        var result = new List<List<FileInfo>>();
        foreach (var sameSize in bySize)
        {
            var byHash = new Dictionary<string, List<FileInfo>>();
            foreach (var file in sameSize)
            {
                done++;
                progress.Report($"Хеширование: {done} из {total} — {file.Name}");
                try
                {
                    using var stream = file.OpenRead();
                    string hash = Convert.ToHexString(SHA256.HashData(stream));
                    if (!byHash.TryGetValue(hash, out var same))
                        byHash[hash] = same = new List<FileInfo>();
                    same.Add(file);
                }
                catch
                {
                    // файл занят
                }
            }
            result.AddRange(byHash.Values.Where(g => g.Count > 1));
        }
        return result.OrderByDescending(g => g[0].Length * (g.Count - 1)).ToList();
    }

    void ShowDuplicates(List<List<FileInfo>> groups)
    {
        list.BeginUpdate();
        list.Items.Clear();
        list.Groups.Clear();
        list.Columns.Clear();
        list.CheckBoxes = true;
        list.Columns.Add("Имя", 260);
        list.Columns.Add("Папка", 380);
        list.Columns.Add("Размер", 110, HorizontalAlignment.Right);
        list.Columns.Add("Изменён", 140);

        long wasted = 0;
        int number = 1;
        foreach (var group in groups)
        {
            var lvGroup = new ListViewGroup($"Группа {number++}: {group.Count} одинаковых файла, {ShellUtil.FormatSize(group[0].Length)} каждый");
            list.Groups.Add(lvGroup);
            foreach (var file in group.OrderBy(f => f.LastWriteTime))
            {
                var item = new ListViewItem(file.Name, ShellIcons.GetIndex(file.Name, false), lvGroup);
                item.SubItems.Add(file.DirectoryName);
                item.SubItems.Add(ShellUtil.FormatSize(file.Length));
                item.SubItems.Add(ShellUtil.FormatDate(file.LastWriteTime));
                item.Tag = file.FullName;
                list.Items.Add(item);
            }
            wasted += group[0].Length * (group.Count - 1);
        }
        list.EndUpdate();

        dupBar.Visible = true;
        StatusChanged?.Invoke(groups.Count == 0
            ? "Дубликатов не найдено"
            : $"Групп дубликатов: {groups.Count}, лишнее место: {ShellUtil.FormatSize(wasted)}. Отметьте файлы для удаления.");
    }

    void DeleteChecked()
    {
        var items = list.CheckedItems.Cast<ListViewItem>().ToList();
        if (items.Count == 0)
            return;

        // Хотя бы одна копия должна остаться
        foreach (ListViewGroup group in list.Groups)
        {
            if (group.Items.Cast<ListViewItem>().All(i => i.Checked))
            {
                MessageBox.Show(this, $"В «{group.Header}» отмечены все копии. Оставьте хотя бы одну.",
                    "Уборка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        if (MessageBox.Show(this, $"Переместить в корзину {items.Count} файлов?\nУдаление можно отменить в Журнале.",
                "Уборка", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;

        int done = 0;
        foreach (var item in items)
        {
            try
            {
                Journal.DeleteToRecycleBin((string)item.Tag);
                list.Items.Remove(item);
                done++;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Не удалось удалить", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                break;
            }
        }
        StatusChanged?.Invoke($"В корзину перемещено: {done}");
    }
}