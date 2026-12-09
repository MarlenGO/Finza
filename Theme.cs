using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Finza;

// Оформление в духе iOS / macOS
static class Theme
{
    // Системные цвета Apple, светлая тема
    public static readonly Color Background = Color.FromArgb(242, 242, 247);
    public static readonly Color Surface = Color.White;
    public static readonly Color Sidebar = Color.FromArgb(242, 242, 247);
    public static readonly Color Border = Color.FromArgb(222, 222, 227);
    public static readonly Color Separator = Color.FromArgb(232, 232, 236);
    public static readonly Color Fill = Color.FromArgb(227, 227, 232);
    public static readonly Color FieldOnCard = Color.FromArgb(242, 242, 245);
    public static readonly Color Text = Color.FromArgb(0, 0, 0);
    public static readonly Color Muted = Color.FromArgb(134, 134, 139);
    public static readonly Color Accent = Color.FromArgb(0, 122, 255);
    public static readonly Color AccentDark = Color.FromArgb(0, 98, 214);
    public static readonly Color AccentLight = Color.FromArgb(226, 239, 255);
    public static readonly Color Hover = Color.FromArgb(232, 232, 237);
    public static readonly Color Warning = Color.FromArgb(255, 245, 220);
    public static readonly Color Danger = Color.FromArgb(255, 59, 48);
    public static readonly Color DangerLight = Color.FromArgb(255, 233, 232);
    public static readonly Color Green = Color.FromArgb(52, 199, 89);
    public static readonly Color Orange = Color.FromArgb(255, 149, 0);
    public static readonly Color Purple = Color.FromArgb(175, 82, 222);
    public static readonly Color Indigo = Color.FromArgb(88, 86, 214);
    public static readonly Color Teal = Color.FromArgb(48, 176, 199);
    public static readonly Color Pink = Color.FromArgb(255, 45, 85);
    public static readonly Color Gray = Color.FromArgb(142, 142, 147);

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

    // Таблица как в iOS: строки, тонкие линии, синее выделение
    public static void StyleList(ListView list)
    {
        list.BorderStyle = BorderStyle.None;
        list.Font = Base;
        list.BackColor = Surface;
        list.ForeColor = Text;
        list.FullRowSelect = true;
        list.OwnerDraw = true;
        list.HandleCreated += (s, e) => SetWindowTheme(list.Handle, "Explorer", null);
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
            var rect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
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

    // Узко — сжать, широко — растянуть последнюю
    public static void FitColumns(ListView list)
    {
        int count = list.Columns.Count;
        if (count == 0 || list.View != View.Details || list.ClientSize.Width < 50)
            return;
        var widths = new int[count];
        for (int i = 0; i < count; i++)
        {
            list.Columns[i].Tag ??= list.Columns[i].Width;   // желаемая ширина
            widths[i] = (int)list.Columns[i].Tag;
        }
        // Место под вертикальную прокрутку — всегда
        int available = list.Width - SystemInformation.VerticalScrollBarWidth - 4;
        int deficit = widths.Sum() - available;
        // Сначала широкая последняя, потом имя
        if (count > 1 && deficit > 0)
        {
            int cut = Math.Min(deficit, Math.Max(0, widths[count - 1] - 150));
            widths[count - 1] -= cut;
            deficit -= cut;
        }
        if (deficit > 0)
        {
            int cut = Math.Min(deficit, Math.Max(0, widths[0] - 150));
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
            using var pen = new Pen(inverted ? Color.White : Color.FromArgb(199, 199, 204), 1.5f);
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
    public static Panel MakeHeader(string title, string subtitle)
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Background };
        var titleLabel = MakeLabel(title, Title);
        titleLabel.Location = new Point(0, 2);
        var subLabel = MakeLabel(subtitle, Base, Muted);
        subLabel.Location = new Point(3, 56);
        panel.Controls.Add(titleLabel);
        panel.Controls.Add(subLabel);
        return panel;
    }

    // Серое поле поиска с лупой
    public static Panel MakeSearchBox(string placeholder, out TextBox box, bool large = false, bool onCard = false)
    {
        Color back = onCard ? FieldOnCard : Fill;
        var panel = new RoundPanel
        {
            Height = large ? 42 : 34,
            BackColor = back,
            Radius = 10,
            Padding = new Padding(large ? 40 : 32, large ? 11 : 8, 10, 0)
        };
        box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = large ? Large : Base,
            BackColor = back,
            ForeColor = Text
        };
        // Подсказка видна, пока поле пустое
        var hint = new Label
        {
            Text = placeholder,
            Font = box.Font,
            ForeColor = Muted,
            BackColor = back,
            AutoSize = true,
            Location = new Point(1, 0),
            Cursor = Cursors.IBeam
        };
        box.Controls.Add(hint);
        var textBox = box;
        textBox.TextChanged += (s, e) => hint.Visible = textBox.TextLength == 0;
        hint.Click += (s, e) => textBox.Focus();
        var icon = new Label
        {
            Text = GlyphSearch,
            Font = IconsSmall,
            ForeColor = Muted,
            BackColor = back,
            AutoSize = true,
            Location = new Point(large ? 14 : 10, large ? 13 : 10)
        };
        panel.Controls.Add(box);
        panel.Controls.Add(icon);
        panel.Click += (s, e) => textBox.Focus();
        icon.Click += (s, e) => textBox.Focus();
        return panel;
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
        Margin = new Padding(0, 0, 8, 0);
        Height = 34;
        Text = text;
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Width = Math.Max(80, TextRenderer.MeasureText(Text, Font).Width + 34);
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
                using (var brush = new SolidBrush(Color.White))
                    g.FillPath(brush, path);
            }
            else if (i > 0 && i - 1 != selected)
            {
                using var pen = new Pen(Color.FromArgb(200, 200, 205));
                g.DrawLine(pen, r.X, r.Y + 8, r.X, r.Bottom - 8);
            }
            var color = i == selected || i == hover ? Theme.Text : Color.FromArgb(60, 60, 67);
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
        using (var brush = new SolidBrush(isOn ? Theme.Green : Color.FromArgb(220, 220, 225)))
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
        TextRenderer.DrawText(g, Text, selected ? Theme.Bold : Theme.Base, new Rectangle(58, 0, Width - 64, Height),
            selected ? Color.White : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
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
        Size = new Size(230, 100);
        Margin = new Padding(0, 0, 12, 12);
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
        using (var path = Theme.RoundRect(rect, 14))
        using (var brush = new SolidBrush(hover && Enabled ? Color.FromArgb(250, 250, 252) : Theme.Surface))
        {
            g.FillPath(brush, path);
            if (hover && Enabled)
            {
                using var pen = new Pen(Theme.Border);
                g.DrawPath(pen, path);
            }
        }

        Theme.DrawTile(g, new Rectangle(16, 18, 34, 34), Enabled ? TileColor : Theme.Gray, Glyph, Theme.Icons);
        TextRenderer.DrawText(g, Text, Theme.Headline, new Rectangle(62, 16, Width - 72, 24),
            Enabled ? Theme.Text : Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, Description, Theme.Small, new Rectangle(62, 40, Width - 72, Height - 46), Theme.Muted,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }
}
