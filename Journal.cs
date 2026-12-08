using System.Security.Principal;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Finza;

class JournalRow
{
    public long Id;
    public string Action;   // move / delete
    public string Src;
    public string Dst;
    public DateTime Time;
    public bool Undone;
}

// Все перемещения и удаления уборки
static class Journal
{
    public static void MoveFile(string src, string dst)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dst));
        File.Move(src, dst);
        Add("move", src, dst);
    }

    public static void DeleteToRecycleBin(string path)
    {
        FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        Add("delete", path, null);
    }

    static void Add(string action, string src, string dst)
    {
        using var conn = Db.Open();
        Db.Exec(conn, "INSERT INTO journal(action, src, dst, time) VALUES ($a, $s, $d, $t)",
            ("$a", action), ("$s", src), ("$d", dst), ("$t", Db.ToDb(DateTime.Now)));
    }

    public static List<JournalRow> Load()
    {
        var result = new List<JournalRow>();
        using var conn = Db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, action, src, dst, time, undone FROM journal ORDER BY id DESC LIMIT 5000";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new JournalRow
            {
                Id = reader.GetInt64(0),
                Action = reader.GetString(1),
                Src = reader.GetString(2),
                Dst = reader.IsDBNull(3) ? null : reader.GetString(3),
                Time = Db.FromDb(reader.GetInt64(4)),
                Undone = reader.GetInt64(5) == 1
            });
        }
        return result;
    }

    // Возвращает текст ошибки или null
    public static string Undo(JournalRow row)
    {
        if (row.Undone)
            return null;
        if (File.Exists(row.Src))
            return "На исходном месте уже есть файл: " + row.Src;

        try
        {
            if (row.Action == "move")
            {
                if (!File.Exists(row.Dst))
                    return "Файл больше не лежит в " + row.Dst;
                Directory.CreateDirectory(Path.GetDirectoryName(row.Src));
                File.Move(row.Dst, row.Src);
            }
            else
            {
                string error = RestoreFromRecycleBin(row.Src);
                if (error != null)
                    return error;
            }
        }
        catch (Exception ex)
        {
            return ex.Message;
        }

        using var conn = Db.Open();
        Db.Exec(conn, "UPDATE journal SET undone = 1 WHERE id = $id", ("$id", row.Id));
        row.Undone = true;
        return null;
    }

    // Ищем $I-файл корзины с исходным путём
    static string RestoreFromRecycleBin(string original)
    {
        string sid = WindowsIdentity.GetCurrent().User.Value;
        string binDir = Path.Combine(Path.GetPathRoot(original), "$Recycle.Bin", sid);
        if (!Directory.Exists(binDir))
            return "Корзина не найдена";

        string bestInfo = null;
        DateTime bestTime = DateTime.MinValue;
        foreach (string infoFile in Directory.EnumerateFiles(binDir, "$I*"))
        {
            var (path, deleted) = ReadRecycleInfo(infoFile);
            if (path == null || !string.Equals(path, original, StringComparison.OrdinalIgnoreCase))
                continue;
            if (deleted > bestTime)
            {
                bestTime = deleted;
                bestInfo = infoFile;
            }
        }
        if (bestInfo == null)
            return "Файл не найден в корзине (возможно, она очищена)";

        string dataFile = Path.Combine(binDir, "$R" + Path.GetFileName(bestInfo).Substring(2));
        if (!File.Exists(dataFile))
            return "Файл не найден в корзине";

        Directory.CreateDirectory(Path.GetDirectoryName(original));
        File.Move(dataFile, original);
        File.Delete(bestInfo);
        return null;
    }

    static (string Path, DateTime Deleted) ReadRecycleInfo(string infoFile)
    {
        try
        {
            byte[] data = File.ReadAllBytes(infoFile);
            long version = BitConverter.ToInt64(data, 0);
            var deleted = DateTime.FromFileTime(BitConverter.ToInt64(data, 16));
            string path;
            if (version == 2)
            {
                int chars = BitConverter.ToInt32(data, 24);
                path = Encoding.Unicode.GetString(data, 28, chars * 2);
            }
            else
            {
                path = Encoding.Unicode.GetString(data, 24, 520);
            }
            return (path.Split('\0')[0], deleted);
        }
        catch
        {
            return (null, DateTime.MinValue);
        }
    }
}
