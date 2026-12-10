using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Finza;

// Системные иконки и типы через SHGetFileInfo
static class ShellIcons
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, uint size, uint flags);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);

    const uint SHGFI_ICON = 0x100;
    const uint SHGFI_LARGEICON = 0x0;
    const uint SHGFI_SMALLICON = 0x1;
    const uint SHGFI_TYPENAME = 0x400;
    const uint SHGFI_USEFILEATTRIBUTES = 0x10;
    const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;
    const uint FILE_ATTRIBUTE_NORMAL = 0x80;

    public static readonly ImageList Small = new ImageList
    {
        ColorDepth = ColorDepth.Depth32Bit,
        ImageSize = new Size(SystemInformation.SmallIconSize.Width, SystemInformation.SmallIconSize.Height + 20)
    };

    // Иконка по центру высокой ячейки — строки списков выше
    static void AddIcon(Icon icon)
    {
        var size = Small.ImageSize;
        var bitmap = new Bitmap(size.Width, size.Height);
        using (var g = Graphics.FromImage(bitmap))
        using (var small = icon.ToBitmap())
            g.DrawImage(small, 0, (size.Height - SystemInformation.SmallIconSize.Height) / 2,
                SystemInformation.SmallIconSize.Width, SystemInformation.SmallIconSize.Height);
        Small.Images.Add(bitmap);
    }

    static readonly Dictionary<string, int> indexes = new();
    static readonly Dictionary<string, string> typeNames = new();

    static string KeyFor(string name, bool isDir)
    {
        return isDir ? "<dir>" : Path.GetExtension(name).ToLowerInvariant();
    }

    // Иконка по расширению, без чтения файла
    public static int GetIndex(string name, bool isDir)
    {
        string key = KeyFor(name, isDir);
        if (indexes.TryGetValue(key, out int index))
            return index;

        var info = new SHFILEINFO();
        uint attr = isDir ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
        string fake = isDir ? "folder" : "file" + key;
        SHGetFileInfo(fake, attr, ref info, (uint)Marshal.SizeOf(info),
            SHGFI_ICON | SHGFI_SMALLICON | SHGFI_USEFILEATTRIBUTES);

        index = -1;
        if (info.hIcon != IntPtr.Zero)
        {
            using (var icon = Icon.FromHandle(info.hIcon))
                AddIcon(icon);
            DestroyIcon(info.hIcon);
            index = Small.Images.Count - 1;
        }
        indexes[key] = index;
        return index;
    }

    public static string GetTypeName(string name, bool isDir)
    {
        string key = KeyFor(name, isDir);
        if (typeNames.TryGetValue(key, out string type))
            return type;

        var info = new SHFILEINFO();
        uint attr = isDir ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
        string fake = isDir ? "folder" : "file" + key;
        SHGetFileInfo(fake, attr, ref info, (uint)Marshal.SizeOf(info),
            SHGFI_TYPENAME | SHGFI_USEFILEATTRIBUTES);
        type = info.szTypeName ?? "";
        typeNames[key] = type;
        return type;
    }

    // Реальная иконка пути (диски, папки)
    public static int GetPathIndex(string path)
    {
        string key = "path:" + path;
        if (indexes.TryGetValue(key, out int index))
            return index;

        var info = new SHFILEINFO();
        SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), SHGFI_ICON | SHGFI_SMALLICON);
        index = -1;
        if (info.hIcon != IntPtr.Zero)
        {
            using (var icon = Icon.FromHandle(info.hIcon))
                AddIcon(icon);
            DestroyIcon(info.hIcon);
            index = Small.Images.Count - 1;
        }
        indexes[key] = index;
        return index;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHSTOCKICONINFO
    {
        public uint cbSize;
        public IntPtr hIcon;
        public int iSysIconIndex;
        public int iIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szPath;
    }

    [DllImport("shell32.dll")]
    static extern int SHGetStockIconInfo(uint siid, uint flags, ref SHSTOCKICONINFO info);

    // Стандартные иконки Windows (SIID_*)
    public const uint StockFind = 22;
    public const uint StockDriveFixed = 8;
    public const uint StockInfo = 79;
    public const uint StockKey = 81;

    public static int GetStockIndex(uint siid)
    {
        string key = "stock:" + siid;
        if (indexes.TryGetValue(key, out int index))
            return index;

        var info = new SHSTOCKICONINFO();
        info.cbSize = (uint)Marshal.SizeOf(info);
        index = -1;
        if (SHGetStockIconInfo(siid, 0x100 | 0x1, ref info) == 0 && info.hIcon != IntPtr.Zero)
        {
            using (var icon = Icon.FromHandle(info.hIcon))
                AddIcon(icon);
            DestroyIcon(info.hIcon);
            index = Small.Images.Count - 1;
        }
        indexes[key] = index;
        return index;
    }

    [DllImport("shell32.dll")]
    static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

    public static string DownloadsFolder()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(id, 0, IntPtr.Zero, out IntPtr ptr) != 0)
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        string path = Marshal.PtrToStringUni(ptr);
        Marshal.FreeCoTaskMem(ptr);
        return path;
    }

    public static string GetDisplayName(string path)
    {
        var info = new SHFILEINFO();
        SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), 0x200); // SHGFI_DISPLAYNAME
        return string.IsNullOrEmpty(info.szDisplayName) ? path : info.szDisplayName;
    }
}

// Общие действия с файлами
static class ShellUtil
{
    public static void Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Не удалось открыть", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public static void ShowInExplorer(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            // Файла нет — открыть папку
            string dir = Path.GetDirectoryName(path);
            if (dir != null && Directory.Exists(dir))
                Process.Start("explorer.exe", "\"" + dir + "\"");
            return;
        }
        Process.Start("explorer.exe", "/select,\"" + path + "\"");
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHELLEXECUTEINFO
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public string lpVerb;
        public string lpFile;
        public string lpParameters;
        public string lpDirectory;
        public int nShow;
        public IntPtr hInstApp;
        public IntPtr lpIDList;
        public string lpClass;
        public IntPtr hkeyClass;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr hProcess;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO info);

    // Окно «Свойства» Проводника
    public static void ShowProperties(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
            return;
        var info = new SHELLEXECUTEINFO { lpVerb = "properties", lpFile = path, nShow = 5, fMask = 0x0000000C };
        info.cbSize = Marshal.SizeOf(info);
        ShellExecuteEx(ref info);
    }

    // Коротко: 12 КБ, 3,4 МБ, 1,2 ГБ
    public static string FormatSize(long size)
    {
        if (size < 1024)
            return size + " Б";
        if (size < 1024 * 1024)
            return (size / 1024.0).ToString("0") + " КБ";
        if (size < 1024L * 1024 * 1024)
            return (size / 1024.0 / 1024).ToString("0.#") + " МБ";
        return (size / 1024.0 / 1024 / 1024).ToString("0.##") + " ГБ";
    }

    // Сегодня, 14:05 / Вчера / 3 дек. 2026
    public static string FormatDate(DateTime time)
    {
        var today = DateTime.Today;
        if (time.Date == today)
            return "Сегодня, " + time.ToString("HH:mm");
        if (time.Date == today.AddDays(-1))
            return "Вчера, " + time.ToString("HH:mm");
        if (time.Year == today.Year)
            return time.ToString("d MMM, HH:mm");
        return time.ToString("d MMM yyyy");
    }

    // Свободное имя: "файл (2).txt"
    public static string UniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
            return path;
        string dir = Path.GetDirectoryName(path);
        string name = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            string candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
                return candidate;
        }
    }
}
