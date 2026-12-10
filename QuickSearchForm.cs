using System.Drawing.Drawing2D;

namespace Finza;

// Мини-поиск поверх всех окон (Alt+Shift+F)
class QuickSearchForm : RoundForm
{
    static readonly int BoxHeight = Theme.S(52);
    static readonly int RowHeight = Theme.S(44);
    const int MaxRows = 8;

    readonly TextBox box = new TextBox
    {
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        Font = Theme.Large
    };
    readonly ListBox list = new ListBox
    {
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = RowHeight,
        IntegralHeight = false,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text
    };
    readonly Panel results = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(Theme.S(6), Theme.S(6), Theme.S(6), Theme.S(6)) };
    readonly Label footer = new Label { Dock = DockStyle.Bottom, Height = Theme.S(28), Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Theme.Sidebar, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Theme.S(14), 0, 0, 0),
        Text = "Enter открыть    Ctrl+Enter показать в папке    Esc закрыть" };
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 120 };
    readonly Panel resultsHost;
    List<FileRow> rows = new();
    string[] words = Array.Empty<string>();
    int version;

    public QuickSearchForm()
    {
        Resizable = false;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Surface;
        Text = "Finza";
        Width = Theme.S(680);
        Height = BoxHeight;
        Padding = new Padding(1);

        var top = new Panel { Dock = DockStyle.Top, Height = BoxHeight - 2, BackColor = Theme.Surface };
        top.Controls.Add(box);
        // Значок поиска слева
        top.Paint += (s, e) => Theme.DrawGlyph(e.Graphics, Theme.GlyphSearch, new Rectangle(Theme.S(14), 0, Theme.S(20), top.Height), Theme.Muted, Theme.Icons);
        top.Resize += (s, e) => box.SetBounds(Theme.S(46), (top.Height - box.Height) / 2, top.Width - Theme.S(46) - Theme.S(16), box.Height);
        MakeDraggable(top);

        results.Controls.Add(list);
        resultsHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        resultsHost.Controls.Add(results);
        resultsHost.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Separator });
        resultsHost.Controls.Add(footer);
        Controls.Add(resultsHost);
        Controls.Add(top);

        list.DrawItem += DrawRow;
        list.DoubleClick += (s, e) => OpenSelected(false);
        list.MouseMove += (s, e) =>
        {
            // Наведение — выбор
            int index = list.IndexFromPoint(e.Location);
            if (index >= 0 && index != list.SelectedIndex)
                list.SelectedIndex = index;
        };
        box.TextChanged += (s, e) =>
        {
            timer.Stop();
            timer.Start();
        };
        timer.Tick += (s, e) =>
        {
            timer.Stop();
            Search();
        };
        box.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                Hide();
            else if (e.KeyCode == Keys.Down)
                Step(1);
            else if (e.KeyCode == Keys.Up)
                Step(-1);
            else if (e.KeyCode == Keys.PageDown)
                Step(MaxRows);
            else if (e.KeyCode == Keys.PageUp)
                Step(-MaxRows);
            else if (e.KeyCode == Keys.Enter)
                OpenSelected(e.Control);
            else
                return;
            e.SuppressKeyPress = true;
            e.Handled = true;
        };
        list.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                OpenSelected(e.Control);
            else if (e.KeyCode == Keys.Escape)
                Hide();
        };
        Deactivate += (s, e) => Hide();
        ShowRows(new List<FileRow>());
    }

    // Показать или спрятать
    public void Toggle()
    {
        if (Visible && ContainsFocus)
        {
            Hide();
            return;
        }
        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(screen.X + (screen.Width - Width) / 2, screen.Y + screen.Height / 5);
        Show();
        Activate();
        box.Focus();
        box.SelectAll();
    }

    void Step(int delta)
    {
        if (rows.Count == 0)
            return;
        list.SelectedIndex = Math.Clamp(list.SelectedIndex + delta, 0, rows.Count - 1);
    }

    void OpenSelected(bool inFolder)
    {
        if (list.SelectedIndex < 0 || list.SelectedIndex >= rows.Count)
            return;
        string path = rows[list.SelectedIndex].Path;
        Hide();
        if (inFolder)
            ShellUtil.ShowInExplorer(path);
        else
            ShellUtil.Open(path);
    }

    async void Search()
    {
        int my = ++version;
        string text = box.Text.Trim();
        if (text.Length == 0)
        {
            ShowRows(new List<FileRow>());
            return;
        }
        List<FileRow> found;
        try
        {
            found = await Task.Run(() => SearchPanel.Query(text, null, null).Take(200).ToList());
        }
        catch
        {
            found = new List<FileRow>();
        }
        if (my == version)
        {
            words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            ShowRows(found);
        }
    }

    void ShowRows(List<FileRow> found)
    {
        rows = found;
        list.BeginUpdate();
        list.Items.Clear();
        foreach (var row in rows)
            list.Items.Add(row.Name);
        list.EndUpdate();
        if (rows.Count > 0)
            list.SelectedIndex = 0;
        bool any = rows.Count > 0;
        resultsHost.Visible = any;
        Height = !any ? BoxHeight : BoxHeight + 1 + results.Padding.Vertical + Math.Min(rows.Count, MaxRows) * RowHeight + footer.Height + 2;
    }

    void DrawRow(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= rows.Count)
            return;
        var g = e.Graphics;
        var row = rows[e.Index];
        var r = e.Bounds;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var back = new SolidBrush(Theme.Surface))
            g.FillRectangle(back, r);
        if (selected)
        {
            // Заливка и метка слева
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.RoundRect(new Rectangle(r.X, r.Y + 1, r.Width - 1, r.Height - 2), Theme.Radius))
            using (var brush = new SolidBrush(Theme.Selection))
                g.FillPath(brush, path);
            using (var path = Theme.RoundRect(new Rectangle(r.X, r.Y + r.Height / 2 - Theme.S(8), Theme.S(3), Theme.S(16)), Theme.S(1)))
            using (var brush = new SolidBrush(Theme.Accent))
                g.FillPath(brush, path);
            g.SmoothingMode = SmoothingMode.None;
        }

        var images = ShellIcons.Small;
        int index = ShellIcons.GetIndex(row.Name, row.IsDir);
        int x = r.X + Theme.S(12);
        if (index >= 0 && index < images.Images.Count)
            images.Draw(g, x, r.Y + (r.Height - images.ImageSize.Height) / 2, index);
        x += images.ImageSize.Width + Theme.S(4);

        int width = r.Right - x - Theme.S(12);
        int lineH = Theme.Base.Height;
        int smallH = Theme.Small.Height;
        int y = r.Y + (r.Height - lineH - smallH) / 2;
        var nameRect = new Rectangle(x, y, width, lineH);
        Theme.DrawMatch(g, row.Name, nameRect, words);
        TextRenderer.DrawText(g, row.Name, Theme.Base, nameRect, Theme.Text,
            TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        string folder = Path.GetDirectoryName(row.Path) ?? "";
        TextRenderer.DrawText(g, folder, Theme.Small, new Rectangle(x, y + lineH, width, smallH), Theme.Muted,
            TextFormatFlags.PathEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Только прятать
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }
}
