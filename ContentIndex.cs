using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Finza;

class ContentHit
{
    public string Path;
    public string Name;
    public long Size;
    public DateTime Modified;
}

// Поиск по тексту документов (FTS5)
static class ContentIndex
{
    public const long MaxSize = 30L << 20;

    public static event Action Progress;

    static readonly AutoResetEvent signal = new(false);
    static Thread worker;
    static Indexer indexer;
    static volatile bool resyncNeeded = true;

    public static bool Enabled => Db.GetSetting("content_on", "1") == "1";

    static readonly string[] NoisyParts =
    {
        "\\appdata\\", "\\$recycle.bin", "\\windows\\", "\\programdata\\", "\\program files", "\\.git\\", "\\node_modules\\",
        "\\.vs\\", "\\obj\\", "\\bin\\", "\\steamapps\\", "\\windowsapps\\", "\\.nuget\\", "\\.cache\\", "\\site-packages\\",
        "\\packages\\", "\\vendor\\", "\\dist\\", "\\.gradle\\", "\\.vscode\\", "\\__pycache__\\", "\\system volume information"
    };

    public static bool IsNoise(string path)
    {
        if (Indexer.IsExcluded(path))
            return true;
        string lower = path.ToLowerInvariant();
        return NoisyParts.Any(lower.Contains) || Path.GetFileName(lower).StartsWith("~$");
    }

    public static void Start(Indexer source)
    {
        indexer = source;
        indexer.Changed += batch =>
        {
            if (!Enabled)
                return;
            try
            {
                using var conn = Db.Open();
                foreach (var c in batch)
                {
                    if (c.Type == WatcherChangeTypes.Deleted || c.Type == WatcherChangeTypes.Renamed)
                        Remove(conn, c.Type == WatcherChangeTypes.Renamed ? c.OldPath : c.Path);
                    if (c.Type != WatcherChangeTypes.Deleted && !c.IsDir)
                        Queue(conn, c.Path);
                }
            }
            catch { }
            signal.Set();
        };
        indexer.ScanFinished += () =>
        {
            resyncNeeded = true;
            signal.Set();
        };
        worker = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Lowest };
        worker.Start();
    }

    public static void Wake()
    {
        resyncNeeded = true;
        signal.Set();
    }

    static void Queue(SqliteConnection conn, string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (!TextExtract.Supports(ext) || IsNoise(path))
            return;
        Db.Exec(conn, @"INSERT INTO docs(path, name, ext, status, mtime) VALUES ($p, $n, $e, 'pending', -1)
                        ON CONFLICT(path) DO UPDATE SET status = 'pending', mtime = -1",   // -1: свежее, первым
            ("$p", path), ("$n", Path.GetFileName(path)), ("$e", ext));
    }

    static void Remove(SqliteConnection conn, string path)
    {
        long id = Db.Scalar(conn, "SELECT id FROM docs WHERE path = $p", ("$p", path));
        if (id == 0)
            return;
        DeleteText(conn, id);
        Db.Exec(conn, "DELETE FROM docs WHERE id = $id", ("$id", id));
    }

    static void DeleteText(SqliteConnection conn, long id)
    {
        try { Db.Exec(conn, "DELETE FROM docs_fts WHERE rowid = $id", ("$id", id)); } catch { }
    }

    // Сверка с индексом имён
    static void Resync()
    {
        using var conn = Db.Open();
        conn.CreateFunction("is_noise", (string p) => IsNoise(p) ? 1L : 0L);
        string exts = string.Join(",", TextExtract.All.Select(e => "'" + e + "'"));
        using (var tx = conn.BeginTransaction())
        {
            Db.Exec(conn, $@"INSERT OR IGNORE INTO docs(path, name, ext, size, mtime, status)
                            SELECT path, name, ext, 0, 0, 'pending' FROM files
                            WHERE is_dir = 0 AND ext IN ({exts}) AND size <= {MaxSize} AND is_noise(path) = 0");
            Db.Exec(conn, @"UPDATE docs SET status = 'pending'
                            WHERE status <> 'pending' AND EXISTS (SELECT 1 FROM files f WHERE f.path = docs.path AND f.mtime <> docs.mtime)");
            tx.Commit();
        }
        // Удалённые с диска
        if (Db.Scalar(conn, "SELECT count(*) FROM files") > 0)
        {
            var gone = new List<long>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT id FROM docs WHERE NOT EXISTS (SELECT 1 FROM files f WHERE f.path = docs.path) LIMIT 50000";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    gone.Add(r.GetInt64(0));
            }
            using var tx = conn.BeginTransaction();
            foreach (long id in gone)
            {
                DeleteText(conn, id);
                Db.Exec(conn, "DELETE FROM docs WHERE id = $id", ("$id", id));
            }
            tx.Commit();
        }
        Progress?.Invoke();
    }

    static void Loop()
    {
        while (true)
        {
            try
            {
                // Не мешаем полному обходу
                if (!Enabled || indexer.IsScanning)
                {
                    signal.WaitOne(10000);
                    continue;
                }
                if (resyncNeeded)
                {
                    resyncNeeded = false;
                    Resync();
                }
                var batch = new List<(long Id, string Path, string Hash, long Indexed)>();
                using (var conn = Db.Open())
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT id, path, hash, indexed FROM docs WHERE status = 'pending' ORDER BY mtime = -1 DESC LIMIT 25";
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                        batch.Add((r.GetInt64(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2), r.GetInt64(3)));
                }
                if (batch.Count == 0)
                {
                    Progress?.Invoke();
                    signal.WaitOne(60000);
                    continue;
                }
                foreach (var item in batch)
                {
                    if (!Enabled || indexer.IsScanning)
                        break;
                    Process(item.Id, item.Path, item.Hash, item.Indexed);
                    Thread.Sleep(15);   // бережём диск и CPU
                }
                Progress?.Invoke();
            }
            catch
            {
                signal.WaitOne(5000);
            }
        }
    }

    static void Process(long id, string path, string oldHash, long indexed)
    {
        using var conn = Db.Open();
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            Remove(conn, path);
            return;
        }
        long mtime = info.LastWriteTimeUtc.Ticks;
        if (info.Length > MaxSize)
        {
            Db.Exec(conn, "UPDATE docs SET status = 'large', size = $s, mtime = $m WHERE id = $id", ("$s", info.Length), ("$m", mtime), ("$id", id));
            return;
        }

        string hash;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            hash = Convert.ToHexString(SHA256.HashData(stream));
        }
        catch
        {
            // Занят — попробуем позже
            Db.Exec(conn, "UPDATE docs SET status = 'locked' WHERE id = $id", ("$id", id));
            return;
        }

        // Содержимое то же — только дата
        if (hash == oldHash && indexed > 0)
        {
            Db.Exec(conn, "UPDATE docs SET status = 'ok', size = $s, mtime = $m WHERE id = $id", ("$s", info.Length), ("$m", mtime), ("$id", id));
            return;
        }

        string text;
        string status = "ok";
        try
        {
            text = TextExtract.Extract(path);
        }
        catch
        {
            text = null;
            status = "error";
        }
        text = Normalize(text);
        if (status == "ok" && text.Length < 3)
            status = "empty";

        using var tx = conn.BeginTransaction();
        DeleteText(conn, id);
        if (status == "ok")
            Db.Exec(conn, "INSERT INTO docs_fts(rowid, body) VALUES ($id, $b)", ("$id", id), ("$b", text));
        Db.Exec(conn, "UPDATE docs SET status = $st, size = $s, mtime = $m, hash = $h, indexed = $i WHERE id = $id",
            ("$st", status), ("$s", info.Length), ("$m", mtime), ("$h", hash), ("$i", Db.ToDb(DateTime.Now)), ("$id", id));
        tx.Commit();
    }

    static string Normalize(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        text = Regex.Replace(text, @"[\x00-\x08\x0B\x0C\x0E-\x1F]", " ");
        return text.Length > TextExtract.MaxChars ? text[..TextExtract.MaxChars] : text;
    }

    // Переиндексировать файл, папку или диск
    public static int Reindex(string path)
    {
        using var conn = Db.Open();
        string prefix = path.TrimEnd('\\') + "\\";
        int count;
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "UPDATE docs SET status = 'pending', hash = NULL WHERE path = $p OR substr(path, 1, $len) = $prefix COLLATE NOCASE";
            cmd.Parameters.AddWithValue("$p", path);
            cmd.Parameters.AddWithValue("$prefix", prefix);
            cmd.Parameters.AddWithValue("$len", prefix.Length);
            count = cmd.ExecuteNonQuery();
        }
        if (File.Exists(path))
            Queue(conn, path);
        Wake();
        return count;
    }

    public static void ReindexAll()
    {
        using var conn = Db.Open();
        Db.Exec(conn, "UPDATE docs SET status = 'pending', hash = NULL");
        Wake();
    }

    public static Dictionary<string, long> Stats()
    {
        var result = new Dictionary<string, long>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT status, count(*) FROM docs GROUP BY status";
        using var r = cmd.ExecuteReader();
        while (r.Read())
            result[r.GetString(0)] = r.GetInt64(1);
        return result;
    }

    // Основа слова: русские окончания
    public static string Stem(string word)
    {
        word = word.ToLowerInvariant();
        if (word.Length >= 7)
            return word[..^2];
        if (word.Length >= 5)
            return word[..^1];
        return word;
    }

    public static string MatchQuery(IEnumerable<string> words)
    {
        var parts = words.Where(w => w.Length >= 2).Select(w => "\"" + Stem(w).Replace("\"", "\"\"") + "\"*").ToList();
        return parts.Count == 0 ? null : string.Join(" AND ", parts);
    }

    public static List<ContentHit> Search(List<string> words, string[] exts, DateTime? from, DateTime? to, string scope, int limit = 300)
    {
        string match = MatchQuery(words);
        var result = new List<ContentHit>();
        if (match == null)
            return result;
        var sql = new StringBuilder(@"SELECT d.path, d.name, d.size, d.mtime FROM docs_fts JOIN docs d ON d.id = docs_fts.rowid
                                      WHERE docs_fts MATCH $q AND d.status = 'ok'");
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        cmd.Parameters.AddWithValue("$q", match);
        if (exts != null)
            sql.Append(" AND d.ext IN (" + string.Join(",", exts.Select(e => "'" + e.Replace("'", "") + "'")) + ")");
        if (from != null)
        {
            sql.Append(" AND d.mtime >= $from");
            cmd.Parameters.AddWithValue("$from", from.Value.ToUniversalTime().Ticks);
        }
        if (to != null)
        {
            sql.Append(" AND d.mtime < $to");
            cmd.Parameters.AddWithValue("$to", to.Value.ToUniversalTime().Ticks);
        }
        if (scope != null)
        {
            string prefix = scope.TrimEnd('\\') + "\\";
            sql.Append($" AND substr(d.path, 1, {prefix.Length}) = $scope COLLATE NOCASE");
            cmd.Parameters.AddWithValue("$scope", prefix);
        }
        sql.Append(" ORDER BY rank LIMIT " + limit);
        cmd.CommandText = sql.ToString();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            result.Add(new ContentHit { Path = r.GetString(0), Name = r.GetString(1), Size = r.GetInt64(2), Modified = Db.FromDb(r.GetInt64(3)) });
        return result;
    }

    // Найденный фрагмент — читаем файл заново
    public static string Snippet(string path, List<string> words)
    {
        string text;
        try { text = TextExtract.Extract(path); }
        catch { return ""; }
        if (string.IsNullOrEmpty(text))
            return "";
        string lower = text.ToLowerInvariant();
        int best = -1;
        foreach (string w in words.Where(w => w.Length >= 2))
        {
            int at = lower.IndexOf(Stem(w), StringComparison.Ordinal);
            if (at >= 0 && (best < 0 || at < best))
                best = at;
        }
        if (best < 0)
            return "";
        // Совпадение ближе к началу строки
        int start = Math.Max(0, best - 30);
        // Начать с целого слова
        while (start > 0 && start < best && !char.IsWhiteSpace(text[start - 1]))
            start++;
        int end = Math.Min(text.Length, best + 160);
        string piece = Regex.Replace(text[start..end], @"\s+", " ").Trim();
        return (start > 0 ? "…" : "") + piece + (end < text.Length ? "…" : "");
    }
}
