using System.Security.Cryptography;

namespace Finza;

// Уборка Загрузок и Рабочего стола
class CleanupPanel : UserControl
{
    public event Action<string> StatusChanged;

    static readonly Dictionary<string, string[]> Groups = new()
    {
        ["Документы"] = new[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".rtf", ".odt", ".ods", ".odp", ".csv", ".md", ".epub", ".djvu", ".fb2" },
        ["Картинки"] = new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic", ".svg", ".tif", ".tiff", ".ico" },
        ["Архивы"] = new[] { ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso" },
        ["Установщики"] = new[] { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle" },
        ["Видео"] = new[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv", ".m4v" },
    };

    readonly ComboBox folderBox = new ComboBox { Width = 320, DropDownStyle = ComboBoxStyle.DropDown };
    readonly NumericUpDown daysBox = new NumericUpDown { Minimum = 1, Maximum = 3650, Value = 30, Width = 60 };
    readonly Button sortButton = new Button { Text = "Разложить по типу", AutoSize = true };
    readonly Button dupButton = new Button { Text = "Найти дубликаты", AutoSize = true };
    readonly Button deleteButton = new Button { Text = "Удалить отмеченные", AutoSize = true, Visible = false };
    readonly Button backButton = new Button { Text = "К списку файлов", AutoSize = true, Visible = false };

    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        HideSelection = false,
        BorderStyle = BorderStyle.None
    };

    bool activated;
    bool busy;

    public CleanupPanel()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
        var browseButton = new Button { Text = "Обзор...", AutoSize = true };
        bar.Controls.Add(new Label { Text = "Папка:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        bar.Controls.Add(folderBox);
        bar.Controls.Add(browseButton);
        bar.Controls.Add(new Label { Text = "Старше, дн.:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
        bar.Controls.Add(daysBox);
        bar.Controls.Add(sortButton);
        bar.Controls.Add(dupButton);
        bar.Controls.Add(deleteButton);
        bar.Controls.Add(backButton);

        list.SmallImageList = ShellIcons.Small;
        Controls.Add(list);
        Controls.Add(bar);

        folderBox.Items.Add(ShellIcons.DownloadsFolder());
        folderBox.Items.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        folderBox.SelectedIndex = 0;
        daysBox.Value = int.Parse(Db.GetSetting("old_days", "30"));

        folderBox.SelectedIndexChanged += (s, e) => ShowFiles();
        folderBox.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                ShowFiles();
        };
        browseButton.Click += (s, e) =>
        {
            using var dialog = new FolderBrowserDialog { SelectedPath = folderBox.Text };
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;
            if (!folderBox.Items.Contains(dialog.SelectedPath))
                folderBox.Items.Add(dialog.SelectedPath);
            folderBox.SelectedItem = dialog.SelectedPath;
        };
        daysBox.ValueChanged += (s, e) =>
        {
            Db.SetSetting("old_days", daysBox.Value.ToString());
            if (!deleteButton.Visible)
                ShowFiles();
        };
        sortButton.Click += (s, e) => SortByType();
        dupButton.Click += (s, e) => FindDuplicates();
        deleteButton.Click += (s, e) => DeleteChecked();
        backButton.Click += (s, e) => ShowFiles();
        list.DoubleClick += (s, e) =>
        {
            if (list.SelectedItems.Count > 0)
                ShellUtil.Open((string)list.SelectedItems[0].Tag);
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть", null, (s, e) => ShellUtil.Open((string)list.SelectedItems[0].Tag));
        menu.Items.Add("Показать в проводнике", null, (s, e) => ShellUtil.ShowInExplorer((string)list.SelectedItems[0].Tag));
        menu.Items.Add("Копировать путь", null, (s, e) => Clipboard.SetText((string)list.SelectedItems[0].Tag));
        menu.Opening += (s, e) => e.Cancel = list.SelectedItems.Count == 0;
        list.ContextMenuStrip = menu;
    }

    string Folder => folderBox.Text.Trim();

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
        deleteButton.Visible = false;
        backButton.Visible = false;
        list.BeginUpdate();
        list.Items.Clear();
        list.Groups.Clear();
        list.CheckBoxes = false;
        list.Columns.Clear();
        list.Columns.Add("Имя", 320);
        list.Columns.Add("Тип", 160);
        list.Columns.Add("Размер", 90, HorizontalAlignment.Right);
        list.Columns.Add("Дата изменения", 120);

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
                item.BackColor = SystemColors.Info;
                item.ForeColor = SystemColors.InfoText;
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
        sortButton.Enabled = false;
        dupButton.Enabled = false;
        string folder = Folder;

        var progress = new Progress<string>(text => StatusChanged?.Invoke(text));
        var groups = await Task.Run(() => HashDuplicates(folder, progress));

        busy = false;
        sortButton.Enabled = true;
        dupButton.Enabled = true;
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
        list.Columns.Add("Размер", 90, HorizontalAlignment.Right);
        list.Columns.Add("Дата изменения", 120);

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

        deleteButton.Visible = true;
        backButton.Visible = true;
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
