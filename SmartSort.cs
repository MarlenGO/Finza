using System.Text;
using System.Text.Json;

namespace Finza;

// Категория и её признаки
class SortRule
{
    public string Name;
    public List<string> Words = new();
}

// Куда пойдёт файл и почему
class SortPlan
{
    public string Path;
    public string Category;
    public string Reason;
    public string Source;   // сайт, откуда скачан
    public bool Skip;       // снята галочка
}

// Раскладка по смыслу: правила + сайт-источник + Gemini
static class SmartSort
{
    public const string Other = "Прочее";

    public const string DefaultRules =
        "Торренты: .torrent, rutracker, rutor, nnmclub, kinozal, torrent\r\n" +
        "Работа: договор, счёт, счет, акт, отчёт, отчет, приказ, invoice, contract\r\n" +
        "Учёба: урок, лекция, курс, задание, сынып, конспект, физика, математика\r\n" +
        "Скриншоты: screenshot, screen_, снимок экрана, скриншот\r\n" +
        "WhatsApp: whatsapp\r\n" +
        "Telegram: telegram, photo_, video_\r\n" +
        "Установщики: .exe, .msi, setup, installer\r\n" +
        "Документы: .pdf, .doc, .docx, .xls, .xlsx, .ppt, .pptx, .txt, .rtf\r\n" +
        "Картинки: .jpg, .jpeg, .png, .webp, .heic, .gif\r\n" +
        "Видео: .mp4, .mkv, .mov, .avi\r\n" +
        "Музыка: .mp3, .flac, .wav, .m4a\r\n" +
        "Архивы: .zip, .rar, .7z";

    public const string DefaultModel = "gemini-flash-latest";

    // Ярлыки и системное не трогаем
    static readonly string[] Skip = { ".lnk", ".url", ".ini", ".tmp", ".crdownload", ".part" };

    public static string RulesText => Db.GetSetting("sort_rules", DefaultRules);

    // «Название: слово, .расширение, сайт»
    public static List<SortRule> LoadRules()
    {
        var rules = new List<SortRule>();
        foreach (string line in RulesText.Split('\n'))
        {
            int colon = line.IndexOf(':');
            if (colon <= 0)
                continue;
            var rule = new SortRule { Name = line[..colon].Trim() };
            rule.Words = line[(colon + 1)..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(w => w.ToLowerInvariant())
                .ToList();
            if (rule.Name.Length > 0)
                rules.Add(rule);
        }
        return rules;
    }

    // Откуда скачан: метка Zone.Identifier
    public static (string Host, string Urls) SourceOf(string path)
    {
        try
        {
            string zone = File.ReadAllText(path + ":Zone.Identifier");
            string host = null;
            string urls = "";
            foreach (string raw in zone.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq < 0)
                    continue;
                string key = line[..eq];
                string value = line[(eq + 1)..];
                if (key != "HostUrl" && key != "ReferrerUrl")
                    continue;
                urls += " " + value.ToLowerInvariant();
                // Страница важнее прямой ссылки
                if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Host.Length > 0 && (host == null || key == "ReferrerUrl"))
                    host = uri.Host.StartsWith("www.") ? uri.Host[4..] : uri.Host;
            }
            return (host, urls);
        }
        catch
        {
            return (null, "");
        }
    }

    public static bool ShouldSkip(FileInfo info)
    {
        return (info.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || Skip.Contains(info.Extension.ToLowerInvariant());
    }

    public static List<SortPlan> MakePlan(string folder, List<SortRule> rules)
    {
        var plans = new List<SortPlan>();
        foreach (var info in new DirectoryInfo(folder).EnumerateFiles())
        {
            if (!ShouldSkip(info))
                plans.Add(Classify(info.FullName, rules));
        }
        return plans;
    }

    // Категория одного файла по правилам
    public static SortPlan Classify(string path, List<SortRule> rules)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        var (host, urls) = SourceOf(path);
        string name = Path.GetFileName(path).ToLowerInvariant();
        var plan = new SortPlan { Path = path, Category = Other, Reason = "не подошло ни одно правило", Source = host };

        foreach (var rule in rules)
        {
            string reason = null;
            foreach (string word in rule.Words)
            {
                if (word.StartsWith('.'))
                {
                    if (ext == word)
                        reason = "тип " + word;
                }
                else if (name.Contains(word))
                    reason = $"в имени «{word}»";
                else if (urls.Contains(word))
                    reason = "скачан с " + host;
                if (reason != null)
                    break;
            }
            if (reason != null)
            {
                plan.Category = rule.Name;
                plan.Reason = reason;
                return plan;
            }
        }

        // Своё правило не нашлось
        if (name.StartsWith("~$") || ext is ".tmp" or ".bak" or ".old")
        {
            plan.Category = "Временные";
            plan.Reason = "временный файл";
        }
        return plan;
    }

    public static bool GeminiEnabled => Db.GetSetting("gemini_on") == "1" && GeminiKey().Length > 0;

    public static string GeminiKey()
    {
        string stored = Db.GetSetting("gemini_key");
        if (string.IsNullOrEmpty(stored))
            return "";
        try
        {
            return Vault.Decrypt(Convert.FromBase64String(stored));
        }
        catch
        {
            return "";
        }
    }

    public static void SaveGeminiKey(string key)
    {
        Db.SetSetting("gemini_key", key.Length == 0 ? "" : Convert.ToBase64String(Vault.Encrypt(key)));
    }

    // Непонятные файлы — спросить Gemini. Уходят только имена и сайты.
    public static async Task<string> AskGemini(List<SortPlan> plans, List<SortRule> rules)
    {
        var unknown = plans.Where(p => p.Category == Other).ToList();
        if (unknown.Count == 0)
            return null;

        string key = GeminiKey();
        string model = Db.GetSetting("gemini_model", DefaultModel);
        var names = rules.Select(r => r.Name).Append(Other).ToList();

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        foreach (var batch in unknown.Chunk(150))
        {
            var prompt = new StringBuilder();
            prompt.AppendLine("Разложи файлы из папки «Загрузки» по категориям пользователя.");
            prompt.AppendLine("Категории (после двоеточия — подсказки):");
            foreach (var rule in rules)
                prompt.AppendLine($"- {rule.Name}: {string.Join(", ", rule.Words)}");
            prompt.AppendLine($"- {Other}: если ничего не подходит");
            prompt.AppendLine("Ответь только JSON-объектом: ключ — номер файла, значение — точное название категории.");
            prompt.AppendLine("Файлы:");
            for (int i = 0; i < batch.Length; i++)
            {
                string source = batch[i].Source != null ? " (скачан с " + batch[i].Source + ")" : "";
                prompt.AppendLine($"{i}: {Path.GetFileName(batch[i].Path)}{source}");
            }

            string body = JsonSerializer.Serialize(new
            {
                contents = new[] { new { parts = new[] { new { text = prompt.ToString() } } } },
                generationConfig = new { responseMimeType = "application/json", temperature = 0 }
            });
            var request = new HttpRequestMessage(HttpMethod.Post,
                $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent");
            request.Headers.Add("x-goog-api-key", key);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

            string json;
            try
            {
                using var response = await http.SendAsync(request);
                json = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                    return "Gemini ответил ошибкой: " + ErrorText(json, (int)response.StatusCode);
            }
            catch (Exception ex)
            {
                return "Не удалось связаться с Gemini: " + ex.Message;
            }

            try
            {
                using var doc = JsonDocument.Parse(json);
                string answer = doc.RootElement.GetProperty("candidates")[0].GetProperty("content")
                    .GetProperty("parts")[0].GetProperty("text").GetString();
                using var result = JsonDocument.Parse(answer);
                foreach (var pair in result.RootElement.EnumerateObject())
                {
                    if (!int.TryParse(pair.Name, out int index) || index < 0 || index >= batch.Length)
                        continue;
                    string category = pair.Value.GetString();
                    if (category != Other && names.Contains(category))
                    {
                        batch[index].Category = category;
                        batch[index].Reason = "подсказал Gemini";
                    }
                }
            }
            catch
            {
                return "Gemini ответил непонятно — попробуйте ещё раз.";
            }
        }
        return null;
    }

    static string ErrorText(string json, int status)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("error").GetProperty("message").GetString();
        }
        catch
        {
            return "код " + status;
        }
    }
}
