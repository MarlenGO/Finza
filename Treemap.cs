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
                    using var path = Theme.RoundRect(r, 5);
                    g.FillPath(brush, path);
                }
                else
                    g.FillRectangle(brush, r);
            }
            // Подпись, если влезает
            if (r.Width > 56 && r.Height > 22)
            {
                var text = new Rectangle(r.X + 8, r.Y + 5, r.Width - 14, r.Height - 8);
                var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
                TextRenderer.DrawText(g, item.Label, Theme.Bold, text, Color.White, flags);
                if (r.Height > 42)
                    TextRenderer.DrawText(g, ShellUtil.FormatSize(item.Size), Theme.Small,
                        new Rectangle(text.X, text.Y + 20, text.Width, 18), Color.FromArgb(225, 255, 255, 255), flags);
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
        Size = new Size(250, 92);
        Margin = new Padding(0, 0, 12, 0);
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
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundRect(rect, 12))
        using (var brush = new SolidBrush(hover && !selected ? Theme.CardHover : Theme.Surface))
        {
            g.FillPath(brush, path);
            if (selected)
            {
                using var pen = new Pen(Theme.Accent, 2f);
                using var inner = Theme.RoundRect(new Rectangle(1, 1, Width - 3, Height - 3), 11);
                g.DrawPath(pen, inner);
            }
        }

        long used = total - free;
        double share = total > 0 ? (double)used / total : 0;

        Theme.DrawTile(g, new Rectangle(14, 14, 28, 28), Theme.Gray, Theme.GlyphDrive);
        string name = Drive.Name.TrimEnd('\\') + (label.Length > 0 ? "  " + label : "");
        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(g, name, Theme.Bold, new Rectangle(52, 12, Width - 110, 20), Theme.Text, flags);
        TextRenderer.DrawText(g, $"{share:P0}", Theme.Bold, new Rectangle(Width - 62, 12, 48, 20), share > 0.9 ? Theme.Danger : Theme.Muted, flags | TextFormatFlags.Right);
        TextRenderer.DrawText(g, $"{ShellUtil.FormatSize(free)} свободно из {ShellUtil.FormatSize(total)}", Theme.Small, new Rectangle(52, 30, Width - 64, 16), Theme.Muted, flags);

        // Полоса заполнения
        var bar = new Rectangle(14, 54, Width - 28, 6);
        using (var path = Theme.RoundRect(bar, 3))
        using (var brush = new SolidBrush(Theme.Fill))
            g.FillPath(brush, path);
        if (share > 0)
        {
            var fill = new Rectangle(bar.X, bar.Y, Math.Max(6, (int)(bar.Width * share)), bar.Height);
            using var path = Theme.RoundRect(fill, 3);
            using var brush = new SolidBrush(share > 0.9 ? Theme.Danger : share > 0.75 ? Theme.Orange : Theme.Accent);
            g.FillPath(brush, path);
        }
        TextRenderer.DrawText(g, LastScan, Theme.Small, new Rectangle(14, 66, Width - 28, 18), Theme.Muted, flags);
    }
}
