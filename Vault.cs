using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Finza;

class Note
{
    public long Id;
    public string Title = "";
    public string Category = Vault.Code;
    public string Tags = "";
    public string Content;      // код, текст шаблона, логин
    public byte[] Secret;       // пароль, только DPAPI
    public string FileName;     // файл/папка в хранилище
    public DateTime Created;
    public DateTime LastUsed;
}

// Хранилище Шпаргалки
static class Vault
{
    public const string Password = "Пароль";
    public const string Code = "Код";
    public const string Template = "Шаблон";
    public const string FileItem = "Файл";
    public static readonly string[] Categories = { Password, Code, Template, FileItem };

    // DPAPI: расшифрует только этот пользователь на этом ПК
    public static byte[] Encrypt(string text)
    {
        return ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser);
    }

    public static string Decrypt(byte[] data)
    {
        if (data == null)
            return "";
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser));
    }

    public static List<Note> Load()
    {
        var result = new List<Note>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, title, category, tags, content, secret, file_name, created, last_used FROM notes ORDER BY last_used DESC";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Note
            {
                Id = reader.GetInt64(0),
                Title = reader.GetString(1),
                Category = reader.GetString(2),
                Tags = reader.GetString(3),
                Content = reader.IsDBNull(4) ? null : reader.GetString(4),
                Secret = reader.IsDBNull(5) ? null : (byte[])reader[5],
                FileName = reader.IsDBNull(6) ? null : reader.GetString(6),
                Created = Db.FromDb(reader.GetInt64(7)),
                LastUsed = Db.FromDb(reader.GetInt64(8))
            });
        }
        return result;
    }

    public static void Save(Note note)
    {
        using var conn = Db.Open();
        var args = new (string, object)[]
        {
            ("$title", note.Title), ("$cat", note.Category), ("$tags", note.Tags),
            ("$content", note.Content), ("$secret", note.Secret), ("$file", note.FileName),
            ("$now", Db.ToDb(DateTime.Now)), ("$id", note.Id)
        };

        if (note.Id == 0)
        {
            Db.Exec(conn, @"INSERT INTO notes(title, category, tags, content, secret, file_name, created, last_used)
                            VALUES ($title, $cat, $tags, $content, $secret, $file, $now, $now)", args);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT last_insert_rowid()";
            note.Id = (long)cmd.ExecuteScalar();
            note.Created = note.LastUsed = DateTime.Now;
        }
        else
        {
            Db.Exec(conn, @"UPDATE notes SET title = $title, category = $cat, tags = $tags, content = $content,
                            secret = $secret, file_name = $file WHERE id = $id", args);
        }
    }

    public static void Touch(Note note)
    {
        note.LastUsed = DateTime.Now;
        using var conn = Db.Open();
        Db.Exec(conn, "UPDATE notes SET last_used = $t WHERE id = $id", ("$t", Db.ToDb(note.LastUsed)), ("$id", note.Id));
    }

    public static void Delete(Note note)
    {
        // Файлы — в корзину, вдруг это единственная копия
        string dir = StorageDir(note);
        if (Directory.Exists(dir))
            FileSystem.DeleteDirectory(dir, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        using var conn = Db.Open();
        Db.Exec(conn, "DELETE FROM notes WHERE id = $id", ("$id", note.Id));
    }

    public static string StorageDir(Note note) => Path.Combine(Db.StorageDir, note.Id.ToString());

    public static string StoredPath(Note note)
    {
        if (note.FileName == null)
            return null;
        return Path.Combine(StorageDir(note), note.FileName);
    }

    // Копия файла/папки к себе под человеческим именем
    public static void Import(Note note, string source)
    {
        string dir = StorageDir(note);
        if (Directory.Exists(dir))
            FileSystem.DeleteDirectory(dir, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        Directory.CreateDirectory(dir);

        string name = SafeName(note.Title);
        if (Directory.Exists(source))
        {
            CopyDirectory(source, Path.Combine(dir, name));
        }
        else
        {
            name += Path.GetExtension(source);
            File.Copy(source, Path.Combine(dir, name));
        }
        note.FileName = name;
        Save(note);
    }

    // Копия из хранилища в выбранную папку
    public static string CopyTo(Note note, string targetFolder)
    {
        string stored = StoredPath(note);
        string target = ShellUtil.UniquePath(Path.Combine(targetFolder, note.FileName));
        if (Directory.Exists(stored))
            CopyDirectory(stored, target);
        else
            File.Copy(stored, target);
        Touch(note);
        return target;
    }

    public static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        foreach (string sub in Directory.GetDirectories(source))
            CopyDirectory(sub, Path.Combine(target, Path.GetFileName(sub)));
    }

    public static string SafeName(string title)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            title = title.Replace(c, '_');
        title = title.Trim().TrimEnd('.');
        return title.Length == 0 ? "Без названия" : title;
    }

    public static void CreateShortcut(string linkPath, string target)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell");
        dynamic shell = Activator.CreateInstance(type);
        dynamic link = shell.CreateShortcut(linkPath);
        link.TargetPath = target;
        link.Save();
    }
}
