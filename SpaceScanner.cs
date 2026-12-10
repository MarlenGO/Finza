using Microsoft.Data.Sqlite;

namespace Finza;

class SpaceDir
{
    public string Path;
    public string Parent;
    public long Size;
    public long OwnSize;
    public long Files;
    public long OwnFiles;
    public long Subdirs;
    public DateTime Modified;
    public bool Denied;
    public List<SpaceDir> Children = new();
}

class SpaceFile
{
    public string Path;
    public long Size;
    public DateTime Modified;
}

class SpaceScan
{
    public long Id;
    public string Drive;
    public DateTime Time;
    public long Total;
    public long Free;
    public long Counted;
    public long Files;
    public long Dirs;
    public long Denied;
    public bool Complete;
}

// Анализ места на диске с кэшем результатов
static class SpaceScanner
{
    // В кэш — папки от 1 МБ
    const long KeepDir = 1L << 20;
    const int TopFiles = 1000;

    public static List<SpaceScan> History(string drive)
    {
        var result = new List<SpaceScan>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, drive, time, total, free, counted, files, dirs, denied, complete FROM space_scans WHERE drive = $d ORDER BY time DESC";
        cmd.Parameters.AddWithValue("$d", drive);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            result.Add(new SpaceScan
            {
                Id = r.GetInt64(0), Drive = r.GetString(1), Time = Db.FromDb(r.GetInt64(2)), Total = r.GetInt64(3),
                Free = r.GetInt64(4), Counted = r.GetInt64(5), Files = r.GetInt64(6), Dirs = r.GetInt64(7),
                Denied = r.GetInt64(8), Complete = r.GetInt64(9) == 1
            });
        }
        return result;
    }

    // Обход диска в фоне, с отменой
    public static long Scan(string drive, IProgress<(long Files, long Bytes, string Dir)> progress, CancellationToken token)
    {
        var info = new DriveInfo(drive);
        var root = new SpaceDir { Path = drive };
        var all = new List<SpaceDir> { root };
        var top = new PriorityQueue<SpaceFile, long>();
        var big = new List<SpaceFile>();
        var exts = new Dictionary<string, (long Size, long Count)>();
        long files = 0, bytes = 0, denied = 0;
        var options = new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = 0, RecurseSubdirectories = false, ReturnSpecialDirectories = false };
        var lastReport = DateTime.MinValue;

        var stack = new Stack<SpaceDir>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            if (token.IsCancellationRequested)
                break;
            var dir = stack.Pop();
            IEnumerable<FileSystemInfo> entries;
            try
            {
                entries = new DirectoryInfo(dir.Path).EnumerateFileSystemInfos("*", options).ToList();
            }
            catch (UnauthorizedAccessException)
            {
                dir.Denied = true;
                denied++;
                continue;
            }
            catch (IOException)
            {
                dir.Denied = true;
                denied++;
                continue;
            }

            foreach (var entry in entries)
            {
                if ((entry.Attributes & FileAttributes.Directory) != 0)
                {
                    // Ссылки не считаем дважды
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                        continue;
                    var child = new SpaceDir { Path = entry.FullName, Parent = dir.Path, Modified = entry.LastWriteTime };
                    dir.Children.Add(child);
                    all.Add(child);
                    stack.Push(child);
                    continue;
                }
                long size;
                try { size = ((FileInfo)entry).Length; } catch { continue; }
                files++;
                bytes += size;
                dir.OwnSize += size;
                dir.OwnFiles++;
                if (entry.LastWriteTime > dir.Modified)
                    dir.Modified = entry.LastWriteTime;

                string ext = Path.GetExtension(entry.Name).ToLowerInvariant();
                exts.TryGetValue(ext, out var e);
                exts[ext] = (e.Size + size, e.Count + 1);

                if (top.Count < TopFiles || size > top.Peek().Size)
                {
                    top.Enqueue(new SpaceFile { Path = entry.FullName, Size = size, Modified = entry.LastWriteTime }, size);
                    if (top.Count > TopFiles)
                        top.Dequeue();
                }
                // Старые большие
                if (size >= 100L << 20 && entry.LastWriteTime < DateTime.Now.AddYears(-1) && big.Count < 2000)
                    big.Add(new SpaceFile { Path = entry.FullName, Size = size, Modified = entry.LastWriteTime });
            }

            if ((DateTime.Now - lastReport).TotalMilliseconds > 250)
            {
                lastReport = DateTime.Now;
                progress?.Report((files, bytes, dir.Path));
            }
        }

        // Итоги снизу вверх
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var d = all[i];
            d.Size = d.OwnSize + d.Children.Sum(c => c.Size);
            d.Files = d.OwnFiles + d.Children.Sum(c => c.Files);
            d.Subdirs = d.Children.Count + d.Children.Sum(c => c.Subdirs);
            if (d.Children.Count > 0)
            {
                var newest = d.Children.Max(c => c.Modified);
                if (newest > d.Modified)
                    d.Modified = newest;
            }
        }

        bool complete = !token.IsCancellationRequested;
        long id;
        using (var conn = Db.Open())
        using (var tx = conn.BeginTransaction())
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"INSERT INTO space_scans(drive, time, total, free, counted, files, dirs, denied, complete)
                                    VALUES ($d, $t, $total, $free, $c, $f, $n, $den, $ok); SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("$d", drive);
                cmd.Parameters.AddWithValue("$t", Db.ToDb(DateTime.Now));
                cmd.Parameters.AddWithValue("$total", info.TotalSize);
                cmd.Parameters.AddWithValue("$free", info.TotalFreeSpace);
                cmd.Parameters.AddWithValue("$c", bytes);
                cmd.Parameters.AddWithValue("$f", files);
                cmd.Parameters.AddWithValue("$n", all.Count);
                cmd.Parameters.AddWithValue("$den", denied);
                cmd.Parameters.AddWithValue("$ok", complete ? 1 : 0);
                id = (long)cmd.ExecuteScalar();
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"INSERT INTO space_dirs(scan_id, path, parent, size, own_size, files, own_files, subdirs, mtime, denied)
                                    VALUES ($id, $p, $parent, $s, $os, $f, $of, $sd, $m, $den)";
                foreach (var d in all)
                {
                    // Мелочь не храним, кроме верхних уровней
                    if (d.Size < KeepDir && d.Parent != null && d.Parent != drive)
                        continue;
                    cmd.Parameters.Clear();
                    cmd.Parameters.AddWithValue("$id", id);
                    cmd.Parameters.AddWithValue("$p", d.Path);
                    cmd.Parameters.AddWithValue("$parent", (object)d.Parent ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("$s", d.Size);
                    cmd.Parameters.AddWithValue("$os", d.OwnSize);
                    cmd.Parameters.AddWithValue("$f", d.Files);
                    cmd.Parameters.AddWithValue("$of", d.OwnFiles);
                    cmd.Parameters.AddWithValue("$sd", d.Subdirs);
                    cmd.Parameters.AddWithValue("$m", d.Modified == default ? 0 : Db.ToDb(d.Modified));
                    cmd.Parameters.AddWithValue("$den", d.Denied ? 1 : 0);
                    cmd.ExecuteNonQuery();
                }
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO space_files(scan_id, path, size, mtime) VALUES ($id, $p, $s, $m)";
                var keep = top.UnorderedItems.Select(x => x.Element).Concat(big)
                    .GroupBy(f => f.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First());
                foreach (var f in keep)
                {
                    cmd.Parameters.Clear();
                    cmd.Parameters.AddWithValue("$id", id);
                    cmd.Parameters.AddWithValue("$p", f.Path);
                    cmd.Parameters.AddWithValue("$s", f.Size);
                    cmd.Parameters.AddWithValue("$m", Db.ToDb(f.Modified));
                    cmd.ExecuteNonQuery();
                }
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO space_exts(scan_id, ext, size, count) VALUES ($id, $e, $s, $c)";
                foreach (var pair in exts)
                {
                    cmd.Parameters.Clear();
                    cmd.Parameters.AddWithValue("$id", id);
                    cmd.Parameters.AddWithValue("$e", pair.Key);
                    cmd.Parameters.AddWithValue("$s", pair.Value.Size);
                    cmd.Parameters.AddWithValue("$c", pair.Value.Count);
                    cmd.ExecuteNonQuery();
                }
            }

            // Храним 5 последних анализов диска
            var old = new List<long>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT id FROM space_scans WHERE drive = $d ORDER BY time DESC LIMIT -1 OFFSET 5";
                cmd.Parameters.AddWithValue("$d", drive);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    old.Add(r.GetInt64(0));
            }
            foreach (long oldId in old)
            {
                foreach (string table in new[] { "space_dirs", "space_files", "space_exts" })
                {
                    using var del = conn.CreateCommand();
                    del.Transaction = tx;
                    del.CommandText = $"DELETE FROM {table} WHERE scan_id = $id";
                    del.Parameters.AddWithValue("$id", oldId);
                    del.ExecuteNonQuery();
                }
                Db.Exec(conn, "DELETE FROM space_scans WHERE id = $id", ("$id", oldId));
            }
            tx.Commit();
        }
        return id;
    }

    // Дерево из кэша
    public static Dictionary<string, SpaceDir> LoadDirs(long scanId)
    {
        var dirs = new Dictionary<string, SpaceDir>(StringComparer.OrdinalIgnoreCase);
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT path, parent, size, own_size, files, own_files, subdirs, mtime, denied FROM space_dirs WHERE scan_id = $id";
        cmd.Parameters.AddWithValue("$id", scanId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var d = new SpaceDir
            {
                Path = r.GetString(0), Parent = r.IsDBNull(1) ? null : r.GetString(1), Size = r.GetInt64(2), OwnSize = r.GetInt64(3),
                Files = r.GetInt64(4), OwnFiles = r.GetInt64(5), Subdirs = r.GetInt64(6),
                Modified = r.GetInt64(7) == 0 ? default : Db.FromDb(r.GetInt64(7)), Denied = r.GetInt64(8) == 1
            };
            dirs[d.Path] = d;
        }
        foreach (var d in dirs.Values)
        {
            if (d.Parent != null && dirs.TryGetValue(d.Parent, out var parent))
                parent.Children.Add(d);
        }
        return dirs;
    }

    public static List<SpaceFile> LoadFiles(long scanId)
    {
        var files = new List<SpaceFile>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT path, size, mtime FROM space_files WHERE scan_id = $id ORDER BY size DESC";
        cmd.Parameters.AddWithValue("$id", scanId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
            files.Add(new SpaceFile { Path = r.GetString(0), Size = r.GetInt64(1), Modified = Db.FromDb(r.GetInt64(2)) });
        return files;
    }

    public static List<(string Ext, long Size, long Count)> LoadExts(long scanId)
    {
        var result = new List<(string, long, long)>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ext, size, count FROM space_exts WHERE scan_id = $id ORDER BY size DESC";
        cmd.Parameters.AddWithValue("$id", scanId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
            result.Add((r.GetString(0), r.GetInt64(1), r.GetInt64(2)));
        return result;
    }

    // Группа по расширению
    public static string Category(string ext)
    {
        if (FileTypes.Images.Contains(ext)) return "Картинки";
        if (FileTypes.Video.Contains(ext)) return "Видео";
        if (FileTypes.Music.Contains(ext)) return "Музыка";
        if (FileTypes.Documents.Contains(ext)) return "Документы";
        if (FileTypes.Archives.Contains(ext)) return "Архивы";
        if (FileTypes.Installers.Contains(ext) || ext is ".dll" or ".sys" or ".pak" or ".vpk" or ".bin" or ".dat") return "Программы и игры";
        return "Другое";
    }

    public static Color CategoryColor(string category) => category switch
    {
        "Картинки" => Theme.Pink,
        "Видео" => Theme.Purple,
        "Музыка" => Theme.Orange,
        "Документы" => Theme.Green,
        "Архивы" => Theme.Brown,
        "Программы и игры" => Theme.Indigo,
        // Папки — спокойный сине-серый
        "Папка" => Theme.Dark ? Color.FromArgb(58, 84, 116) : Color.FromArgb(122, 152, 190),
        _ => Theme.Gray
    };
}
