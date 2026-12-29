using System.Drawing.Drawing2D;

namespace Hochkant;

/// <summary>
/// Popup listing all managed windows, grouped by page. Dropping a row on another one swaps both,
/// dropping it between two rows moves it there.
/// </summary>
sealed class OrderList : Form
{
    public readonly record struct Item(IntPtr Window, string Title, bool Shown);

    const int PadBase = 8, HeaderBase = 24, RowBase = 40, HintBase = 40, WidthBase = 320;
    static readonly Color Back = Color.FromArgb(32, 32, 36), RowColor = Color.FromArgb(48, 48, 54),
        Accent = Color.FromArgb(95, 208, 207), Dim = Color.FromArgb(165, 165, 175);

    readonly Action<IntPtr, IntPtr> swap;
    readonly Action<IntPtr, IntPtr, bool> move; // window, target, behind the target
    readonly Dictionary<IntPtr, Bitmap> icons = new();
    List<Item> items = new();
    int perPage = 3;
    float scale = 1;
    Rectangle work;
    Point anchor;
    IntPtr previous;
    Font font, small;

    int grabbed = -1, target = -1, grabY, mouseY;
    bool dragging, behind, onto;

    public OrderList(Action<IntPtr, IntPtr> swap, Action<IntPtr, IntPtr, bool> move)
    {
        this.swap = swap;
        this.move = move;
        Text = "Hochkant order list";
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Back;
        Native.RoundCorners(Handle); // also creates the window, so that opening it is instant
    }

    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW; return p; }
    }

    int Px(float v) => (int)Math.Round(v * scale);

    public void Open(List<Item> list, int perPage, Point anchor, Rectangle work, float scale)
    {
        this.anchor = anchor;
        this.work = work;
        if (font == null || this.scale != scale)
        {
            this.scale = scale;
            font?.Dispose(); small?.Dispose();
            font = new Font("Segoe UI", 14 * scale, GraphicsUnit.Pixel);
            small = new Font("Segoe UI", 11.5f * scale, GraphicsUnit.Pixel);
        }
        previous = Native.GetForegroundWindow();
        ClearIcons();
        items = new();
        SetItems(list, perPage);
        Show();
        Activate();
    }

    /// <summary>Hides the list and hands the focus back to the program that had it before.</summary>
    public void Dismiss()
    {
        if (!Visible) return;
        bool focused = Native.GetForegroundWindow() == Handle;
        Hide();
        if (focused && Native.IsWindow(previous)) Native.SetForegroundWindow(previous);
    }

    public void SetItems(List<Item> list, int perPage)
    {
        if (dragging || (perPage == this.perPage && list.SequenceEqual(items))) return;
        items = list;
        this.perPage = perPage;
        foreach (var i in items) if (!icons.ContainsKey(i.Window)) icons[i.Window] = Native.WindowIcon(i.Window);
        int height = Px(PadBase + HintBase) + (items.Count == 0 ? 0 : RowBounds(items.Count - 1).Bottom);
        Bounds = new Rectangle(anchor.X, Math.Max(work.Top, Math.Min(anchor.Y, work.Bottom - height)), Px(WidthBase), height);
        Invalidate();
    }

    Rectangle RowBounds(int i)
    {
        int headers = i / perPage + 1;
        return new Rectangle(Px(PadBase), Px(PadBase) + headers * Px(HeaderBase) + i * Px(RowBase), Px(WidthBase - 2 * PadBase), Px(RowBase - 4));
    }

    // ---- Mouse and keyboard ----

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        grabbed = Enumerable.Range(0, items.Count).FirstOrDefault(i => RowBounds(i).Contains(e.Location), -1);
        grabY = mouseY = e.Y;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (grabbed < 0)
        {
            Cursor = Enumerable.Range(0, items.Count).Any(i => RowBounds(i).Contains(e.Location)) ? Cursors.SizeNS : Cursors.Default;
            return;
        }
        mouseY = e.Y;
        if (!dragging && Math.Abs(e.Y - grabY) < Px(5)) return;
        dragging = true;
        FindTarget(e.Y);
        Invalidate();
    }

    /// <summary>Middle half of a row means swap, its upper and lower quarter mean insert before or behind.</summary>
    void FindTarget(int y)
    {
        target = Enumerable.Range(0, items.Count).MinBy(i => { var r = RowBounds(i); return Math.Abs(r.Top + r.Height / 2 - y); });
        var row = RowBounds(target);
        onto = y >= row.Top + row.Height / 4 && y <= row.Bottom - row.Height / 4;
        behind = y > row.Top + row.Height / 2;
        bool samePlace = target == grabbed || (!onto && (target + (behind ? 1 : 0) == grabbed || target + (behind ? 1 : 0) == grabbed + 1));
        if (samePlace) target = -1;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        var (from, to, swapThem, after) = (grabbed, target, onto, behind);
        bool drop = dragging && to >= 0;
        CancelDrag();
        if (!drop) return;
        if (swapThem) swap(items[from].Window, items[to].Window);
        else move(items[from].Window, items[to].Window, after);
    }

    void CancelDrag() { grabbed = target = -1; dragging = false; Invalidate(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Escape) return;
        if (dragging) CancelDrag(); else Dismiss();
    }

    protected override void OnDeactivate(EventArgs e) { CancelDrag(); Hide(); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Dismiss(); }
    }

    // ---- Painting ----

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        for (int i = 0; i < items.Count; i++)
        {
            var r = RowBounds(i);
            if (i % perPage == 0)
                TextRenderer.DrawText(g, $"Page {i / perPage + 1}", small, new Rectangle(r.X + Px(2), r.Y - Px(HeaderBase), r.Width, Px(HeaderBase)), Dim,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            DrawRow(g, i, r, dragging && i == grabbed);
        }
        if (dragging && target >= 0)
        {
            var r = RowBounds(target);
            using var pen = new Pen(Accent, Px(2));
            if (onto) { using var p = Overlay.Rounded(r, Px(6)); g.DrawPath(pen, p); }
            else { int y = behind ? r.Bottom + Px(2) : r.Top - Px(2); g.DrawLine(pen, r.Left, y, r.Right, y); }
        }
        string hint = !dragging || target < 0 ? "Drop on a window to swap,\nbetween two windows to move" : onto ? $"Swap with {items[target].Title}" : "Move here";
        TextRenderer.DrawText(g, hint, small, new Rectangle(Px(PadBase), Height - Px(HintBase + 2), Width - Px(2 * PadBase), Px(HintBase)), dragging && target >= 0 ? Accent : Dim,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (dragging)
        {
            var r = RowBounds(grabbed);
            r.Offset(Px(6), mouseY - grabY);
            DrawRow(g, grabbed, r, false);
        }
    }

    void DrawRow(Graphics g, int i, Rectangle r, bool ghost)
    {
        using (var path = Overlay.Rounded(r, Px(6)))
        using (var brush = new SolidBrush(ghost ? Color.FromArgb(38, 38, 42) : RowColor)) g.FillPath(brush, path);
        if (ghost) return;
        // Windows on the page currently shown carry a coloured bar
        if (items[i].Shown) using (var bar = new SolidBrush(Accent)) g.FillRectangle(bar, r.X + Px(4), r.Y + Px(9), Px(3), r.Height - Px(18));
        int size = Px(20), x = r.X + Px(14);
        if (icons.GetValueOrDefault(items[i].Window) is { } icon) g.DrawImage(icon, x, r.Y + (r.Height - size) / 2, size, size);
        TextRenderer.DrawText(g, items[i].Title, font, Rectangle.FromLTRB(x + size + Px(8), r.Top, r.Right - Px(8), r.Bottom), Color.White,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }

    void ClearIcons() { foreach (var b in icons.Values) b?.Dispose(); icons.Clear(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { ClearIcons(); font?.Dispose(); small?.Dispose(); }
        base.Dispose(disposing);
    }
}
