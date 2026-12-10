using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Finza;

class ActivityRow
{
    public long Id;
    public DateTime Time;
    public string Kind;
    public string Path;
    public string OldPath;
    public string Name;
    public bool IsDir;
    public long Size;
    public string Source;
}

class ActivityFilter
{
    public List<string> Words = new();
    public string[] Exts;
    public bool DirsOnly;
    public HashSet<string> Kinds = new();
    public DateTime? From;
    public DateTime? To;
    public string Drive;
    public string Folder;
    public List<string> Paths;   // связанные события
}

// История файлов: наблюдатель, недавние Windows, догонка после перезапуска
static class ActivityLog
{
    public static event Action Added;

    static readonly BlockingCollection<Action> work = new();
    static Thread worker;
    static readonly string RecentDir = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
    static string downloads;

    // Шум системы и программ
    static readonly string[] NoisyParts =
    {
        "\\appdata\\", "\\$recycle.bin", "\\system volume information", "\\windows\\", "\\programdata\\",
        "\\program files", "\\.git\\", "\\node_modules\\", "\\.vs\\", "\\obj\\", "\\bin\\debug", "\\bin\\release",
        "\\__pycache__\\", "\\.idea\\", "\\steamapps\\downloading", "\\steamapps\\shadercache", "\\steamapps\\temp",
        "\\$windows.~", "\\msocache\\", "\\.cache\\", "\\.nuget\\", "\\.gradle\\", "\\.vscode\\"
    };
    static readonly string[] NoisyExts = { ".tmp", ".crdownload", ".part", ".partial", ".lock", ".etl", ".db-wal", ".db-shm", ".db-journal", ".ldb", ".log", ".lnk" };

    public static string KindName(string kind) => kind switch
    {
        "open" => "Открыт",
        "create" => "Создан",
        "download" => "Скачан",
        "change" => "Изменён",
        "rename" => "Переименован",
        "move" => "Перемещён",
        "delete" => "Удалён",
        _ => kind
    };

    public static bool Enabled => Db.GetSetting("activity_on", "1") == "1";

    public static List<string> Excluded()
    {
        return Db.GetSetting("activity_exclude", "").Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    public static void SetExcluded(List<string> folders)
    {
        Db.SetSetting("activity_exclude", string.Join("|", folders));
        excluded = null;
        if (worker != null)
            work.Add(Cleanup);
    }

    static List<string> excluded;

    public static bool IsNoise(string path)
    {
        if (string.IsNullOrEmpty(path) || Indexer.IsExcluded(path))
            return true;
        string lower = path.ToLowerInvariant();
        foreach (string part in NoisyParts)
        {
            if (lower.Contains(part))
                return true;
        }
        // Служебные папки вида .claude, .dotnet
        if (lower.Contains("\\."))
            return true;
        string name = System.IO.Path.GetFileName(lower);
        if (IsTempName(name) || name == "desktop.ini" || name == "thumbs.db")
            return true;
        // Реестр профиля
        if (name.StartsWith("ntuser.") || name.StartsWith("usrclass.") || name.EndsWith(".log1") || name.EndsWith(".log2")
            || name.EndsWith(".blf") || name.EndsWith(".regtrans-ms"))
            return true;
        excluded ??= Excluded();
        foreach (string folder in excluded)
        {
            if (lower.StartsWith(folder.ToLowerInvariant().TrimEnd('\\') + "\\"))
                return true;
        }
        return false;
    }

    public static void Start(Indexer indexer)
    {
        downloads = ShellIcons.DownloadsFolder();
        indexer.Changed += batch =>
        {
            if (Enabled)
                work.Add(() => Record(batch));
        };
        worker = new Thread(() =>
        {
            foreach (var job in work.GetConsumingEnumerable())
            {
                try { job(); } catch { }
            }
        });
        worker.IsBackground = true;
        worker.Priority = ThreadPriority.BelowNormal;
        worker.SetApartmentState(ApartmentState.STA);   // ярлыки через COM
        worker.Start();

        work.Add(Cleanup);
        work.Add(CatchUp);
        work.Add(ScanRecent);

        // Недавние Windows и отметка «был запущен»
        var timer = new System.Threading.Timer(_ =>
        {
            if (Enabled)
                work.Add(ScanRecent);
            work.Add(() => Db.SetSetting("activity_seen", DateTime.UtcNow.Ticks.ToString()));
        }, null, TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(60));
        GC.KeepAlive(timer);
        timers.Add(timer);
    }

    static readonly List<System.Threading.Timer> timers = new();

    // Временные файлы при сохранении
    static bool IsTempName(string name)
    {
        name = name.ToLowerInvariant();
        return name.StartsWith("~") || name.StartsWith(".~") || name.EndsWith("~") || name.Contains(".tmp") || name.Contains("~tmp");
    }

    // Пачка событий наблюдателя
    static void Record(List<FsChange> batch)
    {
        var now = DateTime.Now;
        var rows = new List<(string Kind, string Path, string Old, bool Dir, long Size, DateTime Time)>();

        // Атомарное сохранение: удалил и сразу заменил
        var replaced = new HashSet<string>(batch.Where(c => c.Type is WatcherChangeTypes.Created or WatcherChangeTypes.Renamed).Select(c => c.Path), StringComparer.OrdinalIgnoreCase);
        batch = batch.Where(c => !(c.Type == WatcherChangeTypes.Deleted && replaced.Contains(c.Path))).ToList();

        // Удаление + создание с тем же именем = перемещение
        var deleted = batch.Where(c => c.Type == WatcherChangeTypes.Deleted).ToList();
        var moved = new HashSet<FsChange>();
        foreach (var created in batch.Where(c => c.Type == WatcherChangeTypes.Created))
        {
            var match = deleted.FirstOrDefault(d => !moved.Contains(d)
                && string.Equals(System.IO.Path.GetFileName(d.Path), System.IO.Path.GetFileName(created.Path), StringComparison.OrdinalIgnoreCase)
                && d.IsDir == created.IsDir && (d.IsDir || d.Size == created.Size));
            if (match == null)
                continue;
            moved.Add(match);
            moved.Add(created);
            rows.Add(("move", created.Path, match.Path, created.IsDir, created.Size, now));
        }

        foreach (var c in batch)
        {
            if (moved.Contains(c))
                continue;
            string ext = System.IO.Path.GetExtension(c.Path).ToLowerInvariant();
            switch (c.Type)
            {
                case WatcherChangeTypes.Created:
                    if (!NoisyExts.Contains(ext))
                        rows.Add((IsDownload(c.Path) ? "download" : "create", c.Path, null, c.IsDir, c.Size, now));
                    break;
                case WatcherChangeTypes.Changed:
                    if (!c.IsDir && !NoisyExts.Contains(ext))
                        rows.Add(("change", c.Path, null, false, c.Size, now));
                    break;
                case WatcherChangeTypes.Deleted:
                    if (!NoisyExts.Contains(ext))
                        rows.Add(("delete", c.Path, null, c.IsDir, c.Size, now));
                    break;
                case WatcherChangeTypes.Renamed:
                    string oldExt = System.IO.Path.GetExtension(c.OldPath ?? "").ToLowerInvariant();
                    // Браузер дописал загрузку
                    if (oldExt is ".crdownload" or ".part" or ".partial")
                    {
                        if (!NoisyExts.Contains(ext))
                            rows.Add((IsDownload(c.Path) ? "download" : "create", c.Path, null, c.IsDir, c.Size, now));
                    }
                    // Редактор сохранил через временный файл
                    else if (IsTempName(System.IO.Path.GetFileName(c.OldPath ?? "")) || NoisyExts.Contains(oldExt))
                    {
                        if (!NoisyExts.Contains(ext))
                            rows.Add(("change", c.Path, null, c.IsDir, c.Size, now));
                    }
                    else if (!NoisyExts.Contains(ext))
                        rows.Add(("rename", c.Path, c.OldPath, c.IsDir, c.Size, now));
                    break;
            }
        }
        Save(rows, "наблюдатель");
    }

    static bool IsDownload(string path)
    {
        if (downloads != null && path.StartsWith(downloads + "\\", StringComparison.OrdinalIgnoreCase))
            return true;
        try { return File.Exists(path + ":Zone.Identifier"); } catch { return false; }
    }

    static void Save(List<(string Kind, string Path, string Old, bool Dir, long Size, DateTime Time)> rows, string source)
    {
        rows = rows.Where(r => !IsNoise(r.Path)).ToList();
        if (rows.Count == 0)
            return;
        int added = 0;
        using (var conn = Db.Open())
        using (var tx = conn.BeginTransaction())
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"INSERT OR IGNORE INTO activity(time, kind, path, old_path, name, ext, is_dir, size, source, dedupe)
                                VALUES ($t, $k, $p, $o, $n, $e, $d, $s, $src, $key)";
            foreach (var r in rows)
            {
                cmd.Parameters.Clear();
                long ticks = r.Time.ToUniversalTime().Ticks;
                // Изменения — не чаще раза в 15 минут
                long bucket = r.Kind == "change" ? ticks / TimeSpan.FromMinutes(15).Ticks
                    : r.Kind == "open" ? ticks
                    : ticks / TimeSpan.FromMinutes(1).Ticks;
                string name = System.IO.Path.GetFileName(r.Path.TrimEnd('\\'));
                cmd.Parameters.AddWithValue("$t", ticks);
                cmd.Parameters.AddWithValue("$k", r.Kind);
                cmd.Parameters.AddWithValue("$p", r.Path);
                cmd.Parameters.AddWithValue("$o", (object)r.Old ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$n", name.Length > 0 ? name : r.Path);
                cmd.Parameters.AddWithValue("$e", r.Dir ? "" : System.IO.Path.GetExtension(name).ToLowerInvariant());
                cmd.Parameters.AddWithValue("$d", r.Dir ? 1 : 0);
                cmd.Parameters.AddWithValue("$s", r.Size);
                cmd.Parameters.AddWithValue("$src", source);
                cmd.Parameters.AddWithValue("$key", $"{r.Kind}|{r.Path.ToLowerInvariant()}|{bucket}");
                added += cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
        if (added > 0)
            Added?.Invoke();
    }

    // Недавние файлы Windows — достоверное открытие
    static void ScanRecent()
    {
        if (!Directory.Exists(RecentDir))
            return;
        long.TryParse(Db.GetSetting("activity_recent", "0"), out long lastTicks);
        var since = new DateTime(lastTicks, DateTimeKind.Utc).AddMinutes(-2);
        var rows = new List<(string, string, string, bool, long, DateTime)>();
        DateTime newest = since;
        foreach (var link in new DirectoryInfo(RecentDir).EnumerateFiles("*.lnk"))
        {
            if (link.LastWriteTimeUtc <= since)
                continue;
            if (link.LastWriteTimeUtc > newest)
                newest = link.LastWriteTimeUtc;
            string target = ResolveLink(link.FullName);
            if (string.IsNullOrEmpty(target) || target.StartsWith("::"))
                continue;
            bool isDir = Directory.Exists(target);
            if (!isDir && !File.Exists(target))
                continue;
            long size = 0;
            if (!isDir)
            {
                try { size = new FileInfo(target).Length; } catch { }
            }
            rows.Add(("open", target, null, isDir, size, link.LastWriteTime));
        }
        Save(rows, "недавние Windows");
        if (newest > since)
            Db.SetSetting("activity_recent", newest.Ticks.ToString());
    }

    // Что изменилось, пока Finza была закрыта
    static void CatchUp()
    {
        if (!Enabled || !long.TryParse(Db.GetSetting("activity_seen"), out long seenTicks))
        {
            Db.SetSetting("activity_seen", DateTime.UtcNow.Ticks.ToString());
            return;
        }
        var seen = new DateTime(seenTicks, DateTimeKind.Utc);
        var folders = new[]
        {
            downloads,
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)
        }.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase);

        var rows = new List<(string, string, string, bool, long, DateTime)>();
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint };
        foreach (string folder in folders)
        {
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
            {
                if (rows.Count > 5000)
                    break;
                string ext = file.Extension.ToLowerInvariant();
                if (NoisyExts.Contains(ext))
                    continue;
                if (file.CreationTimeUtc > seen)
                    rows.Add((IsDownload(file.FullName) ? "download" : "create", file.FullName, null, false, file.Length, file.CreationTime));
                else if (file.LastWriteTimeUtc > seen)
                    rows.Add(("change", file.FullName, null, false, file.Length, file.LastWriteTime));
            }
        }
        if (rows.Count > 0)
        {
            // Индекс поиска тоже догоняет
            using (var conn = Db.Open())
            using (var tx = conn.BeginTransaction())
            {
                foreach (var r in rows)
                    Indexer.Touch(conn, r.Item2);
                tx.Commit();
            }
            Save(rows, "после перезапуска");
        }
        Db.SetSetting("activity_seen", DateTime.UtcNow.Ticks.ToString());
    }

    // Старше срока — удалить
    static void Cleanup()
    {
        int days = int.Parse(Db.GetSetting("activity_days", "180"));
        using var conn = Db.Open();
        Db.Exec(conn, "DELETE FROM activity WHERE time < $t", ("$t", DateTime.UtcNow.AddDays(-days).Ticks));
        // Папки, которые потом исключили
        conn.CreateFunction("is_noise", (string p) => IsNoise(p) ? 1L : 0L);
        Db.Exec(conn, "DELETE FROM activity WHERE is_noise(path) = 1");
    }

    public static void Clear()
    {
        using var conn = Db.Open();
        Db.Exec(conn, "DELETE FROM activity");
    }

    public static List<ActivityRow> Query(ActivityFilter f, int limit = 3000)
    {
        var sql = new StringBuilder("SELECT id, time, kind, path, old_path, name, is_dir, size, source FROM activity WHERE 1=1");
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        int n = 0;
        if (f.Paths != null)
        {
            var names = new List<string>();
            foreach (string p in f.Paths)
            {
                names.Add("$p" + n);
                cmd.Parameters.AddWithValue("$p" + n++, p);
            }
            string set = string.Join(",", names);
            sql.Append($" AND (path IN ({set}) OR old_path IN ({set}))");
        }
        foreach (string w in f.Words)
        {
            sql.Append($" AND (name LIKE $w{n} OR path LIKE $w{n})");
            cmd.Parameters.AddWithValue("$w" + n++, "%" + w + "%");
        }
        if (f.DirsOnly)
            sql.Append(" AND is_dir = 1");
        else if (f.Exts != null)
        {
            var names = new List<string>();
            foreach (string e in f.Exts)
            {
                names.Add("$e" + n);
                cmd.Parameters.AddWithValue("$e" + n++, e);
            }
            sql.Append($" AND ext IN ({string.Join(",", names)})");
        }
        if (f.Kinds.Count > 0)
        {
            var names = new List<string>();
            foreach (string k in f.Kinds)
            {
                names.Add("$k" + n);
                cmd.Parameters.AddWithValue("$k" + n++, k);
            }
            sql.Append($" AND kind IN ({string.Join(",", names)})");
        }
        if (f.From != null)
        {
            sql.Append(" AND time >= $from");
            cmd.Parameters.AddWithValue("$from", f.From.Value.ToUniversalTime().Ticks);
        }
        if (f.To != null)
        {
            sql.Append(" AND time < $to");
            cmd.Parameters.AddWithValue("$to", f.To.Value.ToUniversalTime().Ticks);
        }
        foreach (string prefix in new[] { f.Drive, f.Folder })
        {
            if (prefix == null)
                continue;
            string root = prefix.TrimEnd('\\') + "\\";
            sql.Append($" AND substr(path, 1, {root.Length}) = $r{n} COLLATE NOCASE");
            cmd.Parameters.AddWithValue("$r" + n++, root);
        }
        sql.Append(" ORDER BY time DESC LIMIT " + limit);
        cmd.CommandText = sql.ToString();

        var result = new List<ActivityRow>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ActivityRow
            {
                Id = reader.GetInt64(0),
                Time = Db.FromDb(reader.GetInt64(1)),
                Kind = reader.GetString(2),
                Path = reader.GetString(3),
                OldPath = reader.IsDBNull(4) ? null : reader.GetString(4),
                Name = reader.GetString(5),
                IsDir = reader.GetInt64(6) == 1,
                Size = reader.GetInt64(7),
                Source = reader.GetString(8)
            });
        }
        return result;
    }

    // Все пути файла через переименования
    public static List<string> RelatedPaths(string path)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { path };
        using var conn = Db.Open();
        for (int round = 0; round < 6; round++)
        {
            int before = paths.Count;
            foreach (string p in paths.ToList())
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT path, old_path FROM activity WHERE old_path IS NOT NULL AND (path = $p OR old_path = $p) LIMIT 50";
                cmd.Parameters.AddWithValue("$p", p);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    paths.Add(reader.GetString(0));
                    paths.Add(reader.GetString(1));
                }
            }
            if (paths.Count == before)
                break;
        }
        return paths.ToList();
    }

    public static (long Count, DateTime? Oldest) Stats()
    {
        using var conn = Db.Open();
        long count = Db.Scalar(conn, "SELECT count(*) FROM activity");
        long oldest = Db.Scalar(conn, "SELECT min(time) FROM activity");
        return (count, oldest > 0 ? Db.FromDb(oldest) : null);
    }

    // ---- Ярлык: куда ведёт ----

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, IntPtr data, uint flags);
    }

    static string ResolveLink(string lnk)
    {
        object link = null;
        try
        {
            link = new ShellLink();
            ((IPersistFile)link).Load(lnk, 0);
            var buffer = new StringBuilder(1024);
            ((IShellLinkW)link).GetPath(buffer, buffer.Capacity, IntPtr.Zero, 0x4);   // SLGP_RAWPATH
            return Environment.ExpandEnvironmentVariables(buffer.ToString());
        }
        catch
        {
            return null;
        }
        finally
        {
            if (link != null)
                Marshal.FinalReleaseComObject(link);
        }
    }
}
