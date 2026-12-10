using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;

namespace Finza;

// Изменение на диске для подписчиков
class FsChange
{
    public WatcherChangeTypes Type;
    public string Path;
    public string OldPath;
    public bool IsDir;
    public long Size;
}

class Indexer
{
    public event Action<long, string> Progress;   // файлов, текущая папка
    public event Action ScanStarted;
    public event Action ScanFinished;
    public event Action<List<FsChange>> Changed;
    public event Action Overflow;

    public volatile bool IsScanning;
    volatile bool cancelScan;

    readonly List<FileSystemWatcher> watchers = new();
    readonly ConcurrentQueue<(WatcherChangeTypes Type, string Path, string OldPath)> changes = new();
    readonly AutoResetEvent changesSignal = new AutoResetEvent(false);
    Thread changesWorker;

    public static List<string> GetRoots()
    {
        string value = Db.GetSetting("roots", "");
        return value.Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    public static void SetRoots(List<string> roots)
    {
        Db.SetSetting("roots", string.Join("|", roots));
    }

    // Папка приложения не индексируется
    public static bool IsExcluded(string path)
    {
        return path.StartsWith(Db.AppDir, StringComparison.OrdinalIgnoreCase);
    }

    public void StartFullScan()
    {
        if (IsScanning)
            return;
        IsScanning = true;
        cancelScan = false;
        ScanStarted?.Invoke();

        var thread = new Thread(() =>
        {
            try
            {
                ScanAll();
            }
            finally
            {
                IsScanning = false;
                ScanFinished?.Invoke();
            }
        });
        thread.IsBackground = true;
        thread.Priority = ThreadPriority.BelowNormal;
        thread.Start();
    }

    public void CancelScan()
    {
        cancelScan = true;
    }

    void ScanAll()
    {
        using var conn = Db.Open();

        // Быстрая очистка: без триггеров FTS
        Db.Exec(conn, @"
DROP TRIGGER IF EXISTS files_ad;
DELETE FROM files;
INSERT INTO files_fts(files_fts) VALUES ('delete-all');
CREATE TRIGGER IF NOT EXISTS files_ad AFTER DELETE ON files BEGIN
    INSERT INTO files_fts(files_fts, rowid, name) VALUES ('delete', old.id, old.name);
END;");

        long count = 0;
        var tx = conn.BeginTransaction();
        var insert = conn.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = @"INSERT OR IGNORE INTO files(path, name, ext, is_dir, size, mtime)
                               VALUES ($path, $name, $ext, $dir, $size, $mtime)";
        var pPath = insert.Parameters.Add("$path", SqliteType.Text);
        var pName = insert.Parameters.Add("$name", SqliteType.Text);
        var pExt = insert.Parameters.Add("$ext", SqliteType.Text);
        var pDir = insert.Parameters.Add("$dir", SqliteType.Integer);
        var pSize = insert.Parameters.Add("$size", SqliteType.Integer);
        var pMtime = insert.Parameters.Add("$mtime", SqliteType.Integer);

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
            RecurseSubdirectories = false
        };

        foreach (string root in GetRoots())
        {
            if (!Directory.Exists(root))
                continue;

            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0 && !cancelScan)
            {
                string dir = stack.Pop();
                if (IsExcluded(dir))
                    continue;

                IEnumerable<FileSystemInfo> entries;
                try
                {
                    entries = new DirectoryInfo(dir).EnumerateFileSystemInfos("*", options).ToList();
                }
                catch
                {
                    continue;
                }

                foreach (var info in entries)
                {
                    bool isDir = (info.Attributes & FileAttributes.Directory) != 0;
                    pPath.Value = info.FullName;
                    pName.Value = info.Name;
                    pExt.Value = isDir ? "" : Path.GetExtension(info.Name).ToLowerInvariant();
                    pDir.Value = isDir ? 1 : 0;
                    pSize.Value = isDir ? 0 : ((FileInfo)info).Length;
                    pMtime.Value = info.LastWriteTimeUtc.Ticks;
                    try
                    {
                        insert.ExecuteNonQuery();
                    }
                    catch (SqliteException)
                    {
                        continue;
                    }

                    // Ссылки и точки монтирования не обходим
                    if (isDir && (info.Attributes & FileAttributes.ReparsePoint) == 0)
                        stack.Push(info.FullName);

                    count++;
                    if (count % 5000 == 0)
                    {
                        tx.Commit();
                        tx = conn.BeginTransaction();
                        insert.Transaction = tx;
                        Progress?.Invoke(count, dir);
                    }
                }
            }
        }

        tx.Commit();
        insert.Dispose();
        if (!cancelScan)
            Db.SetSetting("last_scan", DateTime.Now.ToString("o"));
        Progress?.Invoke(count, "");
    }

    // ---- Слежение за изменениями ----

    public void StartWatching()
    {
        StopWatching();
        foreach (string root in GetRoots())
        {
            if (!Directory.Exists(root))
                continue;
            try
            {
                var watcher = new FileSystemWatcher(root)
                {
                    IncludeSubdirectories = true,
                    InternalBufferSize = 64 * 1024,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
                                 | NotifyFilters.Size | NotifyFilters.LastWrite
                };
                watcher.Created += (s, e) => Enqueue(WatcherChangeTypes.Created, e.FullPath, null);
                watcher.Changed += (s, e) => Enqueue(WatcherChangeTypes.Changed, e.FullPath, null);
                watcher.Deleted += (s, e) => Enqueue(WatcherChangeTypes.Deleted, e.FullPath, null);
                watcher.Renamed += (s, e) => Enqueue(WatcherChangeTypes.Renamed, e.FullPath, e.OldFullPath);
                // Буфер переполнен
                watcher.Error += (s, e) => Overflow?.Invoke();
                watcher.EnableRaisingEvents = true;
                watchers.Add(watcher);
            }
            catch
            {
                // диск недоступен
            }
        }

        if (changesWorker == null)
        {
            changesWorker = new Thread(ChangesLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            changesWorker.Start();
        }
    }

    public void StopWatching()
    {
        foreach (var watcher in watchers)
            watcher.Dispose();
        watchers.Clear();
    }

    void Enqueue(WatcherChangeTypes type, string path, string oldPath)
    {
        if (IsExcluded(path))
            return;
        changes.Enqueue((type, path, oldPath));
        changesSignal.Set();
    }

    // Поток спит, пока нет событий
    void ChangesLoop()
    {
        while (true)
        {
            changesSignal.WaitOne();
            Thread.Sleep(1000); // копим пачку

            var batch = new List<FsChange>();
            try
            {
                using var conn = Db.Open();
                using var tx = conn.BeginTransaction();
                var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                while (changes.TryDequeue(out var change))
                {
                    if (change.Type == WatcherChangeTypes.Changed && done.Contains(change.Path))
                        continue;
                    batch.Add(Describe(conn, change.Type, change.Path, change.OldPath));
                    ApplyChange(conn, change.Type, change.Path, change.OldPath);
                    done.Add(change.Path);
                }
                tx.Commit();
            }
            catch
            {
                // база занята — следующая пачка
            }
            if (batch.Count > 0)
            {
                try { Changed?.Invoke(batch); } catch { }
            }
        }
    }

    // Размер удалённого берём из индекса
    static FsChange Describe(SqliteConnection conn, WatcherChangeTypes type, string path, string oldPath)
    {
        var change = new FsChange { Type = type, Path = path, OldPath = oldPath };
        if (type == WatcherChangeTypes.Deleted)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT is_dir, size FROM files WHERE path = $p";
            cmd.Parameters.AddWithValue("$p", path);
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                change.IsDir = reader.GetInt64(0) == 1;
                change.Size = reader.GetInt64(1);
            }
        }
        else if (Directory.Exists(path))
            change.IsDir = true;
        else
        {
            try { change.Size = new FileInfo(path).Length; } catch { }
        }
        return change;
    }

    // Один путь в индекс
    public static void Touch(SqliteConnection conn, string path)
    {
        AddPath(conn, path, false);
    }

    static void ApplyChange(SqliteConnection conn, WatcherChangeTypes type, string path, string oldPath)
    {
        if (type == WatcherChangeTypes.Deleted)
        {
            DeletePath(conn, path);
        }
        else if (type == WatcherChangeTypes.Renamed)
        {
            DeletePath(conn, oldPath);
            AddPath(conn, path, true);
        }
        else
        {
            AddPath(conn, path, type == WatcherChangeTypes.Created);
        }
    }

    static void DeletePath(SqliteConnection conn, string path)
    {
        // Сам путь и всё внутри
        Db.Exec(conn, "DELETE FROM files WHERE path = $p OR (path >= $lo AND path < $hi)",
            ("$p", path), ("$lo", path + "\\"), ("$hi", path + "]"));
    }

    static void AddPath(SqliteConnection conn, string path, bool withChildren)
    {
        FileSystemInfo info;
        if (File.Exists(path))
            info = new FileInfo(path);
        else if (Directory.Exists(path))
            info = new DirectoryInfo(path);
        else
        {
            DeletePath(conn, path);
            return;
        }

        try
        {
            Upsert(conn, info);
            if (withChildren && info is DirectoryInfo dir && (dir.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                // Папку перенесли целиком
                var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0, RecurseSubdirectories = true };
                foreach (var child in dir.EnumerateFileSystemInfos("*", options))
                    Upsert(conn, child);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    static void Upsert(SqliteConnection conn, FileSystemInfo info)
    {
        bool isDir = (info.Attributes & FileAttributes.Directory) != 0;
        Db.Exec(conn, @"INSERT INTO files(path, name, ext, is_dir, size, mtime)
                        VALUES ($path, $name, $ext, $dir, $size, $mtime)
                        ON CONFLICT(path) DO UPDATE SET name = excluded.name, ext = excluded.ext,
                            is_dir = excluded.is_dir, size = excluded.size, mtime = excluded.mtime",
            ("$path", info.FullName),
            ("$name", info.Name),
            ("$ext", isDir ? "" : Path.GetExtension(info.Name).ToLowerInvariant()),
            ("$dir", isDir ? 1 : 0),
            ("$size", isDir ? 0L : ((FileInfo)info).Length),
            ("$mtime", info.LastWriteTimeUtc.Ticks));
    }
}
