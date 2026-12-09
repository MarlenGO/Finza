using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Finza;

class PhotoRow
{
    public string Path;
    public string Name;
    public long Size;
    public long Mtime;
    public int Width;
    public int Height;
    public long? Taken;   // дата съёмки из EXIF

    public long SortDate => Taken ?? Mtime;
}

// Все изображения сеткой с превью
class PhotosPanel : UserControl
{
    public event Action<string> StatusChanged;


    static readonly string[] AllExtensions = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".heic", ".webp" };
    static readonly string[] PhotoExtensions = { ".jpg", ".jpeg", ".png", ".heic", ".webp" };

    // Где лежат не личные картинки
    static readonly string[] SystemPaths =
    {
        "\\windows\\", "\\program files", "\\programdata\\", "\\appdata\\", "\\$recycle.bin\\",
        "steamapps", "steamlibrary", "\\steam\\", "epic games", "\\games\\", "node_modules", "\\.",
        "site-packages", "\\python", "\\cache", "\\temp\\", "\\obj\\", "\\bin\\", "\\icons\\", "\\icon\\",
        "\\assets\\", "\\resources\\", "\\drivers\\", "\\library\\", "\\vendor\\", "\\packages\\",
        "\\sdk\\", "\\lib\\", "\\textures\\", "\\sprites\\", "\\all users\\", "\\Все пользователи\\","\\device stage\\", "\\default\\",
        // папки веб- и код-проектов
        "\\public\\", "\\dist\\", "\\build\\", "\\src\\", "\\static\\", "\\img\\", "\\tmp\\", "\\samples\\"
    };
    static readonly string[] ProjectMarkers =
    {
        "package.json", ".git", "pyproject.toml", "requirements.txt", "cargo.toml", "go.mod", "pubspec.yaml",
        "cmakelists.txt", "pom.xml", "build.gradle", "composer.json", ".gitignore", "makefile", ".idea", ".vscode",
        ".venv", "venv", "claude.md", "unity.exe", "project.godot"
    };
    const int ThumbSize = 150;

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.LargeIcon,
        VirtualMode = true,
        OwnerDraw = true,
        HideSelection = false,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        ShowItemToolTips = true
    };
    readonly Label emptyLabel = new Label
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = Theme.Large,
        ForeColor = Theme.Muted,
        BackColor = Theme.Surface,
        Visible = false
    };
    readonly Segmented mineSwitch = new Segmented("Мои фото", "Все картинки");
    readonly Segmented periodSwitch = new Segmented("Всё время", "30 дней", "Этот год", "Прошлый год");

    List<PhotoRow> rows = new();
    int period;     // 0 всё, 1 месяц, 2 этот год, 3 прошлый год
    int loadVersion;
    bool loadedOnce;

    // Превью: память + очередь на фоновый поток
    readonly Dictionary<string, Image> thumbs = new();
    readonly HashSet<string> noThumb = new();
    readonly Stack<(string Path, long Mtime, int Version)> thumbQueue = new();
    readonly HashSet<string> queued = new();
    readonly AutoResetEvent thumbSignal = new AutoResetEvent(false);

    public PhotosPanel()
    {
        BackColor = Theme.Background;
        var header = Theme.MakeHeader("Фото", "Ваши фото и скриншоты со всех дисков. Картинки программ и проектов — в «Все картинки».");

        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Background, WrapContents = false };
        mineSwitch.Margin = new Padding(0, 0, 20, 0);
        filters.Controls.Add(mineSwitch);
        filters.Controls.Add(periodSwitch);

        // Размер ячейки задаёт ImageList
        list.LargeImageList = new ImageList { ImageSize = new Size(ThumbSize, ThumbSize) };
        // Плотная сетка, как в «Фото» на iPhone
        list.HandleCreated += (s, e) => SendMessage(list.Handle, 0x1000 + 53, IntPtr.Zero, (IntPtr)((ThumbSize + 4) | ((ThumbSize + 4) << 16)));
        var card = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(12) };
        card.Controls.Add(list);
        card.Controls.Add(emptyLabel);

        Controls.Add(card);
        Controls.Add(filters);
        Controls.Add(header);

        mineSwitch.Changed += i => LoadPhotos();
        periodSwitch.Changed += i =>
        {
            period = i;
            LoadPhotos();
        };
        list.RetrieveVirtualItem += (s, e) =>
        {
            var row = rows[e.ItemIndex];
            e.Item = new ListViewItem(row.Name) { ToolTipText = row.Name + "\r\n" + Db.FromDb(row.SortDate).ToString("d MMMM yyyy, HH:mm") };
        };
        list.DrawItem += DrawPhoto;
        list.SelectedIndexChanged += (s, e) => list.Invalidate();
        list.VirtualItemsSelectionRangeChanged += (s, e) => list.Invalidate();
        list.DoubleClick += (s, e) =>
        {
            var row = Selected();
            if (row != null)
                ShellUtil.Open(row.Path);
        };

        var menu = new ContextMenuStrip { Font = Theme.Base };
        menu.Items.Add("Открыть", null, (s, e) => { var r = Selected(); if (r != null) ShellUtil.Open(r.Path); });
        menu.Items.Add("Показать в папке", null, (s, e) => { var r = Selected(); if (r != null) ShellUtil.ShowInExplorer(r.Path); });
        menu.Items.Add("Копировать путь", null, (s, e) => { var r = Selected(); if (r != null) Clipboard.SetText(r.Path); });
        menu.Opening += (s, e) => e.Cancel = Selected() == null;
        list.ContextMenuStrip = menu;

        // Shell-превью требуют STA
        var worker = new Thread(ThumbLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    PhotoRow Selected()
    {
        if (list.SelectedIndices.Count == 0)
            return null;
        return rows[list.SelectedIndices[0]];
    }

    public void Activate()
    {
        if (!loadedOnce)
            LoadPhotos();
        else
            StatusChanged?.Invoke("Фото: " + rows.Count);
    }

    public void ClearMemory()
    {
        lock (thumbs)
        {
            foreach (var image in thumbs.Values)
                image.Dispose();
            thumbs.Clear();
        }
        lock (thumbQueue)
            queued.Clear();
    }

    async void LoadPhotos()
    {
        loadedOnce = true;
        int version = ++loadVersion;
        lock (thumbQueue)
        {
            thumbQueue.Clear();
            queued.Clear();
        }

        bool onlyMine = mineSwitch.SelectedIndex == 0;
        long minSize = onlyMine ? 40 * 1024 : 0;

        // Период
        var now = DateTime.Now;
        DateTime? from = null, to = null;
        if (period == 1)
            from = now.AddDays(-30);
        else if (period == 2)
            from = new DateTime(now.Year, 1, 1);
        else if (period == 3)
        {
            from = new DateTime(now.Year - 1, 1, 1);
            to = new DateTime(now.Year, 1, 1);
        }

        StatusChanged?.Invoke("Ищу фотографии...");
        var result = await Task.Run(() => QueryPhotos(minSize, onlyMine));
        if (version != loadVersion)
            return;
        ShowRows(Filter(result, from, to, onlyMine));

        // EXIF и размеры — фоном, с кэшем в базе
        var progress = new Progress<int>(done =>
        {
            if (version == loadVersion)
                StatusChanged?.Invoke($"Читаю даты съёмки: {done} из {result.Count}");
        });
        bool finished = await Task.Run(() => FillMeta(result, () => version != loadVersion, progress));
        if (!finished || version != loadVersion)
            return;

        var filtered = Filter(result, from, to, onlyMine);
        ShowRows(filtered);
        StatusChanged?.Invoke("Фото: " + filtered.Count + " — по дате съёмки, новые сверху");
    }

    // Период по дате съёмки, мелкие картинки — прочь
    static List<PhotoRow> Filter(List<PhotoRow> all, DateTime? from, DateTime? to, bool onlyMine)
    {
        long fromTicks = from.HasValue ? Db.ToDb(from.Value) : long.MinValue;
        long toTicks = to.HasValue ? Db.ToDb(to.Value) : long.MaxValue;
        return all
            .Where(r => r.SortDate >= fromTicks && r.SortDate < toTicks)
            .Where(r => !onlyMine || r.Width <= 0 || Math.Min(r.Width, r.Height) >= 300)
            .OrderByDescending(r => r.SortDate)
            .ToList();
    }

    void ShowRows(List<PhotoRow> result)
    {
        rows = result;
        list.SelectedIndices.Clear();
        list.VirtualListSize = rows.Count;
        list.Invalidate();
        list.Visible = rows.Count > 0;
        emptyLabel.Visible = rows.Count == 0;
        emptyLabel.Text = "Фотографий не найдено\r\nПопробуйте другой период или переключитесь на «Все картинки»";
    }


    // Период фильтруется потом — по дате съёмки
    static List<PhotoRow> QueryPhotos(long minSize, bool onlyMine)
    {
        var result = new List<PhotoRow>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        var extensions = onlyMine ? PhotoExtensions : AllExtensions;
        string exts = string.Join(",", extensions.Select(e => "'" + e + "'"));
        string skip = "";
        if (onlyMine)
        {
            foreach (string part in SystemPaths)
                skip += " AND lower(f.path) NOT LIKE '%" + part + "%'";
        }
        cmd.CommandText = $@"SELECT f.path, f.name, f.size, f.mtime, m.width, m.height, m.taken, m.mtime
                             FROM files f LEFT JOIN photo_meta m ON m.path = f.path
                             WHERE f.ext IN ({exts}) AND f.is_dir = 0 AND f.size >= $min {skip}
                             ORDER BY f.mtime DESC";
        cmd.Parameters.AddWithValue("$min", minSize);

        var projects = onlyMine ? ProjectFolders(conn) : new HashSet<string>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (onlyMine && InProject(reader.GetString(0), projects))
                continue;
            var row = new PhotoRow
            {
                Path = reader.GetString(0),
                Name = reader.GetString(1),
                Size = reader.GetInt64(2),
                Mtime = reader.GetInt64(3),
                Width = -1
            };
            // Мета актуальна, если файл не менялся
            if (!reader.IsDBNull(4) && reader.GetInt64(7) == row.Mtime)
            {
                row.Width = reader.GetInt32(4);
                row.Height = reader.GetInt32(5);
                row.Taken = reader.IsDBNull(6) ? null : reader.GetInt64(6);
            }
            result.Add(row);
        }
        return result;
    }

    // Папки с package.json, .git, .csproj... — это проекты, не фото
    static HashSet<string> ProjectFolders(Microsoft.Data.Sqlite.SqliteConnection conn)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var cmd = conn.CreateCommand();
        string names = string.Join(",", ProjectMarkers.Select(m => "'" + m + "'"));
        cmd.CommandText = $@"SELECT path FROM files
                             WHERE name IN ({names}) OR ext IN ('.csproj', '.sln', '.vcxproj', '.uproject', '.xcodeproj', '.iml')";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string dir = Path.GetDirectoryName(reader.GetString(0));
            if (dir != null && dir.Length > 3)
                result.Add(dir);
        }
        // Случайный .gitignore на Рабочем столе не прячет всё
        foreach (var folder in new[] { Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.DesktopDirectory,
                     Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures })
            result.Remove(Environment.GetFolderPath(folder));
        result.Remove(ShellIcons.DownloadsFolder());
        return result;
    }

    static bool InProject(string path, HashSet<string> projects)
    {
        string dir = Path.GetDirectoryName(path);
        while (dir != null && dir.Length > 3)
        {
            if (projects.Contains(dir))
                return true;
            dir = Path.GetDirectoryName(dir);
        }
        return false;
    }

    static bool FillMeta(List<PhotoRow> photos, Func<bool> cancelled, IProgress<int> progress)
    {
        using var conn = Db.Open();
        var tx = conn.BeginTransaction();
        int done = 0;
        foreach (var row in photos)
        {
            if (cancelled())
            {
                tx.Commit();
                return false;
            }
            done++;
            if (row.Width >= 0)
                continue;

            ReadMeta(row);
            Db.Exec(conn, @"INSERT INTO photo_meta(path, mtime, width, height, taken) VALUES ($p, $m, $w, $h, $t)
                            ON CONFLICT(path) DO UPDATE SET mtime = $m, width = $w, height = $h, taken = $t",
                ("$p", row.Path), ("$m", row.Mtime), ("$w", row.Width), ("$h", row.Height), ("$t", row.Taken));

            if (done % 200 == 0)
            {
                tx.Commit();
                tx = conn.BeginTransaction();
                progress.Report(done);
            }
        }
        tx.Commit();
        return true;
    }

    // Только заголовок, без декодирования пикселей
    static void ReadMeta(PhotoRow row)
    {
        row.Width = 0;
        row.Height = 0;
        try
        {
            using var stream = new FileStream(row.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var image = Image.FromStream(stream, false, false);
            row.Width = image.Width;
            row.Height = image.Height;
            if (image.PropertyIdList.Contains(0x9003)) // DateTimeOriginal
            {
                string text = Encoding.ASCII.GetString(image.GetPropertyItem(0x9003).Value).TrimEnd('\0');
                if (DateTime.TryParseExact(text, "yyyy:MM:dd HH:mm:ss", null, System.Globalization.DateTimeStyles.None, out var taken))
                    row.Taken = Db.ToDb(taken);
            }
        }
        catch
        {
            // формат не читается GDI+ (heic, webp)
        }
    }


    void DrawPhoto(object sender, DrawListViewItemEventArgs e)
    {
        if (e.ItemIndex >= rows.Count)
            return;
        var g = e.Graphics;
        var row = rows[e.ItemIndex];
        var bounds = e.Bounds;
        bool selected = list.SelectedIndices.Contains(e.ItemIndex);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;

        using (var back = new SolidBrush(Theme.Surface))
            g.FillRectangle(back, bounds);

        var tile = new Rectangle(bounds.X + (bounds.Width - ThumbSize) / 2, bounds.Y + (bounds.Height - ThumbSize) / 2, ThumbSize, ThumbSize);

        Image image;
        bool failed;
        lock (thumbs)
        {
            thumbs.TryGetValue(row.Path, out image);
            failed = noThumb.Contains(row.Path);
        }

        using var path = Theme.RoundRect(tile, 6);
        if (image != null)
        {
            // Квадрат с обрезкой по краям
            float scale = Math.Max((float)ThumbSize / image.Width, (float)ThumbSize / image.Height);
            int w = (int)(image.Width * scale);
            int h = (int)(image.Height * scale);
            g.SetClip(path);
            g.DrawImage(image, tile.X + (ThumbSize - w) / 2, tile.Y + (ThumbSize - h) / 2, w, h);
            g.ResetClip();
        }
        else
        {
            using var placeholder = new SolidBrush(Theme.FieldOnCard);
            g.FillPath(placeholder, path);
            if (!failed)
                RequestThumb(row);
        }

        if (selected)
        {
            // Светлая вуаль и синяя галочка
            using (var veil = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
                g.FillPath(veil, path);
            var circle = new Rectangle(tile.Right - 30, tile.Bottom - 30, 24, 24);
            using (var ring = new SolidBrush(Color.White))
                g.FillEllipse(ring, circle.X - 2, circle.Y - 2, circle.Width + 4, circle.Height + 4);
            Theme.DrawCheck(g, circle, true, false);
        }
    }

    // Только для видимых — DrawItem вызывается лишь для них
    void RequestThumb(PhotoRow row)
    {
        lock (thumbQueue)
        {
            if (!queued.Add(row.Path))
                return;
            thumbQueue.Push((row.Path, row.Mtime, loadVersion));
        }
        thumbSignal.Set();
    }

    void ThumbLoop()
    {
        while (true)
        {
            thumbSignal.WaitOne();
            while (true)
            {
                (string Path, long Mtime, int Version) job;
                lock (thumbQueue)
                {
                    if (thumbQueue.Count == 0)
                        break;
                    job = thumbQueue.Pop();
                }
                if (job.Version != loadVersion)
                    continue;

                var image = Thumbnails.Get(job.Path, job.Mtime, ThumbSize);
                lock (thumbs)
                {
                    if (image == null)
                        noThumb.Add(job.Path);
                    else
                    {
                        // Держим в памяти немного, остальное соберёт GC
                        if (thumbs.Count > 600)
                        {
                            thumbs.Clear();
                            lock (thumbQueue)
                                queued.Clear();
                        }
                        thumbs[job.Path] = image;
                    }
                }
                if (IsHandleCreated && Visible)
                    BeginInvoke(() => list.Invalidate());
            }
        }
    }
}

// Миниатюры: shell + кэш на диске
static class Thumbnails
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(NativeSize size, int flags, out IntPtr bitmap);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativeSize
    {
        public int Width;
        public int Height;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr bindContext,
        [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IShellItemImageFactory factory);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr handle);

    const int SIIGBF_THUMBNAILONLY = 0x8;

    public static Image Get(string path, long mtime, int size)
    {
        string cacheFile = CachePath(path, mtime);
        try
        {
            if (File.Exists(cacheFile))
            {
                // Копия в память, файл не держим
                using var stream = new FileStream(cacheFile, FileMode.Open, FileAccess.Read);
                using var cached = Image.FromStream(stream);
                return new Bitmap(cached);
            }

            var image = FromShell(path, size);
            if (image != null)
                image.Save(cacheFile, ImageFormat.Jpeg);
            return image;
        }
        catch
        {
            return null;
        }
    }

    public static Image FromShell(string path, int size, bool thumbnailOnly = true)
    {
        IShellItemImageFactory factory = null;
        try
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out factory);
            if (factory.GetImage(new NativeSize { Width = size, Height = size }, thumbnailOnly ? SIIGBF_THUMBNAILONLY : 0, out IntPtr hbitmap) != 0)
                return null;
            var image = Image.FromHbitmap(hbitmap);
            DeleteObject(hbitmap);
            return image;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (factory != null)
                Marshal.ReleaseComObject(factory);
        }
    }

    static string CachePath(string path, long mtime)
    {
        byte[] hash = SHA1.HashData(Encoding.UTF8.GetBytes(path.ToLowerInvariant() + "|" + mtime));
        return Path.Combine(Db.ThumbDir, Convert.ToHexString(hash) + ".jpg");
    }
}
