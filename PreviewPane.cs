using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Finza;

// Предпросмотр выбранного файла справа
class PreviewPane : Panel
{
    static readonly string[] ImageExts = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".ico" };
    static readonly string[] TextExts =
    {
        ".txt", ".md", ".log", ".json", ".xml", ".csv", ".ini", ".cfg", ".conf", ".yaml", ".yml", ".toml",
        ".cs", ".py", ".js", ".ts", ".tsx", ".jsx", ".html", ".htm", ".css", ".scss", ".sql", ".bat", ".cmd",
        ".ps1", ".sh", ".c", ".cpp", ".h", ".hpp", ".java", ".kt", ".go", ".rs", ".php", ".rb", ".lua",
        ".gitignore", ".env.example", ".csproj", ".sln", ".props", ".reg", ".srt", ".nfo"
    };

    readonly Label nameLabel = new Label { Dock = DockStyle.Top, Height = Theme.S(26), Font = Theme.Bold, ForeColor = Theme.Text, AutoEllipsis = true, BackColor = Theme.Background, UseMnemonic = false };
    readonly Label infoLabel = new Label { Dock = DockStyle.Top, Height = Theme.S(40), Font = Theme.Small, ForeColor = Theme.Muted, AutoEllipsis = true, BackColor = Theme.Background };
    readonly Panel view = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    readonly Panel host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
    readonly ImageView picture = new ImageView { Dock = DockStyle.Fill };
    readonly TextBox text = new TextBox
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        ScrollBars = ScrollBars.Vertical,
        Font = Theme.Mono,
        BackColor = Theme.Field,
        ForeColor = Theme.Text,
        WordWrap = true
    };
    readonly RoundPanel textCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.Field, BorderColor = Theme.Border,
        ForeColor = Theme.Text, Radius = Theme.Radius, Padding = new Padding(Theme.S(12), Theme.S(10), 1, Theme.S(10)) };
    readonly EmptyView message = new EmptyView();
    readonly Toolbar buttons = new Toolbar { Dock = DockStyle.Bottom, Padding = new Padding(0, Theme.RowGap, 0, 0) };
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 180 };

    ShellPreview.IPreviewHandler handler;
    string pending;
    string current;
    int version;

    public PreviewPane()
    {
        BackColor = Theme.Background;
        Padding = new Padding(Theme.S(4), Theme.S(4), 0, Theme.S(12));
        Width = Theme.S(340);

        view.Controls.Add(host);
        view.Controls.Add(picture);
        textCard.Controls.Add(new ScrollHost(text));
        view.Controls.Add(textCard);
        view.Controls.Add(message);
        var gap = new Panel { Dock = DockStyle.Top, Height = Theme.S(4), BackColor = Theme.Background };

        var open = Theme.MakeButton("Открыть", true);
        var reveal = Theme.MakeButton("Показать в папке");
        open.Click += (s, e) => { if (current != null) ShellUtil.Open(current); };
        reveal.Click += (s, e) => { if (current != null) ShellUtil.ShowInExplorer(current); };
        buttons.AddLeft(open).AddLeft(reveal);

        Controls.Add(view);
        Controls.Add(gap);
        Controls.Add(infoLabel);
        Controls.Add(nameLabel);
        Controls.Add(buttons);

        host.Resize += (s, e) => ResizeHandler();
        timer.Tick += (s, e) =>
        {
            timer.Stop();
            // Уже показан — не перезагружать
            if (pending != current || pending == null)
                Load(pending);
        };
        Load(null);
    }

    // Выбор меняется часто — грузим с задержкой
    public void ShowFile(string path)
    {
        pending = path;
        timer.Stop();
        timer.Start();
    }

    void Show(Control which)
    {
        foreach (Control c in view.Controls)
            c.Visible = c == which;
    }

    void ShowMessage(string textMessage, string glyph = null)
    {
        message.Glyph = glyph;
        message.Text = textMessage;
        message.Invalidate();
        Show(message);
    }

    async void Load(string path)
    {
        int myVersion = ++version;
        UnloadHandler();
        picture.SetImage(null);
        text.Text = "";
        current = path;

        bool exists = path != null && (File.Exists(path) || Directory.Exists(path));
        nameLabel.Visible = infoLabel.Visible = buttons.Visible = exists;
        if (path == null)
        {
            ShowMessage("");
            return;
        }
        if (!exists)
        {
            ShowMessage("Файл не найден.\r\nВозможно, его переместили или удалили.", Theme.GlyphWarning);
            return;
        }

        bool isDir = Directory.Exists(path);
        nameLabel.Text = Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } n ? n : path;
        if (isDir)
        {
            var info = new DirectoryInfo(path);
            int count = 0;
            try { count = info.EnumerateFileSystemInfos().Count(); } catch { }
            infoLabel.Text = $"Папка, {count} объектов\r\nИзменена {ShellUtil.FormatDate(info.LastWriteTime)}";
        }
        else
        {
            var info = new FileInfo(path);
            infoLabel.Text = $"{ShellIcons.GetTypeName(info.Name, false)}, {ShellUtil.FormatSize(info.Length)}\r\nИзменён {ShellUtil.FormatDate(info.LastWriteTime)}";
        }

        string ext = Path.GetExtension(path).ToLowerInvariant();
        ShowMessage("");

        // Картинки — сами, в хорошем качестве
        if (!isDir && ImageExts.Contains(ext))
        {
            var image = await Task.Run(() => LoadImage(path));
            if (myVersion != version)
            {
                image?.Dispose();
                return;
            }
            if (image != null)
            {
                picture.SetImage(image);
                Show(picture);
                return;
            }
        }

        // Текст и код
        if (!isDir && (TextExts.Contains(ext) || LooksLikeText(path)))
        {
            string content = await Task.Run(() => ReadText(path));
            if (myVersion != version)
                return;
            if (content != null)
            {
                text.Text = content;
                Show(textCard);
                return;
            }
        }

        // Обработчик Windows: PDF, Office, видео...
        if (!isDir)
        {
            Show(host);
            handler = ShellPreview.Open(path, host);
            if (handler != null)
                return;
        }

        // Word без Office-превью — хотя бы текст
        if (ext == ".docx")
        {
            Show(message);
            string content = await Task.Run(() => DocxText(path));
            if (myVersion != version)
                return;
            if (!string.IsNullOrWhiteSpace(content))
            {
                text.Text = content;
                Show(textCard);
                return;
            }
        }

        // Хотя бы миниатюра
        var thumb = await StaTask(() => Thumbnails.FromShell(path, 512));
        if (myVersion != version)
        {
            thumb?.Dispose();
            return;
        }
        if (thumb != null)
        {
            picture.SetImage(thumb);
            Show(picture);
        }
        else
            ShowMessage("Для этого типа файлов\r\nпредпросмотра нет", Theme.GlyphPreview);
    }

    void ResizeHandler()
    {
        if (handler == null)
            return;
        try
        {
            var rect = new ShellPreview.RECT { Right = host.ClientSize.Width, Bottom = host.ClientSize.Height };
            handler.SetRect(ref rect);
        }
        catch
        {
        }
    }

    void UnloadHandler()
    {
        if (handler == null)
            return;
        try { handler.Unload(); } catch { }
        try { Marshal.FinalReleaseComObject(handler); } catch { }
        handler = null;
    }

    protected override void Dispose(bool disposing)
    {
        UnloadHandler();
        base.Dispose(disposing);
    }

    // Большие фото уменьшаем — экономим память
    public static Image LoadImage(string path, int max = 1400)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var source = Image.FromStream(stream);
            // Поворот по EXIF
            if (source.PropertyIdList.Contains(0x0112))
            {
                int orientation = source.GetPropertyItem(0x0112).Value[0];
                var flip = orientation switch
                {
                    3 => RotateFlipType.Rotate180FlipNone,
                    6 => RotateFlipType.Rotate90FlipNone,
                    8 => RotateFlipType.Rotate270FlipNone,
                    _ => RotateFlipType.RotateNoneFlipNone
                };
                source.RotateFlip(flip);
            }
            float scale = Math.Min(1f, (float)max / Math.Max(source.Width, source.Height));
            var result = new Bitmap(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale)));
            using var g = Graphics.FromImage(result);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(source, 0, 0, result.Width, result.Height);
            return result;
        }
        catch
        {
            return null;
        }
    }

    // Нет нулевых байтов — значит текст
    static bool LooksLikeText(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Length == 0 || info.Length > 2 * 1024 * 1024)
                return false;
            var buffer = new byte[Math.Min(4096, (int)info.Length)];
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            int read = stream.Read(buffer, 0, buffer.Length);
            for (int i = 0; i < read; i++)
            {
                if (buffer[i] == 0)
                    return false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    static string ReadText(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buffer = new byte[64 * 1024];
            int read = stream.Read(buffer, 0, buffer.Length);
            string content = Encoding.UTF8.GetString(buffer, 0, read);
            // Не UTF-8 — пробуем Windows-1251
            if (content.Contains('�'))
                content = Encoding.GetEncoding(1251).GetString(buffer, 0, read);
            content = content.Replace("\r\n", "\n").Replace("\n", "\r\n");
            if (stream.Length > read)
                content += "\r\n\r\n… показано начало файла";
            return content;
        }
        catch
        {
            return null;
        }
    }

    // Текст из word/document.xml
    static string DocxText(string path)
    {
        try
        {
            using var zip = System.IO.Compression.ZipFile.OpenRead(path);
            var entry = zip.GetEntry("word/document.xml");
            if (entry == null)
                return null;
            using var reader = new StreamReader(entry.Open());
            var xml = System.Xml.Linq.XDocument.Load(reader);
            System.Xml.Linq.XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var result = new StringBuilder();
            foreach (var paragraph in xml.Descendants(w + "p"))
            {
                foreach (var t in paragraph.Descendants(w + "t"))
                    result.Append(t.Value);
                result.AppendLine();
                if (result.Length > 64 * 1024)
                    break;
            }
            return result.ToString();
        }
        catch
        {
            return null;
        }
    }

    // Shell-миниатюры требуют STA
    public static Task<T> StaTask<T>(Func<T> work)
    {
        var source = new TaskCompletionSource<T>();
        var thread = new Thread(() =>
        {
            try { source.SetResult(work()); }
            catch (Exception ex) { source.SetException(ex); }
        });
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return source.Task;
    }
}

// Картинка: вписана, колесо — масштаб, двойной щелчок — 100%
class ImageView : Control
{
    Image image;
    float zoom;          // 0 — вписать
    PointF offset;
    Point dragStart;
    PointF dragOffset;
    bool dragging;

    public ImageView()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Background;
    }

    public void SetImage(Image value)
    {
        image?.Dispose();
        image = value;
        zoom = 0;
        offset = PointF.Empty;
        Cursor = Cursors.Default;
        Invalidate();
    }

    float FitScale => image == null ? 1 : Math.Min(Math.Min((float)Width / image.Width, (float)Height / image.Height), 2f);
    float CurrentScale => zoom > 0 ? zoom : FitScale;

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (image == null)
            return;
        float old = CurrentScale;
        float next = Math.Clamp(old * (e.Delta > 0 ? 1.25f : 0.8f), FitScale, 8f);
        // Точка под курсором остаётся на месте
        var center = new PointF(Width / 2f + offset.X, Height / 2f + offset.Y);
        offset.X += (e.X - center.X) * (1 - next / old);
        offset.Y += (e.Y - center.Y) * (1 - next / old);
        SetZoom(next <= FitScale + 0.001f ? 0 : next);
    }

    protected override void OnDoubleClick(EventArgs e)
    {
        base.OnDoubleClick(e);
        offset = PointF.Empty;
        SetZoom(zoom > 0 ? 0 : 1);
    }

    void SetZoom(float value)
    {
        zoom = value;
        if (zoom == 0)
            offset = PointF.Empty;
        Cursor = zoom > 0 ? Cursors.SizeAll : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (zoom <= 0 || e.Button != MouseButtons.Left)
            return;
        dragging = true;
        dragStart = e.Location;
        dragOffset = offset;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!dragging)
            return;
        offset = new PointF(dragOffset.X + e.X - dragStart.X, dragOffset.Y + e.Y - dragStart.Y);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        dragging = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (image == null)
            return;
        float scale = CurrentScale;
        int w = (int)(image.Width * scale);
        int h = (int)(image.Height * scale);
        var rect = new Rectangle((int)((Width - w) / 2f + offset.X), (int)((Height - h) / 2f + offset.Y), w, h);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        g.DrawImage(image, rect);
        if (zoom > 0)
        {
            // Масштаб в углу
            string label = $"{scale:P0}";
            var size = TextRenderer.MeasureText(label, Theme.Small);
            var r = new Rectangle(Width - size.Width - Theme.S(14), Height - size.Height - Theme.S(10), size.Width + Theme.S(8), size.Height + Theme.S(4));
            using var brush = new SolidBrush(Color.FromArgb(200, Theme.Surface));
            g.FillRectangle(brush, r);
            TextRenderer.DrawText(g, label, Theme.Small, r, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

// Системные обработчики предпросмотра (как в Проводнике)
static class ShellPreview
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [ComImport, Guid("8895b1c6-b41f-4c1c-a562-0d564250836f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPreviewHandler
    {
        void SetWindow(IntPtr hwnd, ref RECT rect);
        void SetRect(ref RECT rect);
        void DoPreview();
        void Unload();
        void SetFocus();
        void QueryFocus(out IntPtr hwnd);
        [PreserveSig]
        int TranslateAccelerator(IntPtr msg);
    }

    [ComImport, Guid("b7d14566-0509-4cce-a71f-0a554233bd9b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IInitializeWithFile
    {
        void Initialize([MarshalAs(UnmanagedType.LPWStr)] string path, uint mode);
    }

    [ComImport, Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IInitializeWithStream
    {
        void Initialize(IStream stream, uint mode);
    }

    [ComImport, Guid("7f73be3f-fb79-493c-a6c7-7ee14e245841"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IInitializeWithItem
    {
        void Initialize([MarshalAs(UnmanagedType.Interface)] object item, uint mode);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr bindContext,
        [MarshalAs(UnmanagedType.LPStruct)] Guid riid, [MarshalAs(UnmanagedType.Interface)] out object item);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int AssocQueryString(uint flags, int str, string assoc, string extra, StringBuilder result, ref uint length);

    [DllImport("ole32.dll")]
    static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid,
        [MarshalAs(UnmanagedType.IUnknown)] out object result);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateStreamOnFileEx(string file, uint mode, uint attributes, bool create, IntPtr template, out IStream stream);

    const int ASSOCSTR_SHELLEXTENSION = 16;
    const uint CLSCTX_INPROC_SERVER = 1;
    const uint CLSCTX_LOCAL_SERVER = 4;
    const uint STGM_READ_SHARED = 0x40; // READ | SHARE_DENY_NONE
    static readonly Guid IUnknown = new Guid("00000000-0000-0000-C000-000000000046");

    public static IPreviewHandler Open(string path, Control host)
    {
        string ext = Path.GetExtension(path);
        if (ext.Length == 0)
            return null;

        var buffer = new StringBuilder(64);
        uint length = 64;
        if (AssocQueryString(0, ASSOCSTR_SHELLEXTENSION, ext, "{8895b1c6-b41f-4c1c-a562-0d564250836f}", buffer, ref length) != 0)
            return null;
        if (!Guid.TryParse(buffer.ToString(), out var clsid))
            return null;

        // Как Проводник: в отдельном процессе, иначе внутри
        foreach (uint context in new[] { CLSCTX_LOCAL_SERVER, CLSCTX_INPROC_SERVER })
        {
            var iid = IUnknown;
            if (CoCreateInstance(ref clsid, IntPtr.Zero, context, ref iid, out object obj) != 0)
                continue;
            if (!Initialize(obj, path))
            {
                try { Marshal.FinalReleaseComObject(obj); } catch { }
                continue;
            }
            try
            {
                var handler = (IPreviewHandler)obj;
                var rect = new RECT { Right = host.ClientSize.Width, Bottom = host.ClientSize.Height };
                handler.SetWindow(host.Handle, ref rect);
                handler.DoPreview();
                return handler;
            }
            catch
            {
                try { Marshal.FinalReleaseComObject(obj); } catch { }
            }
        }
        return null;
    }

    // Обработчики принимают файл по-разному
    static bool Initialize(object obj, string path)
    {
        try
        {
            if (obj is IInitializeWithStream withStream
                && SHCreateStreamOnFileEx(path, STGM_READ_SHARED, 0, false, IntPtr.Zero, out var stream) == 0)
            {
                withStream.Initialize(stream, 0);
                return true;
            }
        }
        catch
        {
        }
        try
        {
            if (obj is IInitializeWithItem withItem)
            {
                SHCreateItemFromParsingName(path, IntPtr.Zero, new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), out object item);
                withItem.Initialize(item, 0);
                return true;
            }
        }
        catch
        {
        }
        try
        {
            if (obj is IInitializeWithFile withFile)
            {
                withFile.Initialize(path, 0);
                return true;
            }
        }
        catch
        {
        }
        return false;
    }
}
