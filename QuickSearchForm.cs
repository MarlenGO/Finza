using System.Drawing.Drawing2D;

namespace Finza;

// Мини-поиск поверх всех окон (Alt+Shift+F)
class QuickSearchForm : RoundForm
{
    const int BoxHeight = 76;
    const int RowHeight = 52;
    const int MaxRows = 8;

    readonly TextBox box = new TextBox
    {
        BorderStyle = BorderStyle.None,
        Dock = DockStyle.Fill,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text
    };
    readonly ListBox list = new ListBox
    {
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = RowHeight,
        IntegralHeight = false,
        BackColor = Theme.Surface
    };
    readonly Panel results = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(10, 4, 10, 10) };
    readonly Panel line = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Separator };
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 120 };
    readonly Font nameFont = new Font(Theme.Base.FontFamily, 11f);
    List<FileRow> rows = new();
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
        Width = 820;
        Height = BoxHeight;
        Padding = new Padding(1);

        box.Font = new Font(Theme.Base.FontFamily, 20f);
        var icon = new Label
        {
            Text = Theme.GlyphSearch,
            Font = Theme.IconsLarge,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            Dock = DockStyle.Left,
            Width = 64,
            TextAlign = ContentAlignment.MiddleCenter
        };
        var top = new Panel { Dock = DockStyle.Top, Height = BoxHeight - 2, BackColor = Theme.Surface, Padding = new Padding(0, 21, 24, 0) };
        top.Controls.Add(box);
        top.Controls.Add(icon);
        MakeDraggable(top);
        MakeDraggable(icon);

        results.Controls.Add(list);
        results.Controls.Add(line);
        Controls.Add(results);
        Controls.Add(top);

        list.DrawItem += DrawRow;
        list.DoubleClick += (s, e) => OpenSelected(false);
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
            ShowRows(found);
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
        results.Visible = rows.Count > 0;
        Height = rows.Count == 0 ? BoxHeight : BoxHeight + 15 + Math.Min(rows.Count, MaxRows) * RowHeight;
    }

    void DrawRow(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= rows.Count)
            return;
        var g = e.Graphics;
        var row = rows[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var back = new SolidBrush(Theme.Surface))
            g.FillRectangle(back, e.Bounds);
        if (selected)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = Theme.RoundRect(new Rectangle(e.Bounds.X, e.Bounds.Y + 1, e.Bounds.Width - 1, e.Bounds.Height - 2), 10);
            using var brush = new SolidBrush(Theme.Accent);
            g.FillPath(brush, path);
        }

        var images = ShellIcons.Small;
        int index = ShellIcons.GetIndex(row.Name, row.IsDir);
        int x = e.Bounds.X + 14;
        if (index >= 0 && index < images.Images.Count)
            images.Draw(g, x, e.Bounds.Y + (e.Bounds.Height - images.ImageSize.Height) / 2, index);
        x += images.ImageSize.Width + 14;

        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        int width = e.Bounds.Right - x - 14;
        TextRenderer.DrawText(g, row.Name, nameFont, new Rectangle(x, e.Bounds.Y + 7, width, 22),
            selected ? Color.White : Theme.Text, flags);
        string folder = Path.GetDirectoryName(row.Path) ?? "";
        TextRenderer.DrawText(g, folder, Theme.Small, new Rectangle(x, e.Bounds.Y + 28, width, 18),
            selected ? Color.FromArgb(225, 236, 255) : Theme.Muted, TextFormatFlags.PathEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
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
