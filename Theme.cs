using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Finza;

// Дизайн-система Finza: цвета, шрифты, сетка, элементы
static class Theme
{
    // Тема: system / light / dark
    public static readonly bool Dark = DetectDark();

    // Масштаб экрана, 1.0 = 96 dpi
    public static readonly float Scale = DetectScale();

    public static int S(int px) => (int)Math.Round(px * Scale);

    // Поверхности: различаются яркостью
    public static readonly Color Sidebar = Pick(243, 243, 243, 32, 32, 32);
    public static readonly Color Background = Pick(250, 250, 250, 39, 39, 39);
    public static readonly Color Surface = Pick(255, 255, 255, 45, 45, 45);
    public static readonly Color Field = Pick(255, 255, 255, 52, 52, 52);
    public static readonly Color Fill = Pick(237, 237, 237, 55, 55, 55);
    public static readonly Color FieldOnCard = Fill;

    // Линии
    public static readonly Color Border = Pick(222, 222, 222, 62, 62, 62);
    public static readonly Color Separator = Pick(234, 234, 234, 52, 52, 52);
    public static readonly Color FieldBottom = Pick(176, 176, 176, 120, 120, 120);
    public static readonly Color WindowEdge = Pick(200, 200, 200, 70, 70, 70);

    // Состояния
    public static readonly Color Hover = Pick(243, 243, 243, 47, 47, 47);
    public static readonly Color Pressed = Pick(230, 230, 230, 58, 58, 58);
    public static readonly Color Selection = Pick(234, 234, 234, 56, 56, 56);
    public static readonly Color SidebarHover = Pick(234, 234, 234, 41, 41, 41);
    public static readonly Color SidebarSelected = Pick(228, 228, 228, 47, 47, 47);
    public static readonly Color ButtonHover = Pick(246, 246, 246, 58, 58, 58);

    // Текст
    public static readonly Color Text = Pick(27, 27, 27, 240, 240, 240);
    public static readonly Color SecondaryText = Pick(78, 78, 78, 200, 200, 200);
    public static readonly Color Muted = Pick(112, 112, 112, 155, 155, 155);
    public static readonly Color Disabled = Pick(165, 165, 165, 105, 105, 105);

    // Единственный акцент
    public static readonly Color Accent = Pick(0, 95, 184, 96, 170, 245);
    public static readonly Color AccentHover = Pick(0, 84, 166, 112, 182, 250);
    public static readonly Color AccentPressed = Pick(0, 72, 145, 82, 150, 220);
    public static readonly Color AccentDark = AccentHover;
    public static readonly Color AccentLight = Pick(222, 234, 248, 36, 56, 80);
    public static readonly Color OnAccent = Pick(255, 255, 255, 12, 22, 34);

    // Статусы, спокойные
    public static readonly Color Danger = Pick(190, 40, 28, 255, 153, 154);
    public static readonly Color DangerLight = Pick(252, 234, 233, 64, 40, 40);
    public static readonly Color Success = Pick(16, 124, 16, 108, 203, 95);
    public static readonly Color WarningText = Pick(150, 88, 0, 240, 190, 90);
    public static readonly Color Warning = Pick(255, 244, 214, 66, 54, 28);

    // Цвета только для карты места
    public static readonly Color Green = Pick(58, 138, 98, 64, 140, 104);
    public static readonly Color Orange = Pick(196, 122, 44, 190, 120, 48);
    public static readonly Color Purple = Pick(126, 98, 178, 128, 102, 178);
    public static readonly Color Indigo = Pick(78, 102, 170, 84, 108, 172);
    public static readonly Color Teal = Pick(52, 132, 150, 56, 134, 150);
    public static readonly Color Pink = Pick(184, 88, 120, 176, 88, 118);
    public static readonly Color Brown = Pick(140, 112, 82, 136, 110, 82);
    public static readonly Color Gray = Pick(128, 128, 128, 104, 104, 104);

    public static readonly Color Thumb = Pick(60, 60, 60, 230, 230, 230);
    public static readonly Color Handle = Pick(190, 190, 190, 96, 96, 96);

    static Color Pick(int r, int g, int b, int dr, int dg, int db)
    {
        return Dark ? Color.FromArgb(dr, dg, db) : Color.FromArgb(r, g, b);
    }

    static bool DetectDark()
    {
        string mode = "system";
        try { mode = Db.GetSetting("theme", "system"); } catch { }
        // FINZA_THEME — для проверки
        mode = Environment.GetEnvironmentVariable("FINZA_THEME") ?? mode;
        if (mode == "dark")
            return true;
        if (mode == "light")
            return false;
        // Как в Windows
        var value = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
        return value is int light && light == 0;
    }

    static float DetectScale()
    {
        // Для проверки DPI
        if (float.TryParse(Environment.GetEnvironmentVariable("FINZA_SCALE"), NumberStyles.Float, CultureInfo.InvariantCulture, out float forced) && forced >= 1 && forced <= 3)
            return forced;
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96f;
    }

    // Шрифты: Segoe UI Variable в Windows 11, иначе Segoe UI
    static readonly HashSet<string> Installed = LoadFonts();
    static readonly string TextFamily = Installed.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
    static readonly string SemiFamily = Installed.Contains("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold"
        : Installed.Contains("Segoe UI Semibold") ? "Segoe UI Semibold" : null;
    static readonly string DisplayFamily = Installed.Contains("Segoe UI Variable Display Semibold") ? "Segoe UI Variable Display Semibold" : SemiFamily;
    static readonly string IconFamily = Installed.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    static readonly string MonoFamily = Installed.Contains("Cascadia Mono") ? "Cascadia Mono" : "Consolas";

    public static readonly Font Base = Px(TextFamily, 14);
    public static readonly Font Small = Px(TextFamily, 12);
    public static readonly Font Bold = Semi(SemiFamily, 14);
    public static readonly Font SmallBold = Semi(SemiFamily, 12);
    public static readonly Font Headline = Semi(SemiFamily, 16);
    public static readonly Font Title = Semi(DisplayFamily, 20);
    public static readonly Font Large = Px(TextFamily, 18);
    public static readonly Font Mono = Px(MonoFamily, 13);
    public static readonly Font Icons = Px(IconFamily, 16);
    public static readonly Font IconsSmall = Px(IconFamily, 12);
    public static readonly Font IconsLarge = Px(IconFamily, 32);

    static Font Px(string family, float size, FontStyle style = FontStyle.Regular)
    {
        return new Font(family, size * Scale, style, GraphicsUnit.Pixel);
    }

    static Font Semi(string family, float size)
    {
        return family != null ? Px(family, size) : Px(TextFamily, size, FontStyle.Bold);
    }

    static HashSet<string> LoadFonts()
    {
        using var fonts = new System.Drawing.Text.InstalledFontCollection();
        return new HashSet<string>(fonts.Families.Select(f => f.Name));
    }

    // Значки: один набор, одна толщина
    public const string GlyphSearch = "";
    public const string GlyphPhoto = "";
    public const string GlyphBroom = "";
    public const string GlyphHistory = "";
    public const string GlyphVault = "";
    public const string GlyphKey = "";
    public const string GlyphCode = "";
    public const string GlyphTemplate = "";
    public const string GlyphFile = "";
    public const string GlyphFolder = "";
    public const string GlyphCopy = "";
    public const string GlyphEye = "";
    public const string GlyphAdd = "";
    public const string GlyphEdit = "";
    public const string GlyphDelete = "";
    public const string GlyphRefresh = "";
    public const string GlyphSettings = "";
    public const string GlyphUndo = "";
    public const string GlyphOpen = "";
    public const string GlyphSmart = "";
    public const string GlyphRules = "";
    public const string GlyphActivity = "";
    public const string GlyphInbox = "";
    public const string GlyphDrive = "";
    public const string GlyphStar = "";
    public const string GlyphUp = "";
    public const string GlyphBack = "";
    public const string GlyphPreview = "";
    public const string GlyphChevronDown = "";
    public const string GlyphChevronUp = "";
    public const string GlyphClose = "";
    public const string GlyphMore = "";
    public const string GlyphCheck = "";
    public const string GlyphInfo = "";
    public const string GlyphWarning = "";
    public const string GlyphFilter = "";
    public const string GlyphDownload = "";

    // Единая сетка размеров
    public static readonly int ControlHeight = S(32);
    public static readonly int Gap = S(8);
    public static readonly int RowGap = S(12);
    public static readonly int HeaderHeight = S(52);
    public static readonly int PagePadding = S(24);
    public static readonly int RowHeight = S(48);
    public static readonly int Radius = S(4);
    public static readonly int CardRadius = S(6);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

    [StructLayout(LayoutKind.Sequential)]
    struct LVGROUPMETRICS
    {
        public int cbSize;
        public uint mask;
        public uint Left, Top, Right, Bottom;
        public int crLeft, crTop, crRight, crBottom, crHeader, crFooter;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LVHITTESTINFO
    {
        public Point pt;
        public int flags, iItem, iSubItem, iGroup;
    }

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, ref LVGROUPMETRICS l);
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, ref LVHITTESTINFO l);

    // Состояние таблицы: наведение, подсветка, сортировка
    public class ListState
    {
        public int Hot = -1;
        public string[] Words = Array.Empty<string>();
        public int[] Columns = { 0 };
        public int SortColumn = -1;
        public bool SortDesc;
    }

    static readonly Dictionary<ListView, ListState> states = new();

    public static ListState State(ListView list)
    {
        if (!states.TryGetValue(list, out var state))
            states[list] = state = new ListState();
        return state;
    }

    // Подсветить слова запроса в колонках
    public static void SetHighlight(ListView list, IEnumerable<string> words, params int[] columns)
    {
        var state = State(list);
        state.Words = words?.Where(w => w.Length > 0).ToArray() ?? Array.Empty<string>();
        state.Columns = columns.Length > 0 ? columns : new[] { 0 };
        list.Invalidate();
    }

    public static void SetSort(ListView list, int column, bool desc)
    {
        var state = State(list);
        state.SortColumn = column;
        state.SortDesc = desc;
        list.Invalidate();
    }

    static int RowCount(ListView list) => list.VirtualMode ? list.VirtualListSize : list.Items.Count;

    static void InvalidateRow(ListView list, int index)
    {
        if (index >= 0 && index < RowCount(list))
            list.Invalidate(list.GetItemRect(index));
    }

    // Таблица: строки без линий, мягкое выделение с меткой
    public static void StyleList(ListView list)
    {
        list.BorderStyle = BorderStyle.None;
        list.Font = Base;
        list.BackColor = Background;
        list.ForeColor = Text;
        list.FullRowSelect = true;
        list.OwnerDraw = true;
        DoubleBuffer(list);
        var state = State(list);
        list.HandleCreated += (s, e) =>
        {
            SetWindowTheme(list.Handle, "", "");
            // Заголовки групп цветом текста
            var metrics = new LVGROUPMETRICS { cbSize = Marshal.SizeOf<LVGROUPMETRICS>(), mask = 4, crHeader = ColorTranslator.ToWin32(SecondaryText) };
            SendMessage(list.Handle, 0x109B, IntPtr.Zero, ref metrics);
        };
        list.GotFocus += (s, e) => list.Invalidate();
        list.LostFocus += (s, e) => list.Invalidate();
        list.ItemChecked += (s, e) => list.Invalidate(e.Item.Bounds);
        list.Resize += (s, e) => FitColumns(list);

        // Наведение на строку
        list.MouseMove += (s, e) =>
        {
            var hit = new LVHITTESTINFO { pt = e.Location };
            int index = (int)SendMessage(list.Handle, 0x1012, IntPtr.Zero, ref hit);
            if (index == state.Hot)
                return;
            InvalidateRow(list, state.Hot);
            state.Hot = index;
            InvalidateRow(list, index);
        };
        list.MouseLeave += (s, e) =>
        {
            InvalidateRow(list, state.Hot);
            state.Hot = -1;
        };

        list.DrawColumnHeader += (s, e) =>
        {
            var g = e.Graphics;
            using (var back = new SolidBrush(Background))
                g.FillRectangle(back, e.Bounds);
            using (var pen = new Pen(Separator))
                g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            bool right = e.Header.TextAlign == HorizontalAlignment.Right;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            int left = TextLeft(list, e.ColumnIndex);
            var rect = new Rectangle(e.Bounds.X + left, e.Bounds.Y, e.Bounds.Width - left - S(12), e.Bounds.Height);
            if (right)
                flags |= TextFormatFlags.Right;
            TextRenderer.DrawText(g, e.Header.Text, Small, rect, Muted, flags);
            if (state.SortColumn == e.ColumnIndex)
            {
                // Стрелка сортировки рядом с названием
                int w = TextRenderer.MeasureText(g, e.Header.Text, Small, Size.Empty, flags).Width;
                int x = right ? rect.Right - w - S(14) : rect.X + w + S(4);
                TextRenderer.DrawText(g, state.SortDesc ? GlyphChevronDown : GlyphChevronUp, IconsSmall,
                    new Rectangle(x, e.Bounds.Y, S(12), e.Bounds.Height), Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            }
        };

        list.DrawItem += (s, e) =>
        {
            if (list.View != View.Details)
                e.DrawDefault = true;
        };

        list.DrawSubItem += (s, e) =>
        {
            var g = e.Graphics;
            bool selected = list.SelectedIndices.Contains(e.ItemIndex);
            bool focused = list.Focused;
            bool hot = state.Hot == e.ItemIndex;
            var cell = e.ColumnIndex == 0 ? new Rectangle(e.Bounds.X, e.Bounds.Y, list.Columns[0].Width, e.Bounds.Height) : e.Bounds;
            var row = list.GetItemRect(e.ItemIndex);
            row = new Rectangle(0, row.Y, Math.Max(row.Right, list.ClientSize.Width), row.Height);

            // Фон строки целиком, в границах ячейки
            g.SetClip(cell);
            using (var back = new SolidBrush(Background))
                g.FillRectangle(back, cell);
            Color? fill = null;
            if (selected)
                fill = Selection;
            else if (e.Item.BackColor != list.BackColor && e.Item.BackColor.A > 0 && e.Item.BackColor != SystemColors.Window)
                fill = e.Item.BackColor;
            else if (hot)
                fill = Hover;
            if (fill != null)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = RoundRect(new Rectangle(row.X + S(4), row.Y + 1, row.Width - S(8) - 1, row.Height - 2), Radius);
                using var brush = new SolidBrush(fill.Value);
                g.FillPath(brush, path);
            }
            if (selected && focused && !list.CheckBoxes && e.ColumnIndex == 0)
            {
                // Метка выбора, как в Windows 11
                int h = S(16);
                using var path = RoundRect(new Rectangle(row.X + S(4), row.Y + (row.Height - h) / 2, S(3), h), S(2));
                using var brush = new SolidBrush(Accent);
                g.FillPath(brush, path);
            }
            g.ResetClip();
            g.SmoothingMode = SmoothingMode.None;

            Color color = e.Item.ForeColor != list.ForeColor ? e.Item.ForeColor
                : !e.Item.UseItemStyleForSubItems && e.SubItem.ForeColor != list.ForeColor && e.SubItem.ForeColor != SystemColors.WindowText ? e.SubItem.ForeColor
                : e.ColumnIndex == 0 ? Text : SecondaryText;

            var rect = cell;
            int x = rect.X + TextLeft(list, e.ColumnIndex);
            if (e.ColumnIndex == 0)
            {
                if (list.CheckBoxes)
                {
                    // Галочка там, где Windows ловит клик
                    int size = S(18);
                    DrawCheck(g, new Rectangle(rect.X + S(8), rect.Y + (rect.Height - size) / 2, size, size), e.Item.Checked);
                }
                var images = list.SmallImageList;
                if (images != null && e.Item.ImageIndex >= 0 && e.Item.ImageIndex < images.Images.Count)
                    images.Draw(g, x - images.ImageSize.Width - S(8), rect.Y + (rect.Height - images.ImageSize.Height) / 2, e.Item.ImageIndex);
            }
            rect = new Rectangle(x, rect.Y, Math.Max(0, rect.Right - x - S(12)), rect.Height);

            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            bool right = list.Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right;
            if (right)
                flags |= TextFormatFlags.Right;
            if (!right && state.Words.Length > 0 && state.Columns.Contains(e.ColumnIndex))
                DrawMatch(g, e.SubItem.Text, rect, state.Words);
            TextRenderer.DrawText(g, e.SubItem.Text, Base, rect, color, flags);
        };
    }

    // Отступ текста в колонке: значок и галочка
    static int TextLeft(ListView list, int column)
    {
        if (column != 0)
            return S(12);
        int left = S(14);
        if (list.CheckBoxes)
            left += S(28);
        if (list.SmallImageList != null)
            left += list.SmallImageList.ImageSize.Width + S(8);
        return left;
    }

    // Фон под совпадением
    public static void DrawMatch(Graphics g, string text, Rectangle rect, string[] words)
    {
        if (string.IsNullOrEmpty(text))
            return;
        int start = -1, length = 0;
        foreach (string w in words)
        {
            int i = text.IndexOf(w, StringComparison.CurrentCultureIgnoreCase);
            if (i >= 0 && (start < 0 || i < start))
            {
                start = i;
                length = w.Length;
            }
        }
        if (start < 0)
            return;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        int before = start == 0 ? 0 : TextRenderer.MeasureText(g, text[..start], Base, Size.Empty, flags).Width;
        int width = TextRenderer.MeasureText(g, text.Substring(start, length), Base, Size.Empty, flags).Width;
        int x = rect.X + before;
        int right = Math.Min(x + width, rect.Right);
        if (x >= rect.Right - S(12) || right <= x)
            return;
        int h = Base.Height + S(2);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundRect(new Rectangle(x - 1, rect.Y + (rect.Height - h) / 2, right - x + 2, h), S(3));
        using var brush = new SolidBrush(AccentLight);
        g.FillPath(brush, path);
        g.SmoothingMode = SmoothingMode.None;
    }

    // Без мигания при перерисовке
    public static void DoubleBuffer(Control control)
    {
        typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(control, true);
    }

    // Узко — сжать, широко — растянуть последнюю
    public static void FitColumns(ListView list)
    {
        int count = list.Columns.Count;
        if (count == 0 || list.View != View.Details || list.ClientSize.Width < 50)
            return;
        var widths = new int[count];
        for (int i = 0; i < count; i++)
        {
            // Желаемая ширина, под масштаб экрана
            list.Columns[i].Tag ??= S(list.Columns[i].Width);
            widths[i] = (int)list.Columns[i].Tag;
        }
        // Место под вертикальную прокрутку — всегда
        int available = list.Width - SystemInformation.VerticalScrollBarWidth - S(10);
        int deficit = widths.Sum() - available;
        // Сначала последняя, потом средние, имя в конце
        if (count > 1 && deficit > 0)
        {
            int cut = Math.Min(deficit, Math.Max(0, widths[count - 1] - S(120)));
            widths[count - 1] -= cut;
            deficit -= cut;
        }
        for (int i = count - 2; i >= 1 && deficit > 0; i--)
        {
            int cut = Math.Min(deficit, Math.Max(0, widths[i] - S(110)));
            widths[i] -= cut;
            deficit -= cut;
        }
        if (deficit > 0)
        {
            int cut = Math.Min(deficit, Math.Max(0, widths[0] - S(160)));
            widths[0] -= cut;
            deficit -= cut;
        }
        // Свободное место — имени
        if (deficit < 0)
            widths[0] -= deficit;
        // Всё ещё тесно — сжать все поровну
        int sum = widths.Sum();
        if (sum > available)
        {
            for (int i = 0; i < count; i++)
                widths[i] = widths[i] * available / sum;
        }
        for (int i = 0; i < count; i++)
        {
            if (list.Columns[i].Width != widths[i])
                list.Columns[i].Width = widths[i];
        }
    }

    // Квадратный флажок
    public static void DrawCheck(Graphics g, Rectangle r, bool isChecked, bool disabled = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var box = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
        using var path = RoundRect(box, S(4));
        if (isChecked)
        {
            using (var brush = new SolidBrush(disabled ? Disabled : Accent))
                g.FillPath(brush, path);
            using var pen = new Pen(OnAccent, Math.Max(1.5f, 1.6f * Scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float k = r.Width / 18f;
            g.DrawLines(pen, new[]
            {
                new PointF(r.X + 4.5f * k, r.Y + 9.2f * k),
                new PointF(r.X + 7.6f * k, r.Y + 12.2f * k),
                new PointF(r.X + 13.5f * k, r.Y + 6f * k)
            });
        }
        else
        {
            using (var brush = new SolidBrush(Field))
                g.FillPath(brush, path);
            using var pen = new Pen(disabled ? Disabled : Muted);
            g.DrawPath(pen, path);
        }
        g.SmoothingMode = SmoothingMode.None;
    }

    // Значок из шрифта по центру
    public static void DrawGlyph(Graphics g, string glyph, Rectangle r, Color color, Font font = null)
    {
        TextRenderer.DrawText(g, glyph, font ?? Icons, r, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    public static PillButton MakeButton(string text, bool primary = false)
    {
        return new PillButton(text, primary ? ButtonKind.Primary : ButtonKind.Tinted);
    }

    public static Label MakeLabel(string text, Font font = null, Color? color = null)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = font ?? Base,
            ForeColor = color ?? Text,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, S(8), 0)
        };
    }

    // Заголовок страницы, действия справа
    public static PageHeader MakeHeader(string title)
    {
        return new PageHeader(title);
    }

    // Поле поиска: значок, очистка, фокус
    public static FieldPanel MakeSearchBox(out TextBox box, bool large = false, bool onCard = false)
    {
        box = new TextBox();
        var field = new FieldPanel(box, GlyphSearch, true);
        if (large)
            field.Height = S(36);
        return field;
    }

    // Обычное поле ввода
    public static FieldPanel MakeField(TextBox box)
    {
        return new FieldPanel(box, null, false);
    }

    // Строка группы настроек
    public static Panel MakeRow(string label, Control field, bool last = false, int labelWidth = 120)
    {
        var row = new Panel { Dock = DockStyle.Top, Height = RowHeight, BackColor = Surface, Padding = new Padding(S(16), 0, S(12), last ? 0 : 1) };
        var caption = new Label { Text = label, Dock = DockStyle.Left, Width = S(labelWidth), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Text, BackColor = Surface, AutoEllipsis = true };
        Control holder = field;
        if (field is TextBox box)
        {
            // Поле с рамкой по центру строки
            var input = MakeField(box);
            input.Dock = DockStyle.Fill;
            holder = new Panel { BackColor = Surface, Padding = new Padding(0, (RowHeight - ControlHeight) / 2, 0, (RowHeight - ControlHeight) / 2) };
            holder.Controls.Add(input);
            caption.Click += (s, e) => box.Focus();
        }
        holder.Dock = DockStyle.Fill;
        row.Controls.Add(holder);
        row.Controls.Add(caption);
        if (!last)
        {
            row.Paint += (s, e) =>
            {
                using var pen = new Pen(Separator);
                e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
            };
        }
        return row;
    }

    // Группа строк в карточке с рамкой
    public static RoundPanel MakeGroup(params Panel[] rows)
    {
        var card = new RoundPanel { Dock = DockStyle.Top, BackColor = Surface, BorderColor = Border, Radius = CardRadius, Padding = new Padding(1) };
        card.Height = rows.Length * RowHeight + 2;
        for (int i = rows.Length - 1; i >= 0; i--)
            card.Controls.Add(rows[i]);
        return card;
    }

    // Подпись над группой
    public static Label MakeCaption(string text)
    {
        return new Label { Text = text, Dock = DockStyle.Top, Height = S(40), Font = Bold, ForeColor = Text, Padding = new Padding(0, 0, 0, S(8)), TextAlign = ContentAlignment.BottomLeft, BackColor = Background };
    }

    // Тонкая линия-разделитель
    public static Panel MakeDivider(DockStyle dock)
    {
        return new Panel { Dock = dock, Width = 1, Height = 1, BackColor = Border, Margin = Padding.Empty };
    }

    public static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // Кольцо загрузки
    public static void DrawSpinner(Graphics g, Rectangle r, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, Math.Max(1.5f, 1.8f * Scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, r, Spinner.Phase * 30, 270);
    }

    // Подсказка при наведении
    static readonly ToolTip tips = MakeTips();

    static ToolTip MakeTips()
    {
        var tip = new ToolTip { OwnerDraw = true, InitialDelay = 600, ReshowDelay = 100 };
        tip.Popup += (s, e) =>
        {
            var size = TextRenderer.MeasureText(tip.GetToolTip(e.AssociatedControl), Small);
            e.ToolTipSize = new Size(size.Width + S(16), size.Height + S(10));
        };
        tip.Draw += (s, e) =>
        {
            using (var back = new SolidBrush(Surface))
                e.Graphics.FillRectangle(back, e.Bounds);
            using (var pen = new Pen(Border))
                e.Graphics.DrawRectangle(pen, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, Small, e.Bounds, Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        };
        return tip;
    }

    public static void Tip(Control control, string text) => tips.SetToolTip(control, text);

    // Диалоги: фон и поля
    public static void ApplyToForm(Form form)
    {
        form.Font = Base;
        form.BackColor = Background;
        form.ForeColor = Text;
    }
}

// Таймер для всех индикаторов загрузки
static class Spinner
{
    public static int Phase;
    static readonly HashSet<Control> busy = new();
    static readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 60 };

    static Spinner()
    {
        timer.Tick += (s, e) =>
        {
            Phase = (Phase + 1) % 12;
            foreach (var c in busy.ToList())
            {
                if (c.IsDisposed)
                    busy.Remove(c);
                else if (c.Visible)
                    c.Invalidate();
            }
        };
    }

    public static void Set(Control control, bool on)
    {
        if (on)
            busy.Add(control);
        else
            busy.Remove(control);
        timer.Enabled = busy.Count > 0;
    }
}

// Заголовок страницы: название слева, действия справа
class PageHeader : Panel
{
    readonly string title;
    readonly List<Control> actions = new();

    public PageHeader(string title)
    {
        this.title = title;
        Dock = DockStyle.Top;
        Height = Theme.HeaderHeight;
        BackColor = Theme.Background;
        DoubleBuffered = true;
        RoundForm.MakeDraggable(this);
    }

    // Первое — правее всех
    public void AddAction(Control control)
    {
        actions.Add(control);
        Controls.Add(control);
        control.SizeChanged += (s, e) => PerformLayout();
        control.VisibleChanged += (s, e) => PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int x = ClientSize.Width;
        foreach (var c in actions)
        {
            if (!c.Visible)
                continue;
            x -= c.Width;
            c.Location = new Point(x, (Height - c.Height) / 2);
            x -= Theme.Gap;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        TextRenderer.DrawText(e.Graphics, title, Theme.Title, new Rectangle(0, 0, Width, Height), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}

// Ряд инструментов: слева, справа и растянутый
class Toolbar : Panel
{
    readonly List<Control> left = new();
    readonly List<Control> right = new();
    Control stretch;

    public Toolbar()
    {
        Dock = DockStyle.Top;
        BackColor = Theme.Background;
        Padding = new Padding(0, 0, 0, Theme.RowGap);
        Height = Theme.ControlHeight + Theme.RowGap;
    }

    public Toolbar AddLeft(Control c) { left.Add(c); Track(c); return this; }

    // Первое — правее всех
    public Toolbar AddRight(Control c) { right.Add(c); Track(c); return this; }

    public Toolbar Stretch(Control c) { stretch = c; Track(c); return this; }

    void Track(Control c)
    {
        Controls.Add(c);
        c.Dock = DockStyle.None;
        c.SizeChanged += (s, e) => PerformLayout();
        c.VisibleChanged += (s, e) => PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int top = Padding.Top;
        int h = Height - Padding.Vertical;
        int x = Padding.Left;
        foreach (var c in left)
        {
            if (!c.Visible)
                continue;
            c.Location = new Point(x, top + (h - c.Height) / 2);
            x += c.Width + Theme.Gap;
        }
        int rx = ClientSize.Width - Padding.Right;
        foreach (var c in right)
        {
            if (!c.Visible)
                continue;
            rx -= c.Width;
            c.Location = new Point(rx, top + (h - c.Height) / 2);
            rx -= Theme.Gap;
        }
        if (stretch != null)
        {
            int end = right.Any(c => c.Visible) ? rx : ClientSize.Width - Padding.Right;
            stretch.SetBounds(x, top + (h - stretch.Height) / 2, Math.Max(0, end - x), stretch.Height);
        }
    }
}

// Низ диалога: кнопки на полосе
class DialogFooter : Toolbar
{
    public DialogFooter()
    {
        Dock = DockStyle.Bottom;
        BackColor = Theme.Sidebar;
        Padding = new Padding(Theme.S(20), Theme.S(16), Theme.S(20), Theme.S(16));
        Height = Theme.ControlHeight + Padding.Vertical;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawLine(pen, 0, 0, Width, 0);
    }
}

// Панель со скруглением и рамкой
class RoundPanel : Panel
{
    public int Radius = Theme.CardRadius;
    public Color BorderColor = Color.Empty;

    public RoundPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.Background);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundRect(rect, Radius);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillPath(brush, path);
        if (BorderColor != Color.Empty)
        {
            using var pen = new Pen(BorderColor);
            e.Graphics.DrawPath(pen, path);
        }
    }
}

// Поле ввода: рамка, линия фокуса, очистка
class FieldPanel : RoundPanel
{
    public readonly TextBox Box;
    readonly string glyph;
    readonly bool clearable;
    bool clearHover;

    public FieldPanel(TextBox box, string glyph, bool clearable)
    {
        Box = box;
        this.glyph = glyph;
        this.clearable = clearable;
        box.BorderStyle = BorderStyle.None;
        box.BackColor = Theme.Field;
        box.ForeColor = Theme.Text;
        if (!box.Multiline)
            box.Font = Theme.Base;
        BackColor = Theme.Field;
        BorderColor = Theme.Border;
        Radius = Theme.Radius;
        Height = Theme.ControlHeight;
        Cursor = Cursors.IBeam;
        Controls.Add(box);
        box.GotFocus += (s, e) => Invalidate();
        box.LostFocus += (s, e) => Invalidate();
        box.TextChanged += (s, e) => { if (clearable) Invalidate(); };
        box.EnabledChanged += (s, e) => Invalidate();
        Click += (s, e) => box.Focus();
    }

    Rectangle ClearRect => new Rectangle(Width - Theme.S(30), (Height - Theme.S(24)) / 2, Theme.S(24), Theme.S(24));
    bool ShowClear => clearable && Box.TextLength > 0;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int left = glyph != null ? Theme.S(34) : Theme.S(10);
        int right = Theme.S(10) + (clearable ? Theme.S(24) : 0);
        if (Box.Multiline)
            Box.SetBounds(left, Theme.S(8), Width - left - Theme.S(4), Height - Theme.S(14));
        else
            Box.SetBounds(left, (Height - Box.PreferredHeight) / 2 + 1, Width - left - right, Box.PreferredHeight);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool over = ShowClear && ClearRect.Contains(e.Location);
        Cursor = over ? Cursors.Hand : Cursors.IBeam;
        if (over != clearHover)
        {
            clearHover = over;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        clearHover = false;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (ShowClear && ClearRect.Contains(e.Location))
        {
            Box.Clear();
            Box.Focus();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.None;
        // Нижняя линия: акцент при фокусе
        bool focused = Box.Focused;
        int r = Radius;
        if (focused)
        {
            using var brush = new SolidBrush(Theme.Accent);
            g.FillRectangle(brush, r / 2, Height - Theme.S(2), Width - r, Theme.S(2));
        }
        else
        {
            using var pen = new Pen(Theme.FieldBottom);
            g.DrawLine(pen, r, Height - 1, Width - r - 1, Height - 1);
        }
        if (glyph != null)
            Theme.DrawGlyph(g, glyph, new Rectangle(Theme.S(10), 0, Theme.S(16), Height), Theme.Muted, Theme.IconsSmall);
        if (ShowClear)
        {
            var c = ClearRect;
            if (clearHover)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = Theme.RoundRect(c, Theme.Radius);
                using var brush = new SolidBrush(Theme.Hover);
                g.FillPath(brush, path);
            }
            Theme.DrawGlyph(g, Theme.GlyphClose, c, Theme.Muted, Theme.IconsSmall);
        }
    }
}

enum ButtonKind { Primary, Tinted, Gray, Danger, Subtle }

// Кнопка: основная, обычная, тихая, опасная
class PillButton : Button
{
    public ButtonKind Kind;
    string glyph;
    bool busy;
    bool hover;
    bool down;

    public PillButton(string text, ButtonKind kind = ButtonKind.Tinted)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Kind = kind;
        Font = Theme.Base;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Margin = new Padding(0, 0, Theme.Gap, 0);
        Height = Theme.ControlHeight;
        Text = text;
    }

    // Значок слева от текста
    public string Glyph
    {
        get => glyph;
        set { glyph = value; UpdateWidth(); Invalidate(); }
    }

    // Идёт работа: кольцо вместо значка
    public bool Busy
    {
        get => busy;
        set
        {
            if (busy == value)
                return;
            busy = value;
            Spinner.Set(this, value);
            UpdateWidth();
            Invalidate();
        }
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        UpdateWidth();
        Invalidate();
    }

    void UpdateWidth()
    {
        bool icon = glyph != null || busy;
        if (string.IsNullOrEmpty(Text))
        {
            Width = Height;
            return;
        }
        int text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
        Width = Math.Max(Theme.S(72), text + Theme.S(24) + (icon ? Theme.S(22) : 0));
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color back, fore, border = Color.Empty;
        switch (Kind)
        {
            case ButtonKind.Primary:
                back = down ? Theme.AccentPressed : hover ? Theme.AccentHover : Theme.Accent;
                fore = Theme.OnAccent;
                break;
            case ButtonKind.Danger:
                back = down ? ControlPaint.Dark(Theme.DangerLight, 0.06f) : hover ? ControlPaint.Dark(Theme.DangerLight, 0.03f) : Theme.DangerLight;
                fore = Theme.Danger;
                break;
            case ButtonKind.Subtle:
                back = down ? Theme.Pressed : hover ? Theme.Hover : Color.Empty;
                fore = Theme.Text;
                break;
            default:
                back = down ? Theme.Pressed : hover ? Theme.ButtonHover : Theme.Field;
                fore = Theme.Text;
                border = Theme.Border;
                break;
        }
        if (!Enabled)
        {
            fore = Theme.Disabled;
            if (Kind == ButtonKind.Primary || Kind == ButtonKind.Danger)
                back = Theme.Fill;
            else if (Kind != ButtonKind.Subtle)
                back = Theme.Field;
        }

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundRect(rect, Theme.Radius))
        {
            if (back != Color.Empty)
            {
                using var brush = new SolidBrush(back);
                g.FillPath(brush, path);
            }
            if (border != Color.Empty)
            {
                using var pen = new Pen(border);
                g.DrawPath(pen, path);
            }
        }
        // Рамка фокуса с клавиатуры
        if (Focused && ShowFocusCues)
        {
            using var path = Theme.RoundRect(new Rectangle(1, 1, Width - 3, Height - 3), Theme.Radius);
            using var pen = new Pen(Theme.Text, 1.5f);
            g.DrawPath(pen, path);
        }

        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        if (string.IsNullOrEmpty(Text))
        {
            if (busy)
                Theme.DrawSpinner(g, new Rectangle((Width - Theme.S(14)) / 2, (Height - Theme.S(14)) / 2, Theme.S(14), Theme.S(14)), fore);
            else if (glyph != null)
                Theme.DrawGlyph(g, glyph, ClientRectangle, fore, Theme.IconsSmall);
            return;
        }
        int textWidth = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags).Width;
        bool icon = glyph != null || busy;
        int total = textWidth + (icon ? Theme.S(22) : 0);
        int x = (Width - total) / 2;
        if (busy)
            Theme.DrawSpinner(g, new Rectangle(x + 1, (Height - Theme.S(14)) / 2, Theme.S(14), Theme.S(14)), fore);
        else if (glyph != null)
            Theme.DrawGlyph(g, glyph, new Rectangle(x, 0, Theme.S(16), Height), fore, Theme.IconsSmall);
        if (icon)
            x += Theme.S(22);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, textWidth + 2, Height), fore, flags);
    }
}

// Переключатель вариантов, 2–5 штук
class Segmented : Control
{
    public readonly string[] Items;
    public event Action<int> Changed;
    int selected;
    int hover = -1;
    readonly int[] widths;

    public int SelectedIndex
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public Segmented(params string[] items)
    {
        Items = items;
        Font = Theme.Base;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        Margin = Padding.Empty;
        // Ширина сегмента — по тексту
        widths = items.Select(i => TextRenderer.MeasureText(i, Theme.Base).Width + Theme.S(20)).ToArray();
        Size = new Size(widths.Sum() + Theme.S(4), Theme.ControlHeight);
    }

    Rectangle SegmentRect(int index)
    {
        // Лишнюю ширину делим поровну
        int extra = (Width - Theme.S(4) - widths.Sum()) / Items.Length;
        int x = Theme.S(2);
        for (int i = 0; i < index; i++)
            x += widths[i] + extra;
        return new Rectangle(x, Theme.S(2), widths[index] + extra, Height - Theme.S(4) - 1);
    }

    int IndexAt(int x)
    {
        for (int i = 0; i < Items.Length; i++)
        {
            if (x < SegmentRect(i).Right)
                return i;
        }
        return Items.Length - 1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int index = IndexAt(e.X);
        if (index != hover)
        {
            hover = index;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        // Повторный клик тоже сообщаем
        selected = IndexAt(e.X);
        Invalidate();
        Changed?.Invoke(selected);
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int next = e.KeyCode == Keys.Right ? selected + 1 : e.KeyCode == Keys.Left ? selected - 1 : -1;
        if (next >= 0 && next < Items.Length && (e.KeyCode == Keys.Right || e.KeyCode == Keys.Left))
        {
            selected = next;
            Invalidate();
            Changed?.Invoke(selected);
        }
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var track = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(5)))
        using (var brush = new SolidBrush(Theme.Fill))
            g.FillPath(brush, track);

        for (int i = 0; i < Items.Length; i++)
        {
            var r = SegmentRect(i);
            if (i == selected)
            {
                // Выбранный: светлее, с тонкой рамкой
                using var path = Theme.RoundRect(new Rectangle(r.X, r.Y, r.Width - 1, r.Height), Theme.Radius);
                using (var brush = new SolidBrush(Theme.Field))
                    g.FillPath(brush, path);
                using var pen = new Pen(Focused && ShowFocusCues ? Theme.Text : Theme.Border);
                g.DrawPath(pen, path);
            }
            else if (i == hover)
            {
                using var path = Theme.RoundRect(new Rectangle(r.X, r.Y, r.Width - 1, r.Height), Theme.Radius);
                using var brush = new SolidBrush(Theme.Pressed);
                g.FillPath(brush, path);
            }
            var color = i == selected ? Theme.Text : Theme.SecondaryText;
            TextRenderer.DrawText(g, Items[i], Theme.Base, r, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }
}

// Фильтр-список: «Тип: Документы ⌄»
class Choice : Control
{
    public string[] Items { get; private set; }
    public readonly string Caption;
    public event Action<int> Changed;
    public int DefaultIndex;
    int selected;
    bool hover;
    bool open;

    public Choice(string caption, params string[] items)
    {
        Caption = caption;
        Items = items;
        Font = Theme.Base;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Height = Theme.ControlHeight;
        UpdateWidth();
    }

    public int SelectedIndex
    {
        get => selected;
        set { selected = value; UpdateWidth(); Invalidate(); }
    }

    // Новый список, выбор сохраняется по имени
    public void SetItems(string[] items)
    {
        string old = Value;
        Items = items;
        int index = old == null ? -1 : Array.IndexOf(items, old);
        selected = index >= 0 ? index : Math.Min(DefaultIndex, items.Length - 1);
        UpdateWidth();
        Invalidate();
    }

    // Подпись выбранного, -1 — без выбора
    string Value => selected >= 0 && selected < Items.Length ? Items[selected] : null;

    void UpdateWidth()
    {
        int w = Theme.S(12 + 8 + 12 + 10);
        if (Caption != null)
            w += TextRenderer.MeasureText(Caption, Theme.Base, Size.Empty, TextFormatFlags.NoPadding).Width;
        if (Value != null)
            w += TextRenderer.MeasureText(Value, Theme.Base, Size.Empty, TextFormatFlags.NoPadding).Width + (Caption != null ? Theme.S(6) : 0);
        Width = w;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
            ShowMenu();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter or Keys.Down)
            ShowMenu();
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    void ShowMenu()
    {
        var menu = new ContextMenuStrip();
        for (int i = 0; i < Items.Length; i++)
        {
            int index = i;
            var item = new ToolStripMenuItem(Items[i]) { Checked = i == selected };
            item.Click += (s, e) =>
            {
                SelectedIndex = index;
                Changed?.Invoke(index);
            };
            menu.Items.Add(item);
        }
        open = true;
        Invalidate();
        menu.Closed += (s, e) =>
        {
            open = false;
            Invalidate();
            BeginInvoke(menu.Dispose);
        };
        menu.Show(this, new Point(0, Height + Theme.S(4)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Theme.Radius))
        {
            using (var brush = new SolidBrush(open ? Theme.Pressed : hover ? Theme.ButtonHover : Theme.Field))
                g.FillPath(brush, path);
            using var pen = new Pen(Focused && ShowFocusCues ? Theme.Text : Theme.Border);
            g.DrawPath(pen, path);
        }
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int x = Theme.S(12);
        if (Caption != null)
        {
            TextRenderer.DrawText(g, Caption, Theme.Base, new Rectangle(x, 0, Width, Height), Value == null ? Theme.Text : Theme.Muted, flags);
            x += TextRenderer.MeasureText(g, Caption, Theme.Base, Size.Empty, flags).Width + Theme.S(6);
        }
        if (Value != null)
        {
            // Не по умолчанию — акцентом
            var color = Enabled ? (selected != DefaultIndex ? Theme.Accent : Theme.Text) : Theme.Disabled;
            TextRenderer.DrawText(g, Value, Theme.Base, new Rectangle(x, 0, Width, Height), color, flags);
        }
        Theme.DrawGlyph(g, Theme.GlyphChevronDown, new Rectangle(Width - Theme.S(24), 0, Theme.S(12), Height), Theme.Muted, Theme.IconsSmall);
    }
}

// Тумблер как в Windows 11
class Toggle : Control
{
    bool isOn;
    bool hover;
    public event Action Changed;

    public bool Checked
    {
        get => isOn;
        set { isOn = value; Invalidate(); }
    }

    public Toggle(string text)
    {
        Text = text;
        Font = Theme.Base;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        Margin = Padding.Empty;
        int label = Math.Max(TextRenderer.MeasureText(Label(true), Font).Width, TextRenderer.MeasureText(Label(false), Font).Width);
        Size = new Size(Theme.S(40) + Theme.S(12) + label, Theme.ControlHeight);
    }

    string Label(bool on) => Text.Length > 0 ? Text : on ? "Вкл." : "Выкл.";

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnClick(EventArgs e)
    {
        Flip();
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space)
            Flip();
    }

    void Flip()
    {
        isOn = !isOn;
        Invalidate();
        Changed?.Invoke();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int h = Theme.S(20);
        var track = new Rectangle(1, (Height - h) / 2, Theme.S(40) - 2, h);
        using (var path = Theme.RoundRect(track, h / 2))
        {
            if (isOn)
            {
                using var brush = new SolidBrush(hover ? Theme.AccentHover : Theme.Accent);
                g.FillPath(brush, path);
            }
            else
            {
                using var brush = new SolidBrush(hover ? Theme.Hover : Theme.Field);
                g.FillPath(brush, path);
                using var pen = new Pen(Theme.SecondaryText);
                g.DrawPath(pen, path);
            }
        }
        if (Focused && ShowFocusCues)
        {
            using var ring = Theme.RoundRect(new Rectangle(track.X - 2, track.Y - 2, track.Width + 4, track.Height + 4), h / 2 + 2);
            using var pen = new Pen(Theme.Text, 1.5f);
            g.DrawPath(pen, ring);
        }
        // Бегунок растёт при наведении
        int knob = hover ? Theme.S(14) : Theme.S(12);
        int cx = isOn ? track.Right - h / 2 : track.X + h / 2;
        int cy = track.Y + h / 2;
        using (var brush = new SolidBrush(isOn ? Theme.OnAccent : Theme.SecondaryText))
            g.FillEllipse(brush, cx - knob / 2f, cy - knob / 2f, knob, knob);
        TextRenderer.DrawText(g, Label(isOn), Font, new Rectangle(Theme.S(52), 0, Width - Theme.S(52), Height), Enabled ? Theme.Text : Theme.Disabled,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}

// Пункт бокового меню
class NavButton : Control
{
    public string Glyph;
    bool selected;
    bool hover;
    int badge;

    public bool Selected
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public int Badge
    {
        get => badge;
        set { if (badge != value) { badge = value; Invalidate(); } }
    }

    public NavButton(string glyph, string text)
    {
        Glyph = glyph;
        Text = text;
        Font = Theme.Base;
        Height = Theme.S(36);
        Dock = DockStyle.Top;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Sidebar);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(Theme.S(8), Theme.S(2), Width - Theme.S(16), Height - Theme.S(4));
        if (selected || hover)
        {
            using var path = Theme.RoundRect(rect, Theme.Radius);
            using var brush = new SolidBrush(selected ? Theme.SidebarSelected : Theme.SidebarHover);
            g.FillPath(brush, path);
        }
        if (selected)
        {
            // Метка активного раздела
            int h = Theme.S(16);
            using var path = Theme.RoundRect(new Rectangle(rect.X, rect.Y + (rect.Height - h) / 2, Theme.S(3), h), Theme.S(2));
            using var brush = new SolidBrush(Theme.Accent);
            g.FillPath(brush, path);
        }
        Theme.DrawGlyph(g, Glyph, new Rectangle(rect.X + Theme.S(12), 0, Theme.S(16), Height), Theme.Text);
        int right = rect.Right - Theme.S(8);
        if (badge > 0)
        {
            // Счётчик новых
            string count = badge > 999 ? "999+" : badge.ToString();
            int w = Math.Max(Theme.S(20), TextRenderer.MeasureText(count, Theme.SmallBold).Width + Theme.S(4));
            var pill = new Rectangle(right - w, (Height - Theme.S(18)) / 2, w, Theme.S(18));
            using (var path = Theme.RoundRect(pill, pill.Height / 2))
            using (var brush = new SolidBrush(Theme.Accent))
                g.FillPath(brush, path);
            TextRenderer.DrawText(g, count, Theme.SmallBold, pill, Theme.OnAccent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            right = pill.X - Theme.S(6);
        }
        int x = rect.X + Theme.S(40);
        TextRenderer.DrawText(g, Text, Theme.Base, new Rectangle(x, 0, right - x, Height), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

// Пустое состояние: значок и строка
class EmptyView : Control
{
    public string Glyph;

    public EmptyView(string glyph = null)
    {
        Glyph = glyph;
        Dock = DockStyle.Fill;
        BackColor = Theme.Background;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (string.IsNullOrEmpty(Text))
            return;
        int icon = Glyph != null ? Theme.S(32) + Theme.S(14) : 0;
        var size = TextRenderer.MeasureText(g, Text, Theme.Base, new Size(Math.Max(100, Width - Theme.S(48)), 0), TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter);
        int top = (Height - icon - size.Height) / 2 - Theme.S(16);
        if (Glyph != null)
            Theme.DrawGlyph(g, Glyph, new Rectangle(0, top, Width, Theme.S(32)), Theme.Disabled, Theme.IconsLarge);
        TextRenderer.DrawText(g, Text, Theme.Base, new Rectangle(Theme.S(24), top + icon, Width - Theme.S(48), size.Height + Theme.S(4)), Theme.Muted,
            TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter);
    }
}

// Тонкая полоса «идёт работа»
class BusyLine : Control
{
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 30 };
    float position;

    public BusyLine()
    {
        Height = Theme.S(2);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        timer.Tick += (s, e) =>
        {
            position = (position + 0.012f) % 1.4f;
            Invalidate();
        };
    }

    public bool Running
    {
        get => timer.Enabled;
        set { timer.Enabled = value; Visible = value; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        int w = Width / 3;
        int x = (int)((position - 0.4f) * Width);
        using var brush = new SolidBrush(Theme.Accent);
        e.Graphics.FillRectangle(brush, x, 0, w, Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            timer.Dispose();
        base.Dispose(disposing);
    }
}

// Тонкая полоса прокрутки вместо системной
class ScrollHost : Panel
{
    readonly Control inner;
    readonly ScrollStrip strip;
    readonly Watcher watcher;

    public ScrollHost(Control inner)
    {
        this.inner = inner;
        BackColor = inner.BackColor;
        Dock = DockStyle.Fill;
        inner.Dock = DockStyle.None;
        strip = new ScrollStrip(inner) { BackColor = inner.BackColor };
        Controls.Add(strip);
        Controls.Add(inner);
        // Следим за прокруткой списка
        watcher = new Watcher(strip.Check);
        inner.HandleCreated += (s, e) => watcher.AssignHandle(inner.Handle);
        inner.HandleDestroyed += (s, e) => watcher.ReleaseHandle();
        if (inner.IsHandleCreated)
            watcher.AssignHandle(inner.Handle);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        // Системная полоса уходит за край
        inner.Bounds = new Rectangle(0, 0, ClientSize.Width + SystemInformation.VerticalScrollBarWidth, ClientSize.Height);
        strip.Bounds = new Rectangle(ClientSize.Width - Theme.S(10), 0, Theme.S(10), ClientSize.Height);
    }

    class Watcher : NativeWindow
    {
        readonly Action changed;
        public Watcher(Action changed) { this.changed = changed; }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            changed();
        }
    }
}

class ScrollStrip : Control
{
    [StructLayout(LayoutKind.Sequential)]
    struct SCROLLINFO { public int cbSize, fMask, nMin, nMax, nPage, nPos, nTrackPos; }

    [DllImport("user32.dll")]
    static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref SCROLLINFO info);
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

    readonly Control target;
    SCROLLINFO last;
    bool hover;
    int dragOffset = -1;

    public ScrollStrip(Control target)
    {
        this.target = target;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    SCROLLINFO Info()
    {
        var info = new SCROLLINFO { cbSize = 28, fMask = 0x17 };
        if (!target.IsHandleCreated || !GetScrollInfo(target.Handle, 1, ref info))
            info = new SCROLLINFO();
        return info;
    }

    // Перерисовать, только если сдвинулось
    public void Check()
    {
        if (IsDisposed)
            return;
        var info = Info();
        if (info.nPos != last.nPos || info.nPage != last.nPage || info.nMax != last.nMax)
        {
            last = info;
            Invalidate();
        }
    }

    Rectangle Thumb(SCROLLINFO info)
    {
        int range = info.nMax - info.nMin + 1;
        if (info.nPage <= 0 || range <= info.nPage)
            return Rectangle.Empty;
        int track = Height - 8;
        int size = Math.Max(Theme.S(36), track * info.nPage / range);
        int y = 4 + (int)((long)(track - size) * (info.nPos - info.nMin) / Math.Max(1, range - info.nPage));
        return new Rectangle(0, y, Width, size);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        var thumb = Thumb(Info());
        if (thumb.IsEmpty)
            return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int width = hover || dragOffset >= 0 ? Theme.S(6) : Theme.S(3);
        var r = new Rectangle(Width - width - Theme.S(2), thumb.Y, width, thumb.Height);
        using var path = Theme.RoundRect(r, Math.Max(1, width / 2));
        using var brush = new SolidBrush(Color.FromArgb(hover || dragOffset >= 0 ? 120 : 80, Theme.Thumb));
        g.FillPath(brush, path);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var thumb = Thumb(Info());
        if (thumb.IsEmpty)
            return;
        if (e.Y >= thumb.Y && e.Y < thumb.Bottom)
            dragOffset = e.Y - thumb.Y;
        else
            SendMessage(target.Handle, 0x115, (IntPtr)(e.Y < thumb.Y ? 2 : 3), IntPtr.Zero);   // на страницу
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        dragOffset = -1;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragOffset < 0)
            return;
        var info = Info();
        var thumb = Thumb(info);
        if (thumb.IsEmpty)
            return;
        int range = info.nMax - info.nMin + 1 - info.nPage;
        int track = Height - 8 - thumb.Height;
        int want = info.nMin + (int)((long)Math.Clamp(e.Y - dragOffset - 4, 0, track) * range / Math.Max(1, track));
        int delta = want - info.nPos;
        if (delta == 0)
            return;
        if (target is ListView list)
        {
            // В таблице шаг — строка
            int step = list.View == View.Details && list.Items.Count > 0 ? list.GetItemRect(0).Height : 1;
            SendMessage(list.Handle, 0x1014, IntPtr.Zero, (IntPtr)(delta * step));
        }
        else if (target is ScrollableControl panel && panel.AutoScroll)
            panel.AutoScrollPosition = new Point(0, want);   // панель настроек
        else
            SendMessage(target.Handle, 0xB6, IntPtr.Zero, (IntPtr)delta);   // строки текста
    }
}

// Меню: отступы, мягкое наведение, скругление в Windows 11
class MenuRenderer : ToolStripProfessionalRenderer
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public MenuRenderer() : base(new MenuColors()) { RoundedEdges = false; }

    protected override void Initialize(ToolStrip toolStrip)
    {
        base.Initialize(toolStrip);
        toolStrip.Font = Theme.Base;
        if (toolStrip is ToolStripDropDown drop)
        {
            drop.Padding = new Padding(Theme.S(2), Theme.S(4), Theme.S(2), Theme.S(4));
            drop.HandleCreated += (s, e) =>
            {
                int round = 3;   // малое скругление
                DwmSetWindowAttribute(drop.Handle, 33, ref round, 4);
            };
        }
    }

    protected override void InitializeItem(ToolStripItem item)
    {
        base.InitializeItem(item);
        if (item is ToolStripMenuItem && item.Owner is ToolStripDropDown)
        {
            item.AutoSize = false;
            item.Height = Theme.S(32);
        }
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(Theme.Surface);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled)
            return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(Theme.S(4), 1, e.Item.Width - Theme.S(8), e.Item.Height - 2);
        using var path = Theme.RoundRect(r, Theme.Radius);
        using var brush = new SolidBrush(Theme.Hover);
        g.FillPath(brush, path);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Theme.Separator);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, Theme.S(4), y, e.Item.Width - Theme.S(4), y);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        Theme.DrawGlyph(e.Graphics, Theme.GlyphCheck, new Rectangle(e.ImageRectangle.X, 0, e.ImageRectangle.Width, e.Item.Height), Theme.Accent, Theme.IconsSmall);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Disabled;
        e.TextFont = Theme.Base;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.Muted;
        base.OnRenderArrow(e);
    }

    class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Theme.Hover;
        public override Color MenuItemSelected => Theme.Hover;
        public override Color MenuItemSelectedGradientBegin => Theme.Hover;
        public override Color MenuItemSelectedGradientEnd => Theme.Hover;
        public override Color MenuItemPressedGradientBegin => Theme.Hover;
        public override Color MenuItemPressedGradientEnd => Theme.Hover;
        public override Color SeparatorDark => Theme.Separator;
        public override Color SeparatorLight => Theme.Separator;
    }
}
