using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Finza;

// Окно без рамки Windows: скругление, тень, свои кнопки
class RoundForm : Form
{
    public bool Resizable = true;
    const int Edge = 6;          // зона растягивания
    const int Radius = 10;

    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    static readonly bool Win11 = Environment.OSVersion.Version.Build >= 22000;

    public RoundForm()
    {
        FormBorderStyle = FormBorderStyle.Sizable;
        BackColor = Theme.Background;
        Font = Theme.Base;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Без системного заголовка и его кнопок
            cp.Style &= ~0x00C00000;
            if (!Win11)
                cp.ClassStyle |= 0x20000;   // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Win11)
        {
            int round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, 4);
        }
        UpdateRegion();
    }

    FormWindowState lastState;
    Size normalSize;
    bool restoring;

    protected override void OnSizeChanged(EventArgs e)
    {
        // Запомнить обычный размер окна
        if (WindowState == FormWindowState.Normal && lastState != FormWindowState.Normal && IsHandleCreated)
        {
            restoring = true;
            BeginInvoke(() => restoring = false);
        }
        else if (WindowState == FormWindowState.Normal && !restoring)
            normalSize = Size;
        lastState = WindowState;
        base.OnSizeChanged(e);
        UpdateRegion();
    }

    // Рамки нет — размер окна равен клиентскому
    protected override Size SizeFromClientSize(Size clientSize) => clientSize;

    protected override void SetClientSizeCore(int x, int y)
    {
        Size = new Size(x, y);
    }

    // Развёрнутое не трогать, иначе WinForms запомнит размер с рамкой
    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (IsHandleCreated && WindowState == FormWindowState.Maximized)
            return;
        // WinForms возвращает размер с рамкой
        if (restoring && normalSize != Size.Empty)
        {
            width = normalSize.Width;
            height = normalSize.Height;
        }
        base.SetBoundsCore(x, y, width, height, specified);
    }

    void UpdateRegion()
    {
        if (!IsHandleCreated || Win11)
            return;
        if (WindowState == FormWindowState.Maximized)
            SetWindowRgn(Handle, IntPtr.Zero, true);
        else
            SetWindowRgn(Handle, CreateRoundRectRgn(0, 0, Width + 1, Height + 1, Radius * 2, Radius * 2), true);
    }

    // Тонкая обводка по краю
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (WindowState == FormWindowState.Maximized)
            return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
        using var pen = new Pen(Color.FromArgb(205, 205, 210));
        e.Graphics.DrawPath(pen, path);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCCALCSIZE = 0x83, WM_NCHITTEST = 0x84, WM_NCACTIVATE = 0x86;
        if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
        {
            // Всё окно — клиентская часть
            if (WindowState == FormWindowState.Maximized)
            {
                int pad = GetSystemMetrics(92);
                int fx = GetSystemMetrics(32) + pad, fy = GetSystemMetrics(33) + pad;
                var r = Marshal.PtrToStructure<RECT>(m.LParam);
                r.Left += fx; r.Top += fy; r.Right -= fx; r.Bottom -= fy;
                Marshal.StructureToPtr(r, m.LParam, false);
            }
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == 0x24)
        {
            // Развёрнуто — до панели задач
            base.WndProc(ref m);
            var screen = Screen.FromHandle(Handle);
            var work = screen.WorkingArea;
            var mon = screen.Bounds;
            int pad = GetSystemMetrics(92);
            int fx = GetSystemMetrics(32) + pad, fy = GetSystemMetrics(33) + pad;
            var info = Marshal.PtrToStructure<MINMAXINFO>(m.LParam);
            info.MaxPosition = new Point(work.Left - mon.Left - fx, work.Top - mon.Top - fy);
            info.MaxSize = new Point(work.Width + 2 * fx, work.Height + 2 * fy);
            Marshal.StructureToPtr(info, m.LParam, false);
            return;
        }
        if (m.Msg == WM_NCACTIVATE)
        {
            // Без перерисовки рамки
            m.Result = (IntPtr)1;
            return;
        }
        if (m.Msg == WM_NCHITTEST)
        {
            var p = PointToClient(new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
            m.Result = (IntPtr)HitTest(p);
            return;
        }
        base.WndProc(ref m);
    }

    int HitTest(Point p)
    {
        if (!Resizable || WindowState == FormWindowState.Maximized)
            return 1;
        bool left = p.X < Edge, right = p.X >= Width - Edge, top = p.Y < Edge, bottom = p.Y >= Height - Edge;
        if (top && left) return 13;
        if (top && right) return 14;
        if (bottom && left) return 16;
        if (bottom && right) return 17;
        if (left) return 10;
        if (right) return 11;
        if (top) return 12;
        if (bottom) return 15;
        return 1;
    }

    // Через систему, иначе WinForms растит окно
    public void ToggleMaximize()
    {
        ShowWindow(Handle, WindowState == FormWindowState.Maximized ? 9 : 3);
    }

    public void RestoreWindow()
    {
        ShowWindow(Handle, 9);
    }

    public void Minimize()
    {
        ShowWindow(Handle, 6);
    }

    // Тянуть окно за этот элемент
    public static void MakeDraggable(Control control)
    {
        control.MouseDown += (s, e) =>
        {
            if (e.Button != MouseButtons.Left || control.FindForm() is not RoundForm form)
                return;
            if (e.Clicks == 2)
            {
                if (form.Resizable && form.MaximizeBox)
                    form.ToggleMaximize();
                return;
            }
            ReleaseCapture();
            SendMessage(form.Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
        };
    }

    // Шапка диалога: кнопки и заголовок
    protected Panel AddTitleBar(string title)
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = BackColor };
        var lights = new TrafficLights(this, false) { Location = new Point(14, 14) };
        var label = new Label
        {
            Text = title,
            Font = Theme.Headline,
            ForeColor = Theme.Text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = BackColor
        };
        bar.Controls.Add(lights);
        bar.Controls.Add(label);
        MakeDraggable(bar);
        MakeDraggable(label);
        Controls.Add(bar);
        return bar;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct MINMAXINFO { public Point Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize; }
}

// Кнопки окна, как в macOS
class TrafficLights : Control
{
    readonly Form form;
    readonly bool full;
    bool hover;

    static readonly Color Red = Color.FromArgb(255, 95, 87);
    static readonly Color Yellow = Color.FromArgb(254, 188, 46);
    static readonly Color GreenLight = Color.FromArgb(40, 200, 64);
    static readonly Color Off = Color.FromArgb(214, 214, 218);

    public TrafficLights(Form form, bool full)
    {
        this.form = form;
        this.full = full;
        Size = new Size(58, 14);
        DoubleBuffered = true;
        Cursor = Cursors.Default;
        form.Activated += (s, e) => Invalidate();
        form.Deactivate += (s, e) => Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left)
            return;
        int index = e.X / 20;
        if (index == 0)
            form.Close();
        else if (full && index == 1 && form is RoundForm round)
            round.Minimize();
        else if (full && index == 2 && form is RoundForm big)
            big.ToggleMaximize();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool active = Form.ActiveForm == form || hover;
        var colors = new[] { Red, full ? Yellow : Off, full ? GreenLight : Off };
        for (int i = 0; i < 3; i++)
        {
            var r = new Rectangle(i * 20, 0, 13, 13);
            Color c = active || i == 0 && hover ? colors[i] : Off;
            using (var brush = new SolidBrush(c))
                g.FillEllipse(brush, r);
            using (var pen = new Pen(Color.FromArgb(30, 0, 0, 0)))
                g.DrawEllipse(pen, r);
            if (!hover || c == Off)
                continue;
            // Значки при наведении
            using var mark = new Pen(Color.FromArgb(150, 0, 0, 0), 1.4f);
            float cx = r.X + 6.5f, cy = r.Y + 6.5f;
            if (i == 0)
            {
                g.DrawLine(mark, cx - 3, cy - 3, cx + 3, cy + 3);
                g.DrawLine(mark, cx - 3, cy + 3, cx + 3, cy - 3);
            }
            else if (i == 1)
                g.DrawLine(mark, cx - 3.5f, cy, cx + 3.5f, cy);
            else
            {
                g.DrawLine(mark, cx - 3.5f, cy, cx + 3.5f, cy);
                g.DrawLine(mark, cx, cy - 3.5f, cx, cy + 3.5f);
            }
        }
    }
}

// Логотип Finza
static class Logo
{
    // Плитка с лупой
    public static void Draw(Graphics g, Rectangle r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var path = Theme.RoundRect(r, (int)(r.Width * 0.235)))
        using (var brush = new LinearGradientBrush(r, Color.FromArgb(64, 156, 255), Color.FromArgb(88, 86, 214), 60f))
            g.FillPath(brush, path);

        float s = r.Width / 100f;
        float x = r.X, y = r.Y;
        // Линза
        using (var lens = new Pen(Color.White, 9.5f * s))
            g.DrawEllipse(lens, x + 22 * s, y + 20 * s, 44 * s, 44 * s);
        // Ручка
        using (var handle = new Pen(Color.White, 12f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(handle, x + 63 * s, y + 61 * s, x + 77 * s, y + 75 * s);
        // Буква F внутри линзы
        using (var bar = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
        {
            g.FillRectangle(bar, x + 37 * s, y + 31 * s, 5 * s, 22 * s);
            g.FillRectangle(bar, x + 37 * s, y + 31 * s, 15 * s, 5 * s);
            g.FillRectangle(bar, x + 37 * s, y + 40 * s, 11 * s, 4.5f * s);
        }
    }

    public static Bitmap Bitmap(int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        Draw(g, new Rectangle(0, 0, size - 1, size - 1));
        return bmp;
    }

    public static Icon MakeIcon(int size)
    {
        using var bmp = Bitmap(size);
        return Icon.FromHandle(bmp.GetHicon());
    }

    // .ico из нескольких PNG
    public static void SaveIco(string path)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        var images = sizes.Select(size =>
        {
            using var bmp = Bitmap(size);
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return ms.ToArray();
        }).ToList();

        using var file = new BinaryWriter(File.Create(path));
        file.Write((short)0);
        file.Write((short)1);
        file.Write((short)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            file.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
            file.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
            file.Write((byte)0);
            file.Write((byte)0);
            file.Write((short)1);
            file.Write((short)32);
            file.Write(images[i].Length);
            file.Write(offset);
            offset += images[i].Length;
        }
        foreach (var data in images)
            file.Write(data);
    }
}

// Зона перетаскивания ширины предпросмотра
class PreviewSplitter : Control
{
    readonly Control target;
    readonly string setting;
    bool hover;
    bool dragging;
    int startX;
    int startWidth;

    public PreviewSplitter(Control target, string setting)
    {
        this.target = target;
        this.setting = setting;
        Dock = DockStyle.Right;
        Width = 12;
        Cursor = Cursors.SizeWE;
        DoubleBuffered = true;
        BackColor = Theme.Background;
        if (int.TryParse(Db.GetSetting(setting), out int saved))
            target.Width = saved;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        dragging = true;
        startX = Cursor.Position.X;
        startWidth = target.Width;
        Capture = true;
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!dragging || Parent == null)
            return;
        int max = Math.Max(260, Parent.ClientSize.Width - 360);
        target.Width = Math.Clamp(startWidth - (Cursor.Position.X - startX), 240, max);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!dragging)
            return;
        dragging = false;
        Capture = false;
        Db.SetSetting(setting, target.Width.ToString());
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if (!hover && !dragging)
            return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(Width / 2 - 2, Height / 2 - 22, 4, 44);
        using var path = Theme.RoundRect(r, 2);
        using var brush = new SolidBrush(dragging ? Theme.Accent : Color.FromArgb(190, 190, 196));
        e.Graphics.FillPath(brush, path);
    }
}
