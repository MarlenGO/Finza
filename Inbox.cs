using System.Text.RegularExpressions;

namespace Finza;

class InboxItem
{
    public string Path;
    public string Folder;
    public DateTime FirstSeen;
    public string Status;     // new, kept, snoozed
    public DateTime Until;
    public bool Favorite;
    public long Size;
    public string Category;
    public string Reason;
}

// Перенос или переименование из плана
class InboxOp
{
    public string Src;
    public string Dst;
}

// Новые файлы в выбранных папках
static class Inbox
{
    public static event Action Changed;

    public const string DefaultExclude = "desktop.ini, thumbs.db, *.lnk, *.url, *.tmp, *.crdownload, *.part";

    static readonly List<FileSystemWatcher> watchers = new();
    static System.Threading.Timer debounce;
    static readonly object syncLock = new();

    public static List<string> Folders()
    {
        string value = Db.GetSetting("inbox_folders");
        if (value == null)
            return new List<string> { ShellIcons.DownloadsFolder(), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
        return value.Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    public static HashSet<string> Paused()
    {
        return new HashSet<string>(Db.GetSetting("inbox_paused", "").Split('|', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
    }

    public static void SetFolders(List<string> folders, IEnumerable<string> paused)
    {
        Db.SetSetting("inbox_folders", string.Join("|", folders));
        Db.SetSetting("inbox_paused", string.Join("|", paused));
        Restart();
    }

    public static List<string> ActiveFolders()
    {
        var paused = Paused();
        return Folders().Where(f => !paused.Contains(f) && Directory.Exists(f)).ToList();
    }

    public static string ExcludeText => Db.GetSetting("inbox_exclude", DefaultExclude);

    static List<Regex> Masks()
    {
        return ExcludeText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(m => new Regex("^" + Regex.Escape(m).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase))
            .ToList();
    }

    public static bool AutoSort => Db.GetSetting("inbox_auto", "0") == "1";

    public static void Restart()
    {
        foreach (var w in watchers)
            w.Dispose();
        watchers.Clear();
        foreach (string folder in ActiveFolders())
        {
            try
            {
                var w = new FileSystemWatcher(folder) { IncludeSubdirectories = false, NotifyFilter = NotifyFilters.FileName };
                w.Created += (s, e) => Later();
                w.Renamed += (s, e) => Later();
                w.Deleted += (s, e) => Later();
                w.EnableRaisingEvents = true;
                watchers.Add(w);
            }
            catch
            {
                // папка недоступна
            }
        }
        Later();
    }

    static void Later()
    {
        debounce ??= new System.Threading.Timer(_ =>
        {
            try { Sync(); } catch { }
        });
        debounce.Change(1500, Timeout.Infinite);
    }

    // Сверить таблицу с папками
    public static void Sync()
    {
        lock (syncLock)
        {
            var masks = Masks();
            var known = new HashSet<string>(Db.GetSetting("inbox_known", "").Split('|', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
            var active = ActiveFolders();
            using var conn = Db.Open();
            using (var tx = conn.BeginTransaction())
            {
                foreach (string folder in active)
                {
                    bool first = !known.Contains(folder);
                    IEnumerable<FileInfo> entries;
                    try { entries = new DirectoryInfo(folder).EnumerateFiles().ToList(); }
                    catch { continue; }
                    foreach (var file in entries)
                    {
                        if (SmartSort.ShouldSkip(file) || masks.Any(m => m.IsMatch(file.Name)))
                            continue;
                        // При первом подключении старое — не новое
                        bool old = first && file.CreationTime < DateTime.Now.AddDays(-7);
                        Db.Exec(conn, "INSERT OR IGNORE INTO inbox(path, folder, first_seen, status) VALUES ($p, $f, $t, $s)",
                            ("$p", file.FullName), ("$f", folder), ("$t", Db.ToDb(first ? file.CreationTime : DateTime.Now)), ("$s", old ? "kept" : "new"));
                    }
                    known.Add(folder);
                }

                // Исчезли из папки — убрать
                var gone = new List<string>();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "SELECT path FROM inbox";
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        string p = r.GetString(0);
                        if (!File.Exists(p))
                            gone.Add(p);
                    }
                }
                foreach (string p in gone)
                    Db.Exec(conn, "DELETE FROM inbox WHERE path = $p", ("$p", p));

                // Отложенные вернулись
                Db.Exec(conn, "UPDATE inbox SET status = 'new' WHERE status = 'snoozed' AND until <= $now", ("$now", Db.ToDb(DateTime.Now)));
                tx.Commit();
            }
            Db.SetSetting("inbox_known", string.Join("|", known));
        }
        if (AutoSort)
            RunAutoSort();
        Changed?.Invoke();
    }

    // Сами раскладываем подходящие под правила
    static void RunAutoSort()
    {
        var rules = SmartSort.LoadRules();
        foreach (var item in Load().Where(i => i.Status == "new" && !i.Favorite))
        {
            if (item.Category == SmartSort.Other || item.Category == "Временные")
                continue;
            try
            {
                // Файл ещё пишется — подождём
                if (File.GetLastWriteTime(item.Path) > DateTime.Now.AddMinutes(-2))
                    continue;
                string dst = ShellUtil.UniquePath(System.IO.Path.Combine(item.Folder, Vault.SafeName(item.Category), System.IO.Path.GetFileName(item.Path)));
                Journal.MoveFile(item.Path, dst);
                Forget(item.Path);
            }
            catch
            {
                // занят — в следующий раз
            }
        }
    }

    public static List<InboxItem> Load()
    {
        var rules = SmartSort.LoadRules();
        var items = new List<InboxItem>();
        using (var conn = Db.Open())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT path, folder, first_seen, status, until, favorite FROM inbox";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                items.Add(new InboxItem
                {
                    Path = r.GetString(0), Folder = r.GetString(1), FirstSeen = Db.FromDb(r.GetInt64(2)), Status = r.GetString(3),
                    Until = Db.FromDb(r.GetInt64(4)), Favorite = r.GetInt64(5) == 1
                });
            }
        }
        foreach (var item in items)
        {
            try { item.Size = new FileInfo(item.Path).Length; } catch { }
            var plan = SmartSort.Classify(item.Path, rules);
            item.Category = plan.Category;
            item.Reason = plan.Reason;
        }
        return items;
    }

    public static int NewCount()
    {
        using var conn = Db.Open();
        return (int)Db.Scalar(conn, "SELECT count(*) FROM inbox WHERE status = 'new'");
    }

    public static void SetStatus(IEnumerable<string> paths, string status, DateTime until = default)
    {
        using var conn = Db.Open();
        foreach (string p in paths)
            Db.Exec(conn, "UPDATE inbox SET status = $s, until = $u WHERE path = $p", ("$s", status), ("$u", Db.ToDb(until == default ? DateTime.Now : until)), ("$p", p));
        Changed?.Invoke();
    }

    public static void SetFavorite(IEnumerable<string> paths, bool on)
    {
        using var conn = Db.Open();
        foreach (string p in paths)
            Db.Exec(conn, "UPDATE inbox SET favorite = $f WHERE path = $p", ("$f", on ? 1 : 0), ("$p", p));
        Changed?.Invoke();
    }

    static void Forget(string path)
    {
        using var conn = Db.Open();
        Db.Exec(conn, "DELETE FROM inbox WHERE path = $p", ("$p", path));
    }

    // Выполнить план через журнал — можно отменить
    public static List<string> Apply(List<InboxOp> ops)
    {
        var errors = new List<string>();
        foreach (var op in ops)
        {
            try
            {
                string dst = ShellUtil.UniquePath(op.Dst);
                Journal.MoveFile(op.Src, dst);
                using var conn = Db.Open();
                if (string.Equals(System.IO.Path.GetDirectoryName(dst), System.IO.Path.GetDirectoryName(op.Src), StringComparison.OrdinalIgnoreCase))
                    Db.Exec(conn, "UPDATE inbox SET path = $d WHERE path = $s", ("$d", dst), ("$s", op.Src));
                else
                    Db.Exec(conn, "DELETE FROM inbox WHERE path = $s", ("$s", op.Src));
            }
            catch (Exception ex)
            {
                errors.Add(System.IO.Path.GetFileName(op.Src) + ": " + ex.Message);
            }
        }
        Changed?.Invoke();
        return errors;
    }

    public static List<string> Delete(IEnumerable<string> paths)
    {
        var errors = new List<string>();
        foreach (string p in paths)
        {
            try
            {
                Journal.DeleteToRecycleBin(p);
                Forget(p);
            }
            catch (Exception ex)
            {
                errors.Add(System.IO.Path.GetFileName(p) + ": " + ex.Message);
            }
        }
        Changed?.Invoke();
        return errors;
    }
}
