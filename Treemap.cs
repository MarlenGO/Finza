using System.Drawing.Drawing2D;

namespace Finza;

class TreemapItem
{
    public string Label;
    public long Size;
    public Color Color;
    public string Path;       // null — «остальное»
    public bool IsFolder;
    public string Detail;
}

// Карта места: прямоугольник по размеру
class Treemap : Control
{
    public event Action<TreemapItem> ItemHovered;
    public event Action<TreemapItem> ItemClicked;
    public event Action<TreemapItem, Point> ItemMenu;

    List<TreemapItem> items = new();
    readonly List<(RectangleF Rect, TreemapItem Item)> cells = new();
    int hover = -1;

    public Treemap()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Cursor = Cursors.Hand;
    }

    public void SetItems(List<TreemapItem> list)
    {
        items = list.Where(i => i.Size > 0).OrderByDescending(i => i.Size).ToList();
        hover = -1;
        Relayout();
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Relayout();
    }

    void Relayout()
    {
        cells.Clear();
        if (items.Count == 0 || Width < 10 || Height < 10)
            return;
        var rect = new RectangleF(0, 0, Width, Height);
        double total = items.Sum(i => (double)i.Size);
        double scale = rect.Width * rect.Height / total;
        var areas = items.Select(i => i.Size * scale).ToList();

        // Squarified: ряды с наименее вытянутыми ячейками
        int start = 0;
        while (start < items.Count && rect.Width > 1 && rect.Height > 1)
        {
            double side = Math.Min(rect.Width, rect.Height);
            int end = start + 1;
            double sum = areas[start];
            double worst = Worst(areas, start, end, sum, side);
            while (end < items.Count)
            {
                double next = Worst(areas, start, end + 1, sum + areas[end], side);
                if (next > worst)
                    break;
                sum += areas[end];
                worst = next;
                end++;
            }
            double thick = sum / side;
            if (rect.Width >= rect.Height)
            {
                float y = rect.Y;
                for (int k = start; k < end; k++)
                {
                    float h = (float)(areas[k] / thick);
                    cells.Add((new RectangleF(rect.X, y, (float)thick, h), items[k]));
                    y += h;
                }
                rect = new RectangleF(rect.X + (float)thick, rect.Y, rect.Width - (float)thick, rect.Height);
            }
            else
            {
                float x = rect.X;
                for (int k = start; k < end; k++)
                {
                    float w = (float)(areas[k] / thick);
                    cells.Add((new RectangleF(x, rect.Y, w, (float)thick), items[k]));
                    x += w;
                }
                rect = new RectangleF(rect.X, rect.Y + (float)thick, rect.Width, rect.Height - (float)thick);
            }
            start = end;
        }
    }

    static double Worst(List<double> areas, int from, int to, double sum, double side)
    {
        double max = 0, min = double.MaxValue;
        for (int i = from; i < to; i++)
        {
            max = Math.Max(max, areas[i]);
            min = Math.Min(min, areas[i]);
        }
        double s2 = sum * sum, w2 = side * side;
        return Math.Max(w2 * max / s2, s2 / (w2 * min));
    }

    int IndexAt(Point p)
    {
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i].Rect.Contains(p))
                return i;
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = IndexAt(e.Location);
        if (i == hover)
            return;
        hover = i;
        Invalidate();
        ItemHovered?.Invoke(i < 0 ? null : cells[i].Item);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = -1;
        Invalidate();
        ItemHovered?.Invoke(null);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int i = IndexAt(e.Location);
        if (i < 0)
            return;
        if (e.Button == MouseButtons.Left)
            ItemClicked?.Invoke(cells[i].Item);
        else if (e.Button == MouseButtons.Right)
            ItemMenu?.Invoke(cells[i].Item, e.Location);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < cells.Count; i++)
        {
            var (rf, item) = cells[i];
            var r = Rectangle.Round(new RectangleF(rf.X + 1.5f, rf.Y + 1.5f, rf.Width - 3, rf.Height - 3));
            if (r.Width < 1 || r.Height < 1)
                continue;
            Color color = item.Color;
            if (i == hover)
                color = Theme.Dark ? ControlPaint.Light(color, 0.25f) : ControlPaint.Dark(color, 0.12f);
            using (var brush = new SolidBrush(color))
            {
                if (r.Width > 10 && r.Height > 10)
                {
                    using var path = Theme.RoundRect(r, Theme.S(2));
                    g.FillPath(brush, path);
                }
                else
                    g.FillRectangle(brush, r);
            }
            // Подпись, если влезает
            if (r.Width > Theme.S(56) && r.Height > Theme.S(22))
            {
                // Тёмный текст на светлой плитке
                bool light = color.GetBrightness() > 0.62f;
                var ink = light ? Color.FromArgb(27, 27, 27) : Color.White;
                var text = new Rectangle(r.X + Theme.S(8), r.Y + Theme.S(5), r.Width - Theme.S(14), r.Height - Theme.S(8));
                var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(g, item.Label, Theme.Bold, text, ink, flags);
                if (r.Height > Theme.S(42))
                    TextRenderer.DrawText(g, ShellUtil.FormatSize(item.Size), Theme.Small,
                        new Rectangle(text.X, text.Y + Theme.S(20), text.Width, Theme.S(18)), Color.FromArgb(215, ink), flags);
            }
        }
    }
}

// Карточка диска
class DriveCard : Control
{
    public readonly DriveInfo Drive;
    public string LastScan = "";
    bool selected;
    bool hover;

    public bool Selected
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public DriveCard(DriveInfo drive)
    {
        Drive = drive;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(Theme.S(240), Theme.S(84));
        Margin = new Padding(0, 0, Theme.Gap, 0);
        Cursor = Cursors.Hand;
        UpdateInfo();
    }

    public long Total => total;
    public long Free => free;
    long total, free;
    string label = "";

    // Сеть может отвечать долго — читаем раз
    public void UpdateInfo()
    {
        try
        {
            total = Drive.TotalSize;
            free = Drive.TotalFreeSpace;
            label = Drive.VolumeLabel;
        }
        catch { }
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Рамка, выбранный — синяя
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundRect(rect, Theme.CardRadius))
        using (var brush = new SolidBrush(hover && !selected ? Theme.Hover : Theme.Surface))
        using (var pen = new Pen(selected ? Theme.Accent : Theme.Border, selected ? 2f : 1f))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
        g.SmoothingMode = SmoothingMode.None;

        long used = total - free;
        double share = total > 0 ? (double)used / total : 0;
        int pad = Theme.S(14);

        string name = Drive.Name.TrimEnd('\\') + (label.Length > 0 ? "  " + label : "");
        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        int line = Theme.S(20);
        TextRenderer.DrawText(g, name, Theme.Bold, new Rectangle(pad, Theme.S(10), Width - pad * 2 - Theme.S(48), line), Theme.Text, flags);
        TextRenderer.DrawText(g, $"{share:P0}", Theme.Base, new Rectangle(Width - pad - Theme.S(48), Theme.S(10), Theme.S(48), line), share > 0.9 ? Theme.Danger : Theme.SecondaryText, flags | TextFormatFlags.Right);
        TextRenderer.DrawText(g, $"{ShellUtil.FormatSize(free)} свободно из {ShellUtil.FormatSize(total)}", Theme.Small, new Rectangle(pad, Theme.S(30), Width - pad * 2, Theme.S(18)), Theme.Muted, flags);

        // Полоса заполнения
        var bar = new Rectangle(pad, Theme.S(52), Width - pad * 2, Theme.S(4));
        using (var brush = new SolidBrush(Theme.Fill))
            g.FillRectangle(brush, bar);
        if (share > 0)
        {
            var fill = new Rectangle(bar.X, bar.Y, Math.Max(2, (int)(bar.Width * share)), bar.Height);
            using var brush = new SolidBrush(share > 0.9 ? Theme.Danger : Theme.Accent);
            g.FillRectangle(brush, fill);
        }
        TextRenderer.DrawText(g, LastScan, Theme.Small, new Rectangle(pad, Theme.S(60), Width - pad * 2, Theme.S(18)), Theme.Muted, flags);
    }
}
