using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Finza;

// Текст из документов без сторонних библиотек
static class TextExtract
{
    public const int MaxChars = 400_000;

    public static readonly string[] PlainExts =
    {
        ".txt", ".md", ".markdown", ".csv", ".tsv", ".json", ".xml", ".yaml", ".yml", ".ini", ".cfg", ".conf", ".toml", ".log",
        ".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".java", ".kt", ".go", ".rs", ".php", ".rb", ".c", ".cpp", ".h", ".hpp",
        ".sql", ".html", ".htm", ".css", ".scss", ".ps1", ".bat", ".cmd", ".sh", ".rtf", ".srt", ".tex", ".csproj", ".sln", ".props"
    };
    public static readonly string[] OfficeExts = { ".docx", ".xlsx", ".pptx", ".odt", ".ods", ".odp" };
    public static readonly string[] All = PlainExts.Concat(OfficeExts).Append(".pdf").ToArray();

    public static bool Supports(string ext) => All.Contains(ext);

    public static string Extract(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".pdf")
            return Pdf(path);
        if (ext == ".docx")
            return ZipXml(path, e => e == "word/document.xml" || e.StartsWith("word/header") || e.StartsWith("word/footer"), "p");
        if (ext == ".pptx")
            return ZipXml(path, e => e.StartsWith("ppt/slides/slide") || e.StartsWith("ppt/notesSlides/"), "p");
        if (ext == ".xlsx")
            return ZipXml(path, e => e == "xl/sharedStrings.xml" || e.StartsWith("xl/worksheets/sheet"), "si", "c");
        if (ext is ".odt" or ".ods" or ".odp")
            return ZipXml(path, e => e == "content.xml", "p");
        string text = Plain(path);
        if (ext is ".html" or ".htm" or ".xml" or ".rtf")
            text = Regex.Replace(text, ext == ".rtf" ? @"\\[a-z]+-?\d* ?|[{}]" : "<[^>]+>", " ");
        return text;
    }

    // UTF-8, иначе 1251
    static string Plain(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var buffer = new byte[Math.Min(stream.Length, MaxChars * 2L)];
        int read = stream.Read(buffer, 0, buffer.Length);
        string text;
        if (read >= 2 && buffer[0] == 0xFF && buffer[1] == 0xFE)
            text = Encoding.Unicode.GetString(buffer, 2, read - 2);
        else
        {
            text = new UTF8Encoding(false, false).GetString(buffer, 0, read);
            if (text.Contains('\uFFFD'))
                text = Encoding.GetEncoding(1251).GetString(buffer, 0, read);
        }
        return text.Length > MaxChars ? text[..MaxChars] : text;
    }

    // Текст из XML внутри zip
    static string ZipXml(string path, Func<string, bool> pick, params string[] breaks)
    {
        var result = new StringBuilder();
        using var zip = ZipFile.OpenRead(path);
        foreach (var entry in zip.Entries.Where(e => e.FullName.EndsWith(".xml") && !e.FullName.Contains("/_rels/") && pick(e.FullName)).OrderBy(e => e.FullName.Length).ThenBy(e => e.FullName))
        {
            using var stream = entry.Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Text || reader.NodeType == XmlNodeType.CDATA)
                    result.Append(reader.Value);
                else if (reader.NodeType == XmlNodeType.EndElement && breaks.Contains(reader.LocalName))
                    result.Append('\n');
                else if (reader.NodeType == XmlNodeType.Element && reader.LocalName is "tab" or "br")
                    result.Append(' ');
                if (result.Length > MaxChars)
                    return result.ToString();
            }
            result.Append('\n');
        }
        return result.ToString();
    }

    // ---- PDF: сжатые потоки, Tj/TJ, ToUnicode ----

    static string Pdf(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        string raw = Encoding.Latin1.GetString(data);
        var streams = new List<string>();
        var maps = new Dictionary<int, string>();
        int pos = 0;
        while (true)
        {
            int start = raw.IndexOf("stream", pos, StringComparison.Ordinal);
            if (start < 0)
                break;
            // Не «endstream»
            if (start >= 3 && raw.Substring(start - 3, 3) == "end")
            {
                pos = start + 6;
                continue;
            }
            int dictStart = raw.LastIndexOf("<<", start, Math.Min(start, 4000), StringComparison.Ordinal);
            string dict = dictStart >= 0 ? raw.Substring(dictStart, start - dictStart) : "";
            int body = start + 6;
            if (body < raw.Length && raw[body] == '\r') body++;
            if (body < raw.Length && raw[body] == '\n') body++;
            int end = raw.IndexOf("endstream", body, StringComparison.Ordinal);
            if (end < 0)
                break;
            pos = end + 9;
            if (dict.Contains("/Image") || dict.Contains("/FontFile") || dict.Contains("/DCTDecode"))
                continue;

            byte[] bytes = data.AsSpan(body, end - body).ToArray();
            string content;
            if (dict.Contains("/FlateDecode"))
            {
                try
                {
                    using var zs = new ZLibStream(new MemoryStream(bytes), CompressionMode.Decompress);
                    using var ms = new MemoryStream();
                    zs.CopyTo(ms);
                    content = Encoding.Latin1.GetString(ms.ToArray());
                }
                catch
                {
                    continue;
                }
            }
            else if (dict.Contains("/Filter"))
                continue;
            else
                content = Encoding.Latin1.GetString(bytes);

            if (content.Contains("beginbfchar") || content.Contains("beginbfrange"))
                ReadCMap(content, maps);
            else if (content.Contains("Tj") || content.Contains("TJ") || content.Contains("'"))
                streams.Add(content);
            if (streams.Sum(s => s.Length) > 20_000_000)
                break;
        }

        var result = new StringBuilder();
        foreach (string s in streams)
        {
            ReadText(s, maps, result);
            if (result.Length > MaxChars)
                break;
        }
        return result.ToString();
    }

    // Карта кодов в Unicode
    static void ReadCMap(string cmap, Dictionary<int, string> maps)
    {
        foreach (Match block in Regex.Matches(cmap, @"beginbfchar(.*?)endbfchar", RegexOptions.Singleline))
        {
            foreach (Match m in Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                maps[Convert.ToInt32(m.Groups[1].Value, 16)] = HexToUnicode(m.Groups[2].Value);
        }
        foreach (Match block in Regex.Matches(cmap, @"beginbfrange(.*?)endbfrange", RegexOptions.Singleline))
        {
            foreach (Match m in Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
            {
                int from = Convert.ToInt32(m.Groups[1].Value, 16), to = Convert.ToInt32(m.Groups[2].Value, 16);
                int dst = Convert.ToInt32(m.Groups[3].Value.Length > 4 ? m.Groups[3].Value[..4] : m.Groups[3].Value, 16);
                for (int c = from; c <= to && c - from < 5000; c++)
                    maps[c] = char.ConvertFromUtf32(Math.Clamp(dst + c - from, 0, 0x10FFFF));
            }
        }
    }

    static string HexToUnicode(string hex)
    {
        var sb = new StringBuilder();
        for (int i = 0; i + 4 <= hex.Length; i += 4)
            sb.Append((char)Convert.ToInt32(hex.Substring(i, 4), 16));
        if (hex.Length == 2)
            sb.Append((char)Convert.ToInt32(hex, 16));
        return sb.ToString();
    }

    // Строки из операторов показа текста
    static void ReadText(string s, Dictionary<int, string> maps, StringBuilder result)
    {
        int i = 0;
        var line = new StringBuilder();
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '(')
            {
                line.Append(DecodeLiteral(s, ref i, maps));
                continue;
            }
            if (c == '<' && i + 1 < s.Length && s[i + 1] != '<')
            {
                int end = s.IndexOf('>', i);
                if (end < 0)
                    break;
                line.Append(DecodeHex(s.Substring(i + 1, end - i - 1), maps));
                i = end + 1;
                continue;
            }
            // Новая строка текста
            if ((c == 'T' && i + 1 < s.Length && (s[i + 1] == '*' || s[i + 1] == 'd' || s[i + 1] == 'D')) || (c == 'E' && i + 1 < s.Length && s[i + 1] == 'T'))
            {
                if (line.Length > 0)
                {
                    result.Append(line).Append('\n');
                    line.Clear();
                }
            }
            i++;
        }
        if (line.Length > 0)
            result.Append(line).Append('\n');
    }

    static string DecodeLiteral(string s, ref int i, Dictionary<int, string> maps)
    {
        var bytes = new List<int>();
        int depth = 0;
        i++;
        while (i < s.Length)
        {
            char c = s[i++];
            if (c == '\\' && i < s.Length)
            {
                char n = s[i++];
                switch (n)
                {
                    case 'n': bytes.Add('\n'); break;
                    case 'r': bytes.Add('\r'); break;
                    case 't': bytes.Add('\t'); break;
                    case 'b': case 'f': break;
                    case '\r': case '\n': break;
                    default:
                        if (n >= '0' && n <= '7')
                        {
                            int v = n - '0';
                            for (int k = 0; k < 2 && i < s.Length && s[i] >= '0' && s[i] <= '7'; k++)
                                v = v * 8 + (s[i++] - '0');
                            bytes.Add(v & 0xFF);
                        }
                        else
                            bytes.Add(n);
                        break;
                }
                continue;
            }
            if (c == '(')
                depth++;
            else if (c == ')')
            {
                if (depth == 0)
                    break;
                depth--;
            }
            bytes.Add(c);
        }
        return Map(bytes, maps);
    }

    static string DecodeHex(string hex, Dictionary<int, string> maps)
    {
        hex = Regex.Replace(hex, @"\s", "");
        var bytes = new List<int>();
        for (int k = 0; k + 1 < hex.Length; k += 2)
        {
            if (int.TryParse(hex.AsSpan(k, 2), System.Globalization.NumberStyles.HexNumber, null, out int b))
                bytes.Add(b);
        }
        return Map(bytes, maps);
    }

    // Двухбайтовые коды, если есть карта
    static string Map(List<int> bytes, Dictionary<int, string> maps)
    {
        var sb = new StringBuilder();
        if (maps.Count > 0 && bytes.Count % 2 == 0 && bytes.Count > 0)
        {
            bool all = true;
            for (int k = 0; k + 1 < bytes.Count; k += 2)
            {
                if (!maps.TryGetValue(bytes[k] * 256 + bytes[k + 1], out string ch))
                {
                    all = false;
                    break;
                }
                sb.Append(ch);
            }
            if (all)
                return sb.ToString();
            sb.Clear();
        }
        foreach (int b in bytes)
            sb.Append(maps.TryGetValue(b, out string ch) ? ch : b >= 32 ? Encoding.Latin1.GetString(new[] { (byte)b }) : " ");
        return sb.ToString();
    }
}
