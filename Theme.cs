using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Finza;

// Оформление в духе iOS / macOS
static class Theme
{
    // Тема: system / light / dark
    public static readonly bool Dark = DetectDark();

    // Системные цвета Apple: светлая и тёмная
    public static readonly Color Background = Pick(242, 242, 247, 28, 28, 30);
    public static readonly Color Surface = Pick(255, 255, 255, 44, 44, 46);
    public static readonly Color Sidebar = Pick(242, 242, 247, 28, 28, 30);
    public static readonly Color Border = Pick(222, 222, 227, 58, 58, 60);
    public static readonly Color Separator = Pick(232, 232, 236, 58, 58, 61);
    public static readonly Color Fill = Pick(227, 227, 232, 58, 58, 60);
    public static readonly Color FieldOnCard = Pick(242, 242, 245, 58, 58, 60);
    public static readonly Color Text = Pick(0, 0, 0, 255, 255, 255);
    public static readonly Color SecondaryText = Pick(60, 60, 67, 210, 210, 215);
    public static readonly Color Muted = Pick(134, 134, 139, 152, 152, 157);
    public static readonly Color Accent = Pick(0, 122, 255, 10, 132, 255);
    public static readonly Color AccentDark = Pick(0, 98, 214, 64, 156, 255);
    public static readonly Color AccentLight = Pick(226, 239, 255, 23, 52, 87);
    public static readonly Color Hover = Pick(232, 232, 237, 50, 50, 53);
    public static readonly Color Warning = Pick(255, 245, 220, 74, 60, 24);
    public static readonly Color Danger = Pick(255, 59, 48, 255, 69, 58);
    public static readonly Color DangerLight = Pick(255, 233, 232, 84, 36, 34);
    public static readonly Color Green = Pick(52, 199, 89, 48, 209, 88);
    public static readonly Color Orange = Pick(255, 149, 0, 255, 159, 10);
    public static readonly Color Purple = Pick(175, 82, 222, 191, 90, 242);
    public static readonly Color Indigo = Pick(88, 86, 214, 94, 92, 230);
    public static readonly Color Teal = Pick(48, 176, 199, 64, 200, 224);
    public static readonly Color Pink = Pick(255, 45, 85, 255, 55, 95);
    public static readonly Color Gray = Pick(142, 142, 147, 142, 142, 147);
    public static readonly Color Brown = Pick(162, 132, 94, 172, 142, 104);

    // Мелкие детали элементов
    public static readonly Color Knob = Pick(255, 255, 255, 99, 99, 102);
    public static readonly Color SegmentLine = Pick(200, 200, 205, 84, 84, 88);
    public static readonly Color ToggleOff = Pick(220, 220, 225, 72, 72, 76);
    public static readonly Color CheckRing = Pick(199, 199, 204, 99, 99, 104);
    public static readonly Color CardHover = Pick(247, 247, 249, 54, 54, 56);
    public static readonly Color Pressed = Pick(214, 214, 219, 72, 72, 76);
    public static readonly Color WindowEdge = Pick(205, 205, 210, 64, 64, 68);
    public static readonly Color Handle = Pick(190, 190, 196, 99, 99, 104);
    public static readonly Color Thumb = Pick(60, 60, 67, 235, 235, 245);

    static Color Pick(int r, int g, int b, int dr, int dg, int db)
    {
        return Dark ? Color.FromArgb(dr, dg, db) : Color.FromArgb(r, g, b);
    }

    static bool DetectDark()
    {
        string mode = "system";
        try { mode = Db.GetSetting("theme", "system"); } catch { }
        if (mode == "dark")
            return true;
        if (mode == "light")
            return false;
        // Как в Windows
        var value = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
        return value is int light && light == 0;
    }

    // SF Pro, если установлен
    static readonly string Family = HasFont("SF Pro Text") ? "SF Pro Text" : "Segoe UI";
    static readonly bool Segoe = Family == "Segoe UI";

    public static readonly Font Base = new Font(Family, 10f);
    public static readonly Font Small = new Font(Family, 9f);
    public static readonly Font Bold = Semibold(10f);
    public static readonly Font Headline = Semibold(11f);
    public static readonly Font Title = new Font(Segoe ? "Segoe UI" : "SF Pro Display", 24f, FontStyle.Bold);
    public static readonly Font Large = new Font(Family, 11.5f);
    public static readonly Font Mono = new Font("Consolas", 10.5f);
    public static readonly Font Icons = new Font(IconFontName(), 12f);
    public static readonly Font IconsSmall = new Font(IconFontName(), 10.5f);
    public static readonly Font IconsLarge = new Font(IconFontName(), 20f);

    // Значки из Segoe Fluent Icons / MDL2
    public const string GlyphSearch = "";
    public const string GlyphPhoto = "";
    public const string GlyphBroom = "";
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
    public const string GlyphInbox = "";
    public const string GlyphDrive = "";
    public const string GlyphStar = "";
    public const string GlyphUp = "";
    public const string GlyphPreview = "";

    static bool HasFont(string name)
    {
        using var fonts = new System.Drawing.Text.InstalledFontCollection();
        return fonts.Families.Any(f => f.Name == name);
    }

    static string IconFontName() => HasFont("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    static Font Semibold(float size)
    {
        return Segoe ? new Font("Segoe UI Semibold", size) : new Font(Family, size, FontStyle.Bold);
    }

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

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, ref LVGROUPMETRICS l);

    // Таблица как в iOS: строки, тонкие линии, синее выделение
    public static void StyleList(ListView list)
    {
        list.BorderStyle = BorderStyle.None;
        list.Font = Base;
        list.BackColor = Surface;
        list.ForeColor = Text;
        list.FullRowSelect = true;
        list.OwnerDraw = true;
        DoubleBuffer(list);
        list.HandleCreated += (s, e) =>
        {
            SetWindowTheme(list.Handle, "", "");   // без линий Windows
            // Заголовки групп цветом текста
            var metrics = new LVGROUPMETRICS { cbSize = Marshal.SizeOf<LVGROUPMETRICS>(), mask = 4, crHeader = ColorTranslator.ToWin32(Text) };
            SendMessage(list.Handle, 0x109B, IntPtr.Zero, ref metrics);
        };
        list.GotFocus += (s, e) => list.Invalidate();
        list.LostFocus += (s, e) => list.Invalidate();
        list.ItemChecked += (s, e) => list.Invalidate(e.Item.Bounds);

        // Колонки всегда по ширине списка
        list.Resize += (s, e) => FitColumns(list);

        list.DrawColumnHeader += (s, e) =>
        {
            var g = e.Graphics;
            using (var back = new SolidBrush(Surface))
                g.FillRectangle(back, e.Bounds);
            using (var pen = new Pen(Separator))
                g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            if (e.Header.TextAlign == HorizontalAlignment.Right)
                flags |= TextFormatFlags.Right;
            // Первая колонка — над текстом строк
            int left = 10;
            if (e.ColumnIndex == 0)
            {
                left = 10 + (list.CheckBoxes ? 24 : 0);
                if (list.SmallImageList != null)
                    left += list.SmallImageList.ImageSize.Width + 10;
            }
            var rect = new Rectangle(e.Bounds.X + left, e.Bounds.Y, e.Bounds.Width - left - 10, e.Bounds.Height);
            TextRenderer.DrawText(g, e.Header.Text, Small, rect, Muted, flags);
        };

        list.DrawItem += (s, e) =>
        {
            if (list.View != View.Details)
                e.DrawDefault = true;
        };

        list.DrawSubItem += (s, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool selected = list.SelectedIndices.Contains(e.ItemIndex);
            bool focused = list.Focused;
            var row = list.GetItemRect(e.ItemIndex);
            row = new Rectangle(0, row.Y, Math.Max(row.Right, list.ClientSize.Width), row.Height);

            // Фон строки целиком, но в границах колонки
            g.SetClip(e.Bounds);
            using (var back = new SolidBrush(Surface))
                g.FillRectangle(back, e.Bounds);
            var pill = new Rectangle(row.X + 4, row.Y + 1, row.Width - 9, row.Height - 2);
            Color? fill = null;
            if (selected)
                fill = focused ? Accent : Fill;
            else if (e.Item.BackColor != list.BackColor && e.Item.BackColor != Surface && e.Item.BackColor.A > 0)
                fill = e.Item.BackColor;
            if (fill != null)
            {
                using var path = RoundRect(pill, 8);
                using var brush = new SolidBrush(fill.Value);
                g.FillPath(brush, path);
            }
            else
            {
                using var pen = new Pen(Separator);
                g.DrawLine(pen, row.X + 44, row.Bottom - 1, row.Right - 8, row.Bottom - 1);
            }
            g.ResetClip();

            Color color = selected && focused ? Color.White
                : e.ColumnIndex == 0 ? e.Item.ForeColor
                : e.Item.ForeColor == list.ForeColor ? Muted : e.Item.ForeColor;

            var rect = e.Bounds;
            if (e.ColumnIndex == 0)
            {
                int x = rect.X + 4;
                if (list.CheckBoxes)
                {
                    // Круглая галочка там, где Windows ловит клик
                    DrawCheck(g, new Rectangle(x, rect.Y + (rect.Height - 18) / 2, 18, 18), e.Item.Checked, selected && focused);
                    x += 24;
                }
                x += 6;
                var images = list.SmallImageList;
                if (images != null && e.Item.ImageIndex >= 0 && e.Item.ImageIndex < images.Images.Count)
                {
                    images.Draw(g, x, rect.Y + (rect.Height - images.ImageSize.Height) / 2, e.Item.ImageIndex);
                    x += images.ImageSize.Width + 10;
                }
                rect = new Rectangle(x, rect.Y, Math.Max(0, rect.Right - x - 4), rect.Height);
            }
            else
            {
                rect = new Rectangle(rect.X + 10, rect.Y, Math.Max(0, rect.Width - 20), rect.Height);
            }

            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            if (list.Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right)
                flags |= TextFormatFlags.Right;
            TextRenderer.DrawText(g, e.SubItem.Text, Base, rect, color, flags);
        };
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
            list.Columns[i].Tag ??= list.Columns[i].Width * list.DeviceDpi / 96;
            widths[i] = (int)list.Columns[i].Tag;
        }
        // Место под вертикальную прокрутку — всегда
        int available = list.Width - SystemInformation.VerticalScrollBarWidth - 10;
        int min = 150 * list.DeviceDpi / 96;
        int deficit = widths.Sum() - available;
        // Сначала широкая последняя, потом имя
        if (count > 1 && deficit > 0)
        {
            int cut = Math.Min(deficit, Math.Max(0, widths[count - 1] - min));
            widths[count - 1] -= cut;
            deficit -= cut;
        }
        if (deficit > 0)
        {
            int cut = Math.Min(deficit, Math.Max(0, widths[0] - min));
            widths[0] -= cut;
            deficit -= cut;
        }
        if (count > 1)
            widths[count - 1] = Math.Max(90, widths[count - 1] - deficit);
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

    public static void DrawCheck(Graphics g, Rectangle r, bool isChecked, bool inverted)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (isChecked)
        {
            using var brush = new SolidBrush(inverted ? Color.White : Accent);
            g.FillEllipse(brush, r);
            using var pen = new Pen(inverted ? Accent : Color.White, 2f);
            g.DrawLines(pen, new[]
            {
                new Point(r.X + 5, r.Y + r.Height / 2),
                new Point(r.X + 8, r.Y + r.Height / 2 + 3),
                new Point(r.Right - 5, r.Y + 6)
            });
        }
        else
        {
            using var pen = new Pen(inverted ? Color.White : CheckRing, 1.5f);
            g.DrawEllipse(pen, r);
        }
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
            Margin = new Padding(0, 0, 8, 0)
        };
    }

    // Крупный заголовок, как в iOS
    public static Panel MakeHeader(string title)
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = HeaderHeight, BackColor = Background };
        // Без отступов — ровно по краю карточек
        panel.Paint += (s, e) => TextRenderer.DrawText(e.Graphics, title, Title, new Point(-2, 0), Text, TextFormatFlags.NoPadding);
        RoundForm.MakeDraggable(panel);
        return panel;
    }

    // Единая сетка размеров
    public const int ControlHeight = 32;
    public const int Gap = 8;
    public const int HeaderHeight = 56;
    public const int RowGap = 14;

    // Серое поле поиска с лупой
    public static Panel MakeSearchBox(out TextBox box, bool large = false, bool onCard = false)
    {
        Color back = onCard ? FieldOnCard : Fill;
        int height = large ? 40 : ControlHeight;
        var font = large ? Large : Base;
        int iconLeft = large ? 13 : 10;
        int textLeft = large ? 40 : 32;
        var panel = new RoundPanel
        {
            Height = height,
            BackColor = back,
            Radius = large ? 10 : 9
        };
        box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = font,
            BackColor = back,
            ForeColor = Text
        };
        var textBox = box;
        panel.Controls.Add(box);
        // Лупа и текст — по центру поля
        int iconSize = large ? 16 : 14;
        panel.Paint += (s, e) => DrawMagnifier(e.Graphics, new Point(iconLeft + iconSize / 2, panel.Height / 2 + 1), iconSize, Muted);
        panel.Resize += (s, e) => textBox.SetBounds(textLeft, (panel.Height - textBox.Height) / 2, panel.Width - textLeft - 10, textBox.Height);
        panel.Click += (s, e) => textBox.Focus();
        return panel;
    }

    // Строка как в Настройках iPhone
    public const int RowHeight = 46;

    public static Panel MakeRow(string label, Control field, bool last = false, int labelWidth = 120)
    {
        var row = new Panel { Dock = DockStyle.Top, Height = RowHeight, BackColor = Theme.Surface, Padding = new Padding(16, 0, 10, 1) };
        var caption = new Label { Text = label, Dock = DockStyle.Left, Width = labelWidth, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Text, BackColor = Theme.Surface };
        Control holder = field;
        if (field is TextBox)
        {
            // Поле по центру строки
            holder = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(0, (RowHeight - field.PreferredSize.Height) / 2 + 1, 0, 0) };
            holder.Controls.Add(field);
            caption.Click += (s, e) => field.Focus();
            holder.Click += (s, e) => field.Focus();
        }
        holder.Dock = DockStyle.Fill;
        row.Controls.Add(holder);
        row.Controls.Add(caption);
        if (!last)
        {
            row.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.Separator);
                e.Graphics.DrawLine(pen, 16, row.Height - 1, row.Width, row.Height - 1);
            };
        }
        return row;
    }

    public static RoundPanel MakeGroup(params Panel[] rows)
    {
        var card = new RoundPanel { Dock = DockStyle.Top, BackColor = Theme.Surface, Radius = 12, Padding = new Padding(6, 4, 6, 4) };
        card.Height = rows.Length * RowHeight + 8;
        for (int i = rows.Length - 1; i >= 0; i--)
            card.Controls.Add(rows[i]);
        return card;
    }

    // Лупа линиями: точный центр
    public static void DrawMagnifier(Graphics g, Point center, int size, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float stroke = Math.Max(1.6f, size / 10f);
        float d = size * 0.68f;
        // Круг сверху слева, ручка вниз вправо
        float x = center.X - size / 2f + stroke / 2;
        float y = center.Y - size / 2f + stroke / 2;
        using var pen = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawEllipse(pen, x, y, d, d);
        float k = 0.7071f * d / 2;
        float cx = x + d / 2, cy = y + d / 2;
        g.DrawLine(pen, cx + k, cy + k, center.X + size / 2f - stroke / 2, center.Y + size / 2f - stroke / 2);
    }

    // Первые count элементов делят ширину поровну
    public static void StretchCards(FlowLayoutPanel panel, int count)
    {
        panel.Resize += (s, e) =>
        {
            int width = (panel.ClientSize.Width - 12 * (count - 1)) / count;
            for (int i = 0; i < count && i < panel.Controls.Count; i++)
            {
                var c = panel.Controls[i];
                c.Width = Math.Max(160, width);
                c.Margin = new Padding(0, 0, i == count - 1 ? 0 : 12, 0);
            }
        };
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

    // Цветная плитка с белым значком
    public static void DrawTile(Graphics g, Rectangle r, Color color, string glyph, Font font = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = RoundRect(r, r.Width / 4 + 1))
        using (var brush = new SolidBrush(color))
            g.FillPath(brush, path);
        TextRenderer.DrawText(g, glyph, font ?? IconsSmall, r, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    // Диалоги: фон и поля
    public static void ApplyToForm(Form form)
    {
        form.Font = Base;
        form.BackColor = Background;
        form.ForeColor = Text;
        ApplyToChildren(form);
    }

    static void ApplyToChildren(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is TextBox t)
                t.BorderStyle = BorderStyle.FixedSingle;
            else if (c is ComboBox combo)
                combo.FlatStyle = FlatStyle.Flat;
            ApplyToChildren(c);
        }
    }
}

// Белая карточка со скруглением
class RoundPanel : Panel
{
    public int Radius = 14;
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

enum ButtonKind { Primary, Tinted, Gray, Danger }

// Кнопка-капсула
class PillButton : Button
{
    public ButtonKind Kind;
    bool hover;
    bool down;

    public PillButton(string text, ButtonKind kind = ButtonKind.Tinted)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Kind = kind;
        Font = kind == ButtonKind.Primary ? Theme.Bold : Theme.Base;
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Margin = new Padding(0, 0, Theme.Gap, 0);
        Height = Theme.ControlHeight;
        Text = text;
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Width = Math.Max(76, TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + 32);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        (Color back, Color fore) = Kind switch
        {
            ButtonKind.Primary => (Theme.Accent, Color.White),
            ButtonKind.Danger => (Theme.DangerLight, Theme.Danger),
            ButtonKind.Gray => (Theme.Fill, Theme.Text),
            _ => (Theme.AccentLight, Theme.Accent)
        };
        if (!Enabled)
        {
            back = Theme.Fill;
            fore = Theme.Muted;
        }
        else if (down)
            back = ControlPaint.Dark(back, 0.08f);
        else if (hover)
            back = Kind == ButtonKind.Primary ? Theme.AccentDark : ControlPaint.Dark(back, 0.03f);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundRect(rect, Height / 2))
        using (var brush = new SolidBrush(back))
            g.FillPath(brush, path);
        TextRenderer.DrawText(g, Text, Font, rect, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

// Сегментированный переключатель
class Segmented : Control
{
    public readonly string[] Items;
    public event Action<int> Changed;
    int selected;
    int hover = -1;

    public int SelectedIndex
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public Segmented(params string[] items)
    {
        Items = items;
        Font = Theme.Base;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        Margin = new Padding(0, 0, 12, 0);
        // Ширина сегмента — по тексту
        widths = items.Select(i => TextRenderer.MeasureText(i, Theme.Bold).Width + 26).ToArray();
        Size = new Size(widths.Sum() + 4, 32);
    }

    readonly int[] widths;

    Rectangle SegmentRect(int index)
    {
        // Лишнюю ширину делим поровну
        int extra = (Width - 4 - widths.Sum()) / Items.Length;
        int x = 2;
        for (int i = 0; i < index; i++)
            x += widths[i] + extra;
        return new Rectangle(x, 2, widths[index] + extra, Height - 5);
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var track = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 9))
        using (var brush = new SolidBrush(Theme.Fill))
            g.FillPath(brush, track);

        for (int i = 0; i < Items.Length; i++)
        {
            var r = SegmentRect(i);
            if (i == selected)
            {
                // Белый «бегунок» с тенью
                using (var shadow = Theme.RoundRect(new Rectangle(r.X, r.Y + 1, r.Width - 1, r.Height), 7))
                using (var brush = new SolidBrush(Color.FromArgb(28, 0, 0, 0)))
                    g.FillPath(brush, shadow);
                using (var path = Theme.RoundRect(new Rectangle(r.X, r.Y, r.Width - 1, r.Height), 7))
                using (var brush = new SolidBrush(Theme.Knob))
                    g.FillPath(brush, path);
            }
            else if (i > 0 && i - 1 != selected)
            {
                using var pen = new Pen(Theme.SegmentLine);
                g.DrawLine(pen, r.X, r.Y + 8, r.X, r.Bottom - 8);
            }
            var color = i == selected || i == hover ? Theme.Text : Theme.SecondaryText;
            TextRenderer.DrawText(g, Items[i], i == selected ? Theme.Bold : Theme.Base, r, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }
}

// Тумблер как в iOS
class Toggle : Control
{
    bool isOn;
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
        Margin = new Padding(0, 0, 12, 0);
        Size = new Size(TextRenderer.MeasureText(text, Font).Width + 60, 32);
    }

    protected override void OnClick(EventArgs e)
    {
        isOn = !isOn;
        Invalidate();
        Changed?.Invoke();
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new Rectangle(0, (Height - 26) / 2, 44, 26);
        using (var path = Theme.RoundRect(track, 13))
        using (var brush = new SolidBrush(isOn ? Theme.Green : Theme.ToggleOff))
            g.FillPath(brush, path);
        var knob = new Rectangle(isOn ? track.Right - 24 : track.X + 2, track.Y + 2, 22, 22);
        using (var shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
            g.FillEllipse(shadow, knob.X, knob.Y + 1, knob.Width, knob.Height);
        g.FillEllipse(Brushes.White, knob);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(52, 0, Width - 52, Height), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

// Пункт бокового меню
class NavButton : Control
{
    public string Glyph;
    public Color TileColor;
    bool selected;
    bool hover;

    public bool Selected
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public NavButton(string glyph, string text, Color tile)
    {
        Glyph = glyph;
        Text = text;
        TileColor = tile;
        Font = Theme.Base;
        Height = 42;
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
        var rect = new Rectangle(10, 2, Width - 20, Height - 4);
        if (selected || hover)
        {
            using var path = Theme.RoundRect(rect, 10);
            using var brush = new SolidBrush(selected ? Theme.Accent : Theme.Hover);
            g.FillPath(brush, path);
        }
        Theme.DrawTile(g, new Rectangle(20, (Height - 28) / 2, 28, 28), selected ? Color.FromArgb(60, 255, 255, 255) : TileColor, Glyph);
        int right = Width - 64;
        if (badge > 0)
        {
            // Счётчик справа, как в iOS
            string count = badge > 999 ? "999+" : badge.ToString();
            int w = Math.Max(22, TextRenderer.MeasureText(count, Theme.Small).Width + 10);
            var pill = new Rectangle(Width - 22 - w, (Height - 20) / 2, w, 20);
            using (var path = Theme.RoundRect(pill, 10))
            using (var brush = new SolidBrush(selected ? Color.FromArgb(70, 255, 255, 255) : Theme.Fill))
                g.FillPath(brush, path);
            TextRenderer.DrawText(g, count, Theme.Small, pill, selected ? Color.White : Theme.SecondaryText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            right = pill.X - 62;
        }
        TextRenderer.DrawText(g, Text, selected ? Theme.Bold : Theme.Base, new Rectangle(58, 0, right, Height),
            selected ? Color.White : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    int badge;

    public int Badge
    {
        get => badge;
        set { if (badge != value) { badge = value; Invalidate(); } }
    }
}

// Карточка-действие: плитка, заголовок, пояснение
class ActionCard : Control
{
    public string Glyph;
    public string Description;
    public Color TileColor;
    bool hover;

    public ActionCard(string glyph, string title, string description, Color tile)
    {
        Glyph = glyph;
        Text = title;
        Description = description;
        TileColor = tile;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        Size = new Size(230, 60);
        Margin = new Padding(0, 0, 12, 0);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        // Наведение — чуть темнее, как нажатие в iOS
        using (var path = Theme.RoundRect(rect, 12))
        using (var brush = new SolidBrush(hover && Enabled ? Theme.CardHover : Theme.Surface))
            g.FillPath(brush, path);

        int tile = 30;
        Theme.DrawTile(g, new Rectangle(14, (Height - tile) / 2, tile, tile), Enabled ? TileColor : Theme.Gray, Glyph, Theme.IconsSmall);
        var color = Enabled ? Theme.Text : Theme.Muted;
        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        if (string.IsNullOrEmpty(Description))
            TextRenderer.DrawText(g, Text, Theme.Bold, new Rectangle(56, 0, Width - 66, Height), color, flags);
        else
        {
            TextRenderer.DrawText(g, Text, Theme.Bold, new Rectangle(56, Height / 2 - 20, Width - 66, 20), color, flags);
            TextRenderer.DrawText(g, Description, Theme.Small, new Rectangle(56, Height / 2, Width - 66, 18), Theme.Muted, flags);
        }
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
        strip.Bounds = new Rectangle(ClientSize.Width - 10, 0, 10, ClientSize.Height);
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
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct SCROLLINFO { public int cbSize, fMask, nMin, nMax, nPage, nPos, nTrackPos; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref SCROLLINFO info);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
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
        int size = Math.Max(36, track * info.nPage / range);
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
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int width = hover || dragOffset >= 0 ? 7 : 5;
        var r = new Rectangle(Width - width - 2, thumb.Y, width, thumb.Height);
        using var path = Theme.RoundRect(r, width / 2);
        using var brush = new SolidBrush(Color.FromArgb(hover || dragOffset >= 0 ? 110 : 70, Theme.Thumb));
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

// Меню в цветах темы
class MenuRenderer : ToolStripProfessionalRenderer
{
    public MenuRenderer() : base(new MenuColors()) { RoundedEdges = false; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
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