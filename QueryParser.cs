using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Finza;

// Что понято из запроса
class ParsedQuery
{
    public List<string> Words = new();          // слова для имени и текста
    public string[] Exts;                       // нужные расширения
    public string TypeName;                     // «PDF», «таблицы»
    public HashSet<string> Kinds = new();       // события истории
    public DateTime? From;
    public DateTime? To;
    public string PeriodName;
    public string Drive;                        // «D:\»
    public string Folder;
    public string FolderName;
    public bool ByAi;

    public bool IsEmpty => Words.Count == 0 && Exts == null && Kinds.Count == 0 && From == null && Drive == null && Folder == null;

    // Понятно ли, что искали
    public string Describe()
    {
        var parts = new List<string>();
        if (TypeName != null)
            parts.Add(TypeName);
        if (Kinds.Count > 0)
            parts.Add(string.Join(", ", Kinds.Select(ActivityLog.KindName).Distinct()).ToLowerInvariant());
        if (PeriodName != null)
            parts.Add(PeriodName);
        if (Drive != null)
            parts.Add("диск " + Drive.TrimEnd('\\'));
        if (FolderName != null)
            parts.Add(FolderName);
        if (Words.Count > 0)
            parts.Add("«" + string.Join(" ", Words) + "»");
        return string.Join(", ", parts);
    }
}

// Запрос обычным языком в фильтры, без облака
static class QueryParser
{
    static readonly string[] Stop =
    {
        "покажи", "показать", "найди", "найти", "найдите", "покажите", "ищу", "где", "какие", "какой", "какая", "каким",
        "который", "которые", "которую", "которых", "что", "я", "мне", "мой", "мои", "моё", "мое", "моих", "мы",
        "на", "в", "во", "за", "с", "со", "по", "и", "или", "из", "к", "у", "от", "до", "о", "об", "про", "для",
        "файл", "файлы", "файлов", "файла", "файлик", "документ", "документы", "документов", "документа",
        "все", "всё", "весь", "это", "этот", "эти", "тот", "те", "был", "была", "были", "было", "есть",
        "недавно", "последние", "последний", "прошлой", "прошлом", "прошлую", "этой", "этом", "эту",
        "неделе", "неделю", "недели", "месяце", "месяц", "году", "год", "дня", "дней", "день",
        "обсуждается", "упоминается", "говорится", "написано", "содержит", "информация", "информацией",
        "диск", "диске", "диска", "папке", "папки", "папку", "please", "show", "find"
    };

    static readonly (string[] Keys, string[] Exts, string Name)[] Types =
    {
        (new[] { "pdf", "пдф" }, new[] { ".pdf" }, "PDF"),
        (new[] { "excel", "эксел", "таблиц", "xlsx", "xls", "csv" }, new[] { ".xlsx", ".xls", ".csv", ".ods" }, "таблицы"),
        (new[] { "word", "ворд", "docx" }, new[] { ".docx", ".doc", ".rtf", ".odt" }, "Word"),
        (new[] { "презентац", "powerpoint", "pptx", "слайд" }, new[] { ".pptx", ".ppt", ".odp" }, "презентации"),
        (new[] { "фото", "картин", "изображ", "скрин", "снимк", "фотк" }, FileTypes.Images, "картинки"),
        (new[] { "видео", "фильм", "ролик", "запис" }, FileTypes.Video, "видео"),
        (new[] { "музык", "песн", "аудио", "трек", "mp3" }, FileTypes.Music, "музыка"),
        (new[] { "архив", "zip", "rar" }, FileTypes.Archives, "архивы"),
        (new[] { "установщик", "программ", "exe", "инсталл" }, FileTypes.Installers, "программы"),
        (new[] { "текстов", "txt", "заметк" }, new[] { ".txt", ".md" }, "текст"),
        (new[] { "исходник", "скрипт" }, new[] { ".cs", ".ts", ".tsx", ".js", ".py", ".json", ".xml", ".sql" }, "код")
    };

    static readonly (string[] Keys, string Kind)[] Kinds =
    {
        (new[] { "скачал", "скачан", "скачив", "загрузил", "загружен", "загружал" }, "download"),
        (new[] { "изменял", "изменил", "изменен", "изменён", "редактир", "правил", "менял", "сохранял", "сохранил", "дописывал" }, "change"),
        (new[] { "перемещ", "перенос", "перенёс", "перенес", "переложил", "двигал" }, "move"),
        (new[] { "удалил", "удалял", "удален", "удалён", "стер", "стёр" }, "delete"),
        (new[] { "открыв", "открыл", "смотрел", "просматр", "читал", "запускал" }, "open"),
        (new[] { "создал", "создан", "создав", "появил", "новые" }, "create"),
        (new[] { "переимен" }, "rename")
    };

    static readonly string[] Months = { "январ", "феврал", "март", "апрел", "ма", "июн", "июл", "август", "сентябр", "октябр", "ноябр", "декабр" };

    public static ParsedQuery Parse(string text)
    {
        var q = new ParsedQuery();
        string s = " " + text.ToLowerInvariant().Replace('ё', 'е') + " ";
        s = Regex.Replace(s, "[«»\"?!,.;]", " ");
        var today = DateTime.Today;

        // Период
        void Period(DateTime from, DateTime to, string name)
        {
            q.From = from;
            q.To = to;
            q.PeriodName = name;
        }
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var month = new DateTime(today.Year, today.Month, 1);
        Match m;
        if (s.Contains(" позавчера "))
            Period(today.AddDays(-2), today.AddDays(-1), "позавчера");
        else if (s.Contains(" вчера "))
            Period(today.AddDays(-1), today, "вчера");
        else if (s.Contains(" сегодня "))
            Period(today, today.AddDays(1), "сегодня");
        else if (s.Contains("прошлой неделе") || s.Contains("прошлую неделю"))
            Period(monday.AddDays(-7), monday, "на прошлой неделе");
        else if (s.Contains("этой неделе") || s.Contains("эту неделю"))
            Period(monday, today.AddDays(1), "на этой неделе");
        else if (s.Contains("прошлом месяце") || s.Contains("прошлый месяц"))
            Period(month.AddMonths(-1), month, "в прошлом месяце");
        else if (s.Contains("этом месяце") || s.Contains("этот месяц"))
            Period(month, today.AddDays(1), "в этом месяце");
        else if (s.Contains("прошлом году") || s.Contains("прошлый год"))
            Period(new DateTime(today.Year - 1, 1, 1), new DateTime(today.Year, 1, 1), "в прошлом году");
        else if (s.Contains("этом году"))
            Period(new DateTime(today.Year, 1, 1), today.AddDays(1), "в этом году");
        else if ((m = Regex.Match(s, @"(\d+)\s+(дн|день|недел|месяц)")).Success)
        {
            int n = int.Parse(m.Groups[1].Value);
            int days = m.Groups[2].Value.StartsWith("недел") ? n * 7 : m.Groups[2].Value.StartsWith("месяц") ? n * 30 : n;
            Period(today.AddDays(-days), today.AddDays(1), $"за {days} дн.");
        }
        else if (s.Contains(" неделю ") || s.Contains(" неделе "))
            Period(today.AddDays(-7), today.AddDays(1), "за неделю");
        else if (s.Contains(" месяц "))
            Period(today.AddDays(-30), today.AddDays(1), "за месяц");
        else if (s.Contains(" недавно ") || s.Contains(" последние "))
            Period(today.AddDays(-7), today.AddDays(1), "недавно");
        else
        {
            for (int i = 0; i < 12; i++)
            {
                // «в марте», «в мае»
                string stem = Months[i];
                var mm = Regex.Match(s, @"\sв\s+(" + stem + (i == 4 ? "[ея]" : "[а-я]*") + @")\s");
                if (!mm.Success)
                    continue;
                int year = i + 1 > today.Month ? today.Year - 1 : today.Year;
                var start = new DateTime(year, i + 1, 1);
                Period(start, start.AddMonths(1), "в " + mm.Groups[1].Value);
                s = s.Replace(mm.Value, " ");
                break;
            }
        }

        // Диск: «диск D», «на D:»
        m = Regex.Match(s, @"диск[а-я]*\s+([a-zа-я])(\s|:)");
        if (!m.Success)
            m = Regex.Match(s, @"\s([a-z]):\\?\s");
        if (m.Success)
        {
            char letter = char.ToUpperInvariant(m.Groups[1].Value[0]);
            // Русская буква вместо латинской
            letter = letter switch { 'С' => 'C', 'Д' => 'D', 'Е' => 'E', 'Ф' => 'F', 'Г' => 'G', _ => letter };
            if (letter >= 'A' && letter <= 'Z')
            {
                q.Drive = letter + ":\\";
                s = s.Remove(m.Index, m.Length).Insert(m.Index, " ");
            }
        }

        // Папка
        if (Regex.IsMatch(s, @"\s(в|из|во)\s+загрузк"))
        {
            q.Folder = ShellIcons.DownloadsFolder();
            q.FolderName = "в Загрузках";
        }
        else if (s.Contains("рабоч") && s.Contains("стол"))
        {
            q.Folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            q.FolderName = "на рабочем столе";
            s = s.Replace("рабочем", " ").Replace("рабочий", " ").Replace("стола", " ").Replace("столе", " ");
        }
        else if (Regex.IsMatch(s, @"\s(в|из)\s+документах"))
        {
            q.Folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            q.FolderName = "в Документах";
            s = s.Replace("документах", " ");
        }

        // Слова: тип, событие или ключевое слово
        var exts = new List<string>();
        var typeNames = new List<string>();
        foreach (string raw in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string w = raw.Trim('-', '\'', '(', ')', ':');
            if (w.Length == 0)
                continue;
            bool used = false;
            foreach (var t in Types)
            {
                if (t.Keys.Any(k => w.StartsWith(k)))
                {
                    exts.AddRange(t.Exts);
                    if (!typeNames.Contains(t.Name))
                        typeNames.Add(t.Name);
                    used = true;
                    break;
                }
            }
            if (!used)
            {
                foreach (var k in Kinds)
                {
                    if (k.Keys.Any(key => w.StartsWith(key)))
                    {
                        q.Kinds.Add(k.Kind);
                        used = true;
                        break;
                    }
                }
            }
            if (used || Stop.Contains(w) || w.StartsWith("загрузк") || IsPeriodWord(w))
                continue;
            if (w.Length >= 2)
                q.Words.Add(w);
        }
        if (exts.Count > 0)
        {
            q.Exts = exts.Distinct().ToArray();
            q.TypeName = string.Join(", ", typeNames);
        }
        // «скачал» — тоже создание в Загрузках
        if (q.Kinds.Contains("download"))
            q.Kinds.Add("create");
        return q;
    }

    static bool IsPeriodWord(string w)
    {
        return w is "сегодня" or "вчера" or "позавчера" or "неделя" or "месяца" or "года" || Regex.IsMatch(w, @"^\d+$")
            || Months.Any(m => w.StartsWith(m) && w.Length > 3);
    }

    // Gemini понимает запрос. Уходит только текст запроса.
    public static async Task<(ParsedQuery Query, string Error)> ParseWithGemini(string text)
    {
        string key = SmartSort.GeminiKey();
        if (key.Length == 0)
            return (null, "Нет ключа Gemini");
        string model = Db.GetSetting("gemini_model", SmartSort.DefaultModel);
        var prompt = new StringBuilder();
        prompt.AppendLine("Преобразуй запрос пользователя к поиску файлов на компьютере в JSON-фильтр. Ничего не придумывай.");
        prompt.AppendLine("Поля: words (массив ключевых слов для поиска в имени и тексте, в исходной форме), exts (массив расширений вида \".pdf\"),");
        prompt.AppendLine("kinds (массив из: open, create, download, change, move, rename, delete; только если речь о действии с файлом),");
        prompt.AppendLine("from и to (даты yyyy-MM-dd, to не включительно), drive (буква диска или null), folder (downloads, desktop, documents или null).");
        prompt.AppendLine("Сегодня " + DateTime.Today.ToString("yyyy-MM-dd") + ", " + DateTime.Today.ToString("dddd") + ".");
        prompt.AppendLine("Запрос: " + text);

        string body = JsonSerializer.Serialize(new
        {
            contents = new[] { new { parts = new[] { new { text = prompt.ToString() } } } },
            generationConfig = new { responseMimeType = "application/json", temperature = 0 }
        });
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            var request = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent");
            request.Headers.Add("x-goog-api-key", key);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await http.SendAsync(request);
            string json = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                return (null, "Gemini ответил ошибкой, " + (int)response.StatusCode);

            using var doc = JsonDocument.Parse(json);
            string answer = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
            using var result = JsonDocument.Parse(answer);
            var root = result.RootElement;
            var q = new ParsedQuery { ByAi = true };
            if (root.TryGetProperty("words", out var words) && words.ValueKind == JsonValueKind.Array)
                q.Words = words.EnumerateArray().Select(w => w.GetString()?.ToLowerInvariant()).Where(w => !string.IsNullOrWhiteSpace(w)).ToList();
            if (root.TryGetProperty("exts", out var exts) && exts.ValueKind == JsonValueKind.Array)
            {
                var list = exts.EnumerateArray().Select(e => e.GetString()?.ToLowerInvariant()).Where(e => e != null && e.StartsWith('.')).ToArray();
                if (list.Length > 0)
                {
                    q.Exts = list;
                    q.TypeName = string.Join(", ", list);
                }
            }
            if (root.TryGetProperty("kinds", out var kinds) && kinds.ValueKind == JsonValueKind.Array)
            {
                foreach (var k in kinds.EnumerateArray())
                {
                    string kind = k.GetString();
                    if (ActivityLog.KindName(kind) != kind)
                        q.Kinds.Add(kind);
                }
                if (q.Kinds.Contains("download"))
                    q.Kinds.Add("create");
            }
            if (root.TryGetProperty("from", out var from) && DateTime.TryParse(from.GetString(), out var f))
                q.From = f;
            if (root.TryGetProperty("to", out var to) && DateTime.TryParse(to.GetString(), out var t))
                q.To = t;
            if (q.From != null)
                q.PeriodName = q.From.Value.ToString("d MMM") + (q.To != null ? " – " + q.To.Value.AddDays(-1).ToString("d MMM") : "");
            if (root.TryGetProperty("drive", out var drive) && drive.ValueKind == JsonValueKind.String && drive.GetString().Length > 0)
                q.Drive = char.ToUpperInvariant(drive.GetString()[0]) + ":\\";
            if (root.TryGetProperty("folder", out var folder) && folder.ValueKind == JsonValueKind.String)
            {
                switch (folder.GetString())
                {
                    case "downloads": q.Folder = ShellIcons.DownloadsFolder(); q.FolderName = "в Загрузках"; break;
                    case "desktop": q.Folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); q.FolderName = "на рабочем столе"; break;
                    case "documents": q.Folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); q.FolderName = "в Документах"; break;
                }
            }
            return (q, null);
        }
        catch (Exception ex)
        {
            return (null, "Gemini недоступен: " + ex.Message);
        }
    }

    // Режим ИИ: off / local / cloud
    public static string AiMode => Db.GetSetting("ai_mode", "local");
}
