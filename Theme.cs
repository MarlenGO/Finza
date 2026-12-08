using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Finza;

// Цвета, шрифты и общие элементы
static class Theme
{
    public static readonly Color Background = Color.FromArgb(246, 247, 249);
    public static readonly Color Surface = Color.White;
    public static readonly Color Sidebar = Color.FromArgb(237, 240, 245);
    public static readonly Color Border = Color.FromArgb(222, 226, 232);
    public static readonly Color Text = Color.FromArgb(28, 32, 38);
    public static readonly Color Muted = Color.FromArgb(108, 114, 126);
    public static readonly Color Accent = Color.FromArgb(52, 108, 240);
    public static readonly Color AccentDark = Color.FromArgb(38, 88, 210);
    public static readonly Color AccentLight = Color.FromArgb(228, 236, 254);
    public static readonly Color Hover = Color.FromArgb(226, 230, 237);
    public static readonly Color Warning = Color.FromArgb(255, 244, 214);
    public static readonly Color Danger = Color.FromArgb(200, 50, 50);

    public static readonly Font Base = new Font("Segoe UI", 10f);
    public static readonly Font Small = new Font("Segoe UI", 9f);
    public static readonly Font Bold = new Font("Segoe UI Semibold", 10f);
    public static readonly Font Title = new Font("Segoe UI Semibold", 18f);
    public static readonly Font Large = new Font("Segoe UI", 12f);
    public static readonly Font Mono = new Font("Consolas", 10.5f);
    public static readonly Font Icons = new Font(IconFontName(), 12f);
    public static readonly Font IconsLarge = new Font(IconFontName(), 20f);

    // Значки из системного шрифта Segoe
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

    static string IconFontName()
    {
        using var fonts = new System.Drawing.Text.InstalledFontCollection();
        bool fluent = fonts.Families.Any(f => f.Name == "Segoe Fluent Icons");
        return fluent ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

    // Список: без рамок, высокие строки, мягкое выделение
    public static void StyleList(ListView list)
    {
        list.BorderStyle = BorderStyle.None;
        list.Font = Base;
        list.BackColor = Surface;
        list.ForeColor = Text;
        list.FullRowSelect = true;
        list.HandleCreated += (s, e) => SetWindowTheme(list.Handle, "Explorer", null);
    }

    public static Button MakeButton(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            Font = primary ? Bold : Base,
            Cursor = Cursors.Hand,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = primary ? Accent : Surface,
            ForeColor = primary ? Color.White : Text,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? AccentDark : Hover;
        button.FlatAppearance.MouseDownBackColor = primary ? AccentDark : Border;
        return button;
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

    // Заголовок страницы с пояснением
    public static Panel MakeHeader(string title, string subtitle)
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Background };
        var titleLabel = MakeLabel(title, Title);
        titleLabel.Location = new Point(0, 4);
        var subLabel = MakeLabel(subtitle, Base, Muted);
        subLabel.Location = new Point(2, 46);
        panel.Controls.Add(titleLabel);
        panel.Controls.Add(subLabel);
        return panel;
    }

    // Поле ввода с иконкой и рамкой
    public static Panel MakeSearchBox(string placeholder, out TextBox box, bool large = false)
    {
        var panel = new RoundPanel
        {
            Height = large ? 46 : 36,
            BackColor = Surface,
            Padding = new Padding(large ? 46 : 38, large ? 12 : 8, 10, 0)
        };
        box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = large ? Large : Base,
            BackColor = Surface,
            ForeColor = Text
        };
        // Подсказка видна и при фокусе, пока поле пустое
        var hint = new Label
        {
            Text = placeholder,
            Font = box.Font,
            ForeColor = Muted,
            BackColor = Surface,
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
            Font = Icons,
            ForeColor = Muted,
            AutoSize = true,
            Location = new Point(large ? 14 : 11, large ? 13 : 9)
        };
        panel.Controls.Add(box);
        panel.Controls.Add(icon);
        var inner = box;
        panel.Click += (s, e) => inner.Focus();
        icon.Click += (s, e) => inner.Focus();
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
        int d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // Простые формы: шрифт и плоские кнопки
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
            if (c is Button b && b.FlatStyle != FlatStyle.Flat)
            {
                bool primary = b == (parent.FindForm()?.AcceptButton as Button) || b.Text == "ОК" || b.Text == "Сохранить";
                b.FlatStyle = FlatStyle.Flat;
                b.BackColor = primary ? Accent : Surface;
                b.ForeColor = primary ? Color.White : Text;
                b.FlatAppearance.BorderColor = primary ? Accent : Border;
                b.FlatAppearance.MouseOverBackColor = primary ? AccentDark : Hover;
                b.Cursor = Cursors.Hand;
                b.Height = 34;
                b.MinimumSize = new Size(96, 34);
            }
            else if (c is TextBox t)
            {
                t.BorderStyle = BorderStyle.FixedSingle;
            }
            ApplyToChildren(c);
        }
    }
}

// Белая карточка со скруглёнными углами
class RoundPanel : Panel
{
    public int Radius = 8;
    public Color BorderColor = Theme.Border;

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
        using var pen = new Pen(BorderColor);
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);
    }
}

// Кнопка-фильтр («чип»)
class Chip : Control
{
    bool selected;
    bool hover;

    public bool Selected
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public Chip(string text)
    {
        Text = text;
        Font = Theme.Base;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        Margin = new Padding(0, 0, 6, 0);
        var size = TextRenderer.MeasureText(text, Font);
        Size = new Size(size.Width + 24, 32);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.Background);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundRect(rect, 15);
        Color back = selected ? Theme.Accent : hover ? Theme.Hover : Theme.Surface;
        using (var brush = new SolidBrush(back))
            e.Graphics.FillPath(brush, path);
        if (!selected)
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawPath(pen, path);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, rect, selected ? Color.White : Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// Пункт бокового меню
class NavButton : Control
{
    public string Glyph;
    bool selected;
    bool hover;

    public bool Selected
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public NavButton(string glyph, string text)
    {
        Glyph = glyph;
        Text = text;
        Font = Theme.Base;
        Height = 40;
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
        var rect = new Rectangle(8, 2, Width - 16, Height - 4);
        if (selected || hover)
        {
            using var path = Theme.RoundRect(rect, 6);
            using var brush = new SolidBrush(selected ? Theme.Surface : Theme.Hover);
            g.FillPath(brush, path);
        }
        if (selected)
        {
            using var accent = new SolidBrush(Theme.Accent);
            g.FillRectangle(accent, 8, 12, 3, Height - 24);
        }
        var color = selected ? Theme.Accent : Theme.Text;
        TextRenderer.DrawText(g, Glyph, Theme.Icons, new Rectangle(20, 0, 28, Height), color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        TextRenderer.DrawText(g, Text, selected ? Theme.Bold : Theme.Base, new Rectangle(54, 0, Width - 60, Height), Theme.Text,
            TextFormatFlags.VerticalCenter);
    }
}

// Карточка-действие: иконка, заголовок, пояснение
class ActionCard : Control
{
    public string Glyph;
    public string Description;
    bool hover;

    public ActionCard(string glyph, string title, string description)
    {
        Glyph = glyph;
        Text = title;
        Description = description;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        Size = new Size(230, 100);
        Margin = new Padding(0, 0, 12, 12);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundRect(rect, 10))
        {
            using var brush = new SolidBrush(Theme.Surface);
            using var pen = new Pen(hover ? Theme.Accent : Theme.Border, hover ? 1.5f : 1f);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        // Кружок с иконкой
        var circle = new Rectangle(14, 16, 40, 40);
        using (var brush = new SolidBrush(Theme.AccentLight))
            g.FillEllipse(brush, circle);
        TextRenderer.DrawText(g, Glyph, Theme.Icons, circle, Theme.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        TextRenderer.DrawText(g, Text, Theme.Bold, new Rectangle(66, 14, Width - 76, 22), Theme.Text, TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, Description, Theme.Small, new Rectangle(66, 36, Width - 76, Height - 42), Theme.Muted,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }
}
