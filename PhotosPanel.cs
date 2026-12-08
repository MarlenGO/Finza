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

    static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".heic", ".webp" };
    const int ThumbSize = 128;

    readonly ListView list = new ListView
    {
        Dock = DockStyle.Fill,
        View = View.LargeIcon,
        VirtualMode = true,
        OwnerDraw = true,
        HideSelection = false,
        BorderStyle = BorderStyle.None
    };
    readonly DateTimePicker fromDate = new DateTimePicker { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, Width = 120 };
    readonly DateTimePicker toDate = new DateTimePicker { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, Width = 120 };
    readonly NumericUpDown minSizeKb = new NumericUpDown { Maximum = 1000000, Width = 80, Increment = 100 };
    readonly NumericUpDown minSide = new NumericUpDown { Maximum = 20000, Width = 80, Increment = 100 };

    List<PhotoRow> rows = new();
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
        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(4)
        };
        var showButton = new Button { Text = "Показать", AutoSize = true };
        filters.Controls.Add(MakeLabel("Изменён с:"));
        filters.Controls.Add(fromDate);
        filters.Controls.Add(MakeLabel("по:"));
        filters.Controls.Add(toDate);
        filters.Controls.Add(MakeLabel("Мин. размер, КБ:"));
        filters.Controls.Add(minSizeKb);
        filters.Controls.Add(MakeLabel("Мин. сторона, пикс.:"));
        filters.Controls.Add(minSide);
        filters.Controls.Add(showButton);

        // Размер ячейки задаёт ImageList
        list.LargeImageList = new ImageList { ImageSize = new Size(ThumbSize, ThumbSize) };
        Controls.Add(list);
        Controls.Add(filters);

        showButton.Click += (s, e) => LoadPhotos();
        list.RetrieveVirtualItem += (s, e) => e.Item = new ListViewItem(rows[e.ItemIndex].Name);
        list.DrawItem += DrawPhoto;
        list.DoubleClick += (s, e) =>
        {
            var row = Selected();
            if (row != null)
                ShellUtil.Open(row.Path);
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть", null, (s, e) => { var r = Selected(); if (r != null) ShellUtil.Open(r.Path); });
        menu.Items.Add("Показать в проводнике", null, (s, e) => { var r = Selected(); if (r != null) ShellUtil.ShowInExplorer(r.Path); });
        menu.Items.Add("Копировать путь", null, (s, e) => { var r = Selected(); if (r != null) Clipboard.SetText(r.Path); });
        menu.Opening += (s, e) => e.Cancel = Selected() == null;
        list.ContextMenuStrip = menu;

        // Shell-превью требуют STA
        var worker = new Thread(ThumbLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    static Label MakeLabel(string text)
    {
        return new Label { Text = text, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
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
            StatusChanged?.Invoke("Изображений: " + rows.Count);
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

        long minSize = (long)minSizeKb.Value * 1024;
        long? from = fromDate.Checked ? Db.ToDb(fromDate.Value.Date) : null;
        long? to = toDate.Checked ? Db.ToDb(toDate.Value.Date.AddDays(1)) : null;
        int side = (int)minSide.Value;

        StatusChanged?.Invoke("Загрузка списка изображений...");
        var result = await Task.Run(() => QueryPhotos(minSize, from, to));
        if (version != loadVersion)
            return;
        ShowRows(result);
        StatusChanged?.Invoke("Изображений: " + result.Count + ". Чтение EXIF...");

        // EXIF и размеры — фоном, с кэшем в базе
        var progress = new Progress<int>(done =>
        {
            if (version == loadVersion)
                StatusChanged?.Invoke($"Изображений: {result.Count}. Чтение EXIF: {done} из {result.Count}");
        });
        bool finished = await Task.Run(() => FillMeta(result, () => version != loadVersion, progress));
        if (!finished || version != loadVersion)
            return;

        var filtered = result
            .Where(r => side == 0 || r.Width == 0 || Math.Max(r.Width, r.Height) >= side)
            .OrderByDescending(r => r.SortDate)
            .ToList();
        ShowRows(filtered);
        StatusChanged?.Invoke("Изображений: " + filtered.Count + " (по дате съёмки)");
    }

    void ShowRows(List<PhotoRow> result)
    {
        rows = result;
        list.SelectedIndices.Clear();
        list.VirtualListSize = rows.Count;
        list.Invalidate();
    }

    static List<PhotoRow> QueryPhotos(long minSize, long? from, long? to)
    {
        var result = new List<PhotoRow>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        string exts = string.Join(",", Extensions.Select(e => "'" + e + "'"));
        cmd.CommandText = $@"SELECT f.path, f.name, f.size, f.mtime, m.width, m.height, m.taken, m.mtime
                             FROM files f LEFT JOIN photo_meta m ON m.path = f.path
                             WHERE f.ext IN ({exts}) AND f.is_dir = 0 AND f.size >= $min
                               AND f.mtime >= $from AND f.mtime < $to
                             ORDER BY f.mtime DESC";
        cmd.Parameters.AddWithValue("$min", minSize);
        cmd.Parameters.AddWithValue("$from", from ?? 0);
        cmd.Parameters.AddWithValue("$to", to ?? long.MaxValue);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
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
        var row = rows[e.ItemIndex];
        var bounds = e.Bounds;
        bool selected = (e.State & ListViewItemStates.Selected) != 0;

        var thumbRect = new Rectangle(bounds.X + (bounds.Width - ThumbSize) / 2, bounds.Y + 2, ThumbSize, ThumbSize);
        var textRect = new Rectangle(bounds.X, thumbRect.Bottom + 2, bounds.Width, bounds.Bottom - thumbRect.Bottom - 2);

        if (selected)
            e.Graphics.FillRectangle(list.Focused ? SystemBrushes.Highlight : SystemBrushes.Control, bounds);

        Image image;
        bool failed;
        lock (thumbs)
        {
            thumbs.TryGetValue(row.Path, out image);
            failed = noThumb.Contains(row.Path);
        }

        if (image != null)
        {
            // Вписать с сохранением пропорций
            float scale = Math.Min((float)ThumbSize / image.Width, (float)ThumbSize / image.Height);
            int w = (int)(image.Width * scale);
            int h = (int)(image.Height * scale);
            e.Graphics.DrawImage(image, thumbRect.X + (ThumbSize - w) / 2, thumbRect.Y + (ThumbSize - h) / 2, w, h);
        }
        else
        {
            int icon = ShellIcons.GetIndex(row.Name, false);
            if (icon >= 0)
            {
                var size = ShellIcons.Small.ImageSize;
                ShellIcons.Small.Draw(e.Graphics, thumbRect.X + (ThumbSize - size.Width) / 2, thumbRect.Y + (ThumbSize - size.Height) / 2, icon);
            }
            if (!failed)
                RequestThumb(row);
        }

        var textColor = selected && list.Focused ? SystemColors.HighlightText : SystemColors.WindowText;
        TextRenderer.DrawText(e.Graphics, row.Name, list.Font, textRect, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

        if ((e.State & ListViewItemStates.Focused) != 0 && list.Focused)
            ControlPaint.DrawFocusRectangle(e.Graphics, bounds);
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

    static Image FromShell(string path, int size)
    {
        IShellItemImageFactory factory = null;
        try
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out factory);
            if (factory.GetImage(new NativeSize { Width = size, Height = size }, SIIGBF_THUMBNAILONLY, out IntPtr hbitmap) != 0)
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
