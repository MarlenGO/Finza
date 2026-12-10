using Microsoft.Data.Sqlite;

namespace Finza;

// База в %AppData%\Finza\index.db
static class Db
{
    // FINZA_DATA — своя папка данных (для тестов)
    public static readonly string AppDir = Environment.GetEnvironmentVariable("FINZA_DATA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Finza");
    public static readonly string ThumbDir = Path.Combine(AppDir, "thumbs");
    public static readonly string StorageDir = Path.Combine(AppDir, "storage");

    static string connString;

    public static void Init()
    {
        Directory.CreateDirectory(AppDir);
        Directory.CreateDirectory(ThumbDir);
        Directory.CreateDirectory(StorageDir);

        connString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(AppDir, "index.db"),
            DefaultTimeout = 60
        }.ToString();

        using var conn = Open();
        Exec(conn, "PRAGMA journal_mode=WAL;");
        Exec(conn, @"
CREATE TABLE IF NOT EXISTS files (
    id     INTEGER PRIMARY KEY,
    path   TEXT NOT NULL UNIQUE COLLATE NOCASE,
    name   TEXT NOT NULL COLLATE NOCASE,
    ext    TEXT,
    is_dir INTEGER NOT NULL,
    size   INTEGER NOT NULL,
    mtime  INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS ix_files_name ON files(name);
CREATE INDEX IF NOT EXISTS ix_files_ext ON files(ext);

CREATE VIRTUAL TABLE IF NOT EXISTS files_fts USING fts5(
    name, content='files', content_rowid='id', tokenize='trigram');

CREATE TRIGGER IF NOT EXISTS files_ai AFTER INSERT ON files BEGIN
    INSERT INTO files_fts(rowid, name) VALUES (new.id, new.name);
END;
CREATE TRIGGER IF NOT EXISTS files_ad AFTER DELETE ON files BEGIN
    INSERT INTO files_fts(files_fts, rowid, name) VALUES ('delete', old.id, old.name);
END;
CREATE TRIGGER IF NOT EXISTS files_au AFTER UPDATE OF name ON files BEGIN
    INSERT INTO files_fts(files_fts, rowid, name) VALUES ('delete', old.id, old.name);
    INSERT INTO files_fts(rowid, name) VALUES (new.id, new.name);
END;

CREATE TABLE IF NOT EXISTS photo_meta (
    path   TEXT PRIMARY KEY COLLATE NOCASE,
    mtime  INTEGER NOT NULL,
    width  INTEGER NOT NULL,
    height INTEGER NOT NULL,
    taken  INTEGER
);

CREATE TABLE IF NOT EXISTS journal (
    id     INTEGER PRIMARY KEY,
    action TEXT NOT NULL,
    src    TEXT NOT NULL,
    dst    TEXT,
    time   INTEGER NOT NULL,
    undone INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS notes (
    id        INTEGER PRIMARY KEY,
    title     TEXT NOT NULL,
    category  TEXT NOT NULL,
    tags      TEXT NOT NULL DEFAULT '',
    content   TEXT,
    secret    BLOB,
    file_name TEXT,
    created   INTEGER NOT NULL,
    last_used INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS settings (
    key   TEXT PRIMARY KEY,
    value TEXT
);

CREATE TABLE IF NOT EXISTS activity (
    id       INTEGER PRIMARY KEY,
    time     INTEGER NOT NULL,
    kind     TEXT NOT NULL,
    path     TEXT NOT NULL COLLATE NOCASE,
    old_path TEXT COLLATE NOCASE,
    name     TEXT NOT NULL COLLATE NOCASE,
    ext      TEXT,
    is_dir   INTEGER NOT NULL DEFAULT 0,
    size     INTEGER NOT NULL DEFAULT 0,
    source   TEXT NOT NULL,
    dedupe   TEXT NOT NULL UNIQUE
);
CREATE INDEX IF NOT EXISTS ix_activity_time ON activity(time);
CREATE INDEX IF NOT EXISTS ix_activity_path ON activity(path);
CREATE INDEX IF NOT EXISTS ix_activity_old ON activity(old_path);

CREATE TABLE IF NOT EXISTS space_scans (
    id       INTEGER PRIMARY KEY,
    drive    TEXT NOT NULL COLLATE NOCASE,
    time     INTEGER NOT NULL,
    total    INTEGER NOT NULL,
    free     INTEGER NOT NULL,
    counted  INTEGER NOT NULL,
    files    INTEGER NOT NULL,
    dirs     INTEGER NOT NULL,
    denied   INTEGER NOT NULL,
    complete INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS space_dirs (
    scan_id   INTEGER NOT NULL,
    path      TEXT NOT NULL COLLATE NOCASE,
    parent    TEXT COLLATE NOCASE,
    size      INTEGER NOT NULL,
    own_size  INTEGER NOT NULL,
    files     INTEGER NOT NULL,
    own_files INTEGER NOT NULL,
    subdirs   INTEGER NOT NULL,
    mtime     INTEGER NOT NULL,
    denied    INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS ix_space_dirs ON space_dirs(scan_id, parent);
CREATE TABLE IF NOT EXISTS space_files (
    scan_id INTEGER NOT NULL,
    path    TEXT NOT NULL COLLATE NOCASE,
    size    INTEGER NOT NULL,
    mtime   INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS ix_space_files ON space_files(scan_id);
CREATE TABLE IF NOT EXISTS space_exts (
    scan_id INTEGER NOT NULL,
    ext     TEXT NOT NULL,
    size    INTEGER NOT NULL,
    count   INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS inbox (
    path       TEXT PRIMARY KEY COLLATE NOCASE,
    folder     TEXT NOT NULL COLLATE NOCASE,
    first_seen INTEGER NOT NULL,
    status     TEXT NOT NULL DEFAULT 'new',
    until      INTEGER NOT NULL DEFAULT 0,
    favorite   INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS docs (
    id      INTEGER PRIMARY KEY,
    path    TEXT NOT NULL UNIQUE COLLATE NOCASE,
    name    TEXT NOT NULL,
    ext     TEXT,
    size    INTEGER NOT NULL DEFAULT 0,
    mtime   INTEGER NOT NULL DEFAULT 0,
    hash    TEXT,
    indexed INTEGER NOT NULL DEFAULT 0,
    status  TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ix_docs_status ON docs(status);");

        // Текст документов не храним
        try
        {
            Exec(conn, "CREATE VIRTUAL TABLE IF NOT EXISTS docs_fts USING fts5(body, content='', contentless_delete=1, tokenize='unicode61 remove_diacritics 2');");
        }
        catch (SqliteException)
        {
            Exec(conn, "CREATE VIRTUAL TABLE IF NOT EXISTS docs_fts USING fts5(body, tokenize='unicode61 remove_diacritics 2');");
        }
    }

    public static long Scalar(SqliteConnection conn, string sql, params (string, object)[] args)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        var result = cmd.ExecuteScalar();
        return result == null || result is DBNull ? 0 : Convert.ToInt64(result);
    }

    public static SqliteConnection Open()
    {
        var conn = new SqliteConnection(connString);
        conn.Open();
        Exec(conn, "PRAGMA synchronous=NORMAL;");
        return conn;
    }

    public static void Exec(SqliteConnection conn, string sql, params (string, object)[] args)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public static string GetSetting(string key, string def = null)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM settings WHERE key = $k";
        cmd.Parameters.AddWithValue("$k", key);
        return cmd.ExecuteScalar() as string ?? def;
    }

    public static void SetSetting(string key, string value)
    {
        using var conn = Open();
        Exec(conn, "INSERT INTO settings(key, value) VALUES ($k, $v) ON CONFLICT(key) DO UPDATE SET value = $v",
            ("$k", key), ("$v", value));
    }

    // Даты храним как ticks UTC
    public static long ToDb(DateTime t) => t.ToUniversalTime().Ticks;
    public static DateTime FromDb(long ticks) => new DateTime(ticks, DateTimeKind.Utc).ToLocalTime();
}
