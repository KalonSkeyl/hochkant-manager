using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Hochkant;

enum Glyph { Left, Right, Multi, Order }

/// <summary>Translucent button floating above the programs that never takes the focus.</summary>
sealed class Overlay : Form
{
    const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
    readonly Glyph glyph;
    readonly Action action;
    Rectangle target;
    bool hover, shown;
    int bars = 3;

    public Overlay(Glyph glyph, string name, Action action)
    {
        this.glyph = glyph;
        this.action = action;
        Text = name;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Cursor = Cursors.Hand;
        _ = Handle;
    }

    /// <summary>Bars in the multi glyph: the number of windows shown after the click.</summary>
    public void SetBars(int n) { if (bars != n) { bars = n; Render(); } }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            return p;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_MOUSEACTIVATE) { m.Result = MA_NOACTIVATE; return; }
        base.WndProc(ref m);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Render(); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Render(); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) action(); }

    public void Place(bool visible, Rectangle r)
    {
        if (!visible)
        {
            if (shown) { shown = false; hover = false; Hide(); }
            return;
        }
        if (shown && r == target) return;
        target = r;
        if (!shown) { shown = true; Show(); }
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE);
        Render();
    }

    void Render()
    {
        if (!shown || target.Width < 1) return;
        int w = target.Width, h = target.Height;
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp)) Draw(g, w, h, glyph, bars, hover);
        IntPtr screen = Native.GetDC(0), mem = Native.CreateCompatibleDC(screen);
        IntPtr hb = bmp.GetHbitmap(Color.FromArgb(0)), old = Native.SelectObject(mem, hb);
        var pos = target.Location; var size = target.Size; var zero = Point.Empty;
        var blend = new Native.BLENDFUNCTION { Alpha = 255, Format = 1 };
        Native.UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref zero, 0, ref blend, 2);
        Native.SelectObject(mem, old);
        Native.DeleteObject(hb);
        Native.DeleteDC(mem);
        Native.ReleaseDC(0, screen);
    }

    public static void Draw(Graphics g, int w, int h, Glyph glyph, int bars, bool hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Rounded(new RectangleF(.5f, .5f, w - 1.5f, h - 1.5f), Math.Min(w, h) * .28f);
        using var back = new SolidBrush(Color.FromArgb(hover ? 205 : 85, 25, 25, 30));
        using var edge = new Pen(Color.FromArgb(hover ? 130 : 60, 255, 255, 255), 1);
        g.FillPath(back, path);
        g.DrawPath(edge, path);
        using var pen = new Pen(Color.FromArgb(hover ? 255 : 170, 255, 255, 255), Math.Max(2f, w * .08f))
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = w / 2f, cy = h / 2f;
        if (glyph == Glyph.Multi)
        {
            pen.Width = Math.Max(1.5f, h * .05f);
            float bw = h * .54f, bh = h * .1f;
            if (bars == 2) bh = h * .2f;
            float step = bars == 2 ? h * .36f : h * .24f;
            for (int i = 0; i < bars; i++) g.DrawRectangle(pen, cx - bw / 2, cy + (i - (bars - 1) / 2f) * step - bh / 2, bw, bh);
        }
        else if (glyph == Glyph.Order)
        {
            // One arrow up, one down
            pen.Width = Math.Max(1.5f, h * .06f);
            float len = h * .25f, head = h * .12f;
            foreach (int dir in new[] { -1, 1 })
            {
                float x = cx + dir * w * .15f, tip = cy + dir * len;
                g.DrawLine(pen, x, cy - dir * len, x, tip);
                g.DrawLines(pen, new[] { new PointF(x - head, tip - dir * head), new PointF(x, tip), new PointF(x + head, tip - dir * head) });
            }
        }
        else
        {
            float d = (glyph == Glyph.Left ? -1 : 1) * w * .13f, a = w * .28f;
            g.DrawLines(pen, new[] { new PointF(cx - d, cy - a), new PointF(cx + d, cy), new PointF(cx - d, cy + a) });
        }
    }

    public static GraphicsPath Rounded(RectangleF r, float rad)
    {
        float d = rad * 2; var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
