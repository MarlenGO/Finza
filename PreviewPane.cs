using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Finza;

// Предпросмотр выбранного файла справа
class PreviewPane : RoundPanel
{
    static readonly string[] ImageExts = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".ico" };
    static readonly string[] TextExts =
    {
        ".txt", ".md", ".log", ".json", ".xml", ".csv", ".ini", ".cfg", ".conf", ".yaml", ".yml", ".toml",
        ".cs", ".py", ".js", ".ts", ".tsx", ".jsx", ".html", ".htm", ".css", ".scss", ".sql", ".bat", ".cmd",
        ".ps1", ".sh", ".c", ".cpp", ".h", ".hpp", ".java", ".kt", ".go", ".rs", ".php", ".rb", ".lua",
        ".gitignore", ".env.example", ".csproj", ".sln", ".props", ".reg", ".srt", ".nfo"
    };

    readonly Label nameLabel = new Label { Dock = DockStyle.Top, Height = 28, Font = Theme.Headline, ForeColor = Theme.Text, AutoEllipsis = true, BackColor = Theme.Surface };
    readonly Label infoLabel = new Label { Dock = DockStyle.Top, Height = 44, Font = Theme.Small, ForeColor = Theme.Muted, AutoEllipsis = true, BackColor = Theme.Surface };
    readonly Panel view = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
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
        BackColor = Theme.FieldOnCard,
        ForeColor = Theme.Text,
        WordWrap = true
    };
    readonly RoundPanel textCard = new RoundPanel { Dock = DockStyle.Fill, BackColor = Theme.FieldOnCard,
        ForeColor = Theme.Text, Radius = 10, Padding = new Padding(12, 10, 2, 10) };
    readonly Label message = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted, Font = Theme.Base, BackColor = Theme.Surface };
    readonly FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, BackColor = Theme.Surface, Padding = new Padding(0, 14, 0, 0), WrapContents = false };
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 180 };

    ShellPreview.IPreviewHandler handler;
    string pending;
    string current;
    int version;

    public PreviewPane()
    {
        BackColor = Theme.Surface;
        Padding = new Padding(16, 14, 16, 12);
        Width = 340;

        view.Controls.Add(host);
        view.Controls.Add(picture);
        textCard.Controls.Add(new ScrollHost(text));
        view.Controls.Add(textCard);
        view.Controls.Add(message);
        var gap = new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Theme.Surface };

        var open = Theme.MakeButton("Открыть", true);
        var reveal = Theme.MakeButton("Показать в папке");
        open.Click += (s, e) => { if (current != null) ShellUtil.Open(current); };
        reveal.Click += (s, e) => { if (current != null) ShellUtil.ShowInExplorer(current); };
        buttons.Controls.Add(open);
        buttons.Controls.Add(reveal);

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

    void ShowMessage(string textMessage)
    {
        message.Text = textMessage;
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
            ShowMessage("Файл не найден.\r\nВозможно, его переместили или удалили.");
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
            ShowMessage("Для этого типа файлов\r\nпредпросмотра нет");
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

// Картинка по центру, вписанная
class ImageView : Control
{
    Image image;

    public ImageView()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Surface;
    }

    public void SetImage(Image value)
    {
        image?.Dispose();
        image = value;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (image == null)
            return;
        float scale = Math.Min((float)Width / image.Width, (float)Height / image.Height);
        scale = Math.Min(scale, 2f);
        int w = (int)(image.Width * scale);
        int h = (int)(image.Height * scale);
        var rect = new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Theme.RoundRect(rect, 10);
        g.SetClip(path);
        g.DrawImage(image, rect);
        g.ResetClip();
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
