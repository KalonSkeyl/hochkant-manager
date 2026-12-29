using System.Diagnostics;
using static Hochkant.Native;

namespace Hochkant;

/// <summary>
/// Manages all regular windows on the portrait monitor.
/// Multi: up to two or three stacked, page by page. Single: one maximized.
/// Programs that are not shown stay open, covered by the ones that are.
/// </summary>
sealed class Manager : IDisposable
{
    const int GraceMs = 450;      // changes this soon after our own layout do not count as user actions
    const int MaxRetries = 3;     // then accept that a program refuses the size
    const int SettleMs = 3000;    // time for Windows to restore windows after standby or rotation
    const int EdgeTolerance = 8;  // pixels an edge must travel to count as dragged
    const uint OrderOnly = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER;

    readonly string only, logFile;
    readonly List<IntPtr> order = new();
    readonly List<IntPtr> hooks = new();
    readonly WinEventProc proc;
    readonly System.Windows.Forms.Timer poll = new() { Interval = 500 }, soon = new() { Interval = 40 };
    readonly Overlay left, right, multiButton, countButton, orderButton;
    readonly OrderList orderList;
    static readonly string settings = Path.Combine(AppContext.BaseDirectory, "windows-per-page.txt");
    int perPage = 3;              // 2 or 3
    // Dividers as a share of the height, by number of windows on the page
    readonly Dictionary<int, double[]> splits = new() { [1] = new[] { 0d, 1 }, [2] = new[] { 0d, .5, 1 }, [3] = new[] { 0d, 1 / 3d, 2 / 3d, 1 } };

    IntPtr monitor, current, moving, lastFg;
    Rectangle full, work;
    Point listAnchor;
    float scale = 1;
    bool single, started, paused, busy;
    int start;                    // index of the topmost program shown in multi view
    int retries, lastIndex;
    long multiSince, listSince, quietUntil, settleUntil, buttonUpSince;
    List<IntPtr> applied = new();
    bool appliedSingle;
    Rectangle appliedWork;

    public Manager(string only, string logFile)
    {
        this.only = only;
        this.logFile = logFile;
        left = new Overlay(Glyph.Left, "Hochkant previous", () => Step(-1));
        right = new Overlay(Glyph.Right, "Hochkant next", () => Step(1));
        multiButton = new Overlay(Glyph.Multi, "Hochkant multi view", ShowMulti);
        countButton = new Overlay(Glyph.Multi, "Hochkant 2 or 3 windows", ToggleCount);
        orderButton = new Overlay(Glyph.Order, "Hochkant order", ToggleOrderList);
        orderList = new OrderList(Swap, Move);
        if (only == null && File.Exists(settings) && File.ReadAllText(settings).Trim() == "2") perPage = 2;
        proc = OnEvent;
        foreach (var (first, last) in new[]
        {
            (EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND),
            (EVENT_SYSTEM_MOVESIZESTART, EVENT_SYSTEM_MOVESIZEEND),
            (EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND),
            (EVENT_OBJECT_DESTROY, EVENT_OBJECT_HIDE),
            (EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE),
            (EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED),
        })
            hooks.Add(SetWinEventHook(first, last, 0, proc, 0, 0, WINEVENT_SKIPOWNPROCESS));
        poll.Tick += (_, _) => Tick();
        soon.Tick += (_, _) => { soon.Stop(); Tick(); };
        poll.Start();
        Tick();
    }

    public bool Paused
    {
        get => paused;
        set { paused = value; applied.Clear(); moving = 0; if (value) HideOverlays(); else Tick(); }
    }

    public void Dispose()
    {
        poll.Dispose(); soon.Dispose();
        foreach (var h in hooks) UnhookWinEvent(h);
        left.Dispose(); right.Dispose(); multiButton.Dispose(); countButton.Dispose(); orderButton.Dispose(); orderList.Dispose();
    }

    // ---- Events ----

    void OnEvent(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time)
    {
        if (paused || h == 0 || idObject != 0 || idChild != 0) return;
        if (ev == EVENT_SYSTEM_MOVESIZESTART) { moving = h; buttonUpSince = 0; return; }
        if (ev == EVENT_SYSTEM_MOVESIZEEND) { moving = 0; Dropped(h); return; }
        if (ev == EVENT_OBJECT_LOCATIONCHANGE && !order.Contains(h)) return;
        if (!soon.Enabled) soon.Start();
    }

    /// <summary>A window was dropped: take it in, reorder it, move a divider or let it go.</summary>
    void Dropped(IntPtr h)
    {
        if (monitor == 0) return;
        if (!OnMonitor(h)) { if (order.Remove(h)) Log(() => "left " + Title(h)); Tick(); return; }
        if (!order.Contains(h) && !Eligible(h)) return;

        if (!single && !IsZoomed(h))
        {
            int slot = applied.IndexOf(h);
            var f = Frame(h);
            bool shown = slot >= 0 && !appliedSingle;
            var want = shown ? Slot(slot, applied.Count) : default;
            bool top = Math.Abs(f.Top - want.Top) > EdgeTolerance, bottom = Math.Abs(f.Bottom - want.Bottom) > EdgeTolerance;
            // If one edge stays put, the border was dragged. If both travel, the window was moved.
            if (shown && top != bottom) Resplit(slot, applied.Count, f);
            else if (!shown || top) Insert(h, f);
        }
        else if (!order.Contains(h)) { order.Add(h); current = h; }
        lastFg = GetForegroundWindow();
        applied.Clear();
        Tick();
    }

    void Resplit(int slot, int n, Rectangle f)
    {
        var want = Slot(slot, n);
        var s = splits[n];
        const double min = .15;
        if (slot > 0 && Math.Abs(f.Top - want.Top) > EdgeTolerance)
            s[slot] = Math.Clamp((f.Top - work.Top) / (double)work.Height, s[slot - 1] + min, s[slot + 1] - min);
        if (slot < n - 1 && Math.Abs(f.Bottom - want.Bottom) > EdgeTolerance)
            s[slot + 1] = Math.Clamp((f.Bottom - work.Top) / (double)work.Height, s[slot] + min, s[slot + 2] - min);
    }

    /// <summary>Inserts a window where it was dropped on the current page.</summary>
    void Insert(IntPtr h, Rectangle f)
    {
        var others = PageOf(Active()).Where(x => x != h).ToList();
        int count = Math.Min(perPage, others.Count + 1);
        // The mouse pointer decides, not the centre of the window
        int y = Math.Clamp(Cursor.Position.Y, f.Top, f.Bottom);
        int slot = 0;
        while (slot < count - 1 && y >= Slot(slot, count).Bottom) slot++;
        order.Remove(h);
        order.Insert(slot < others.Count ? order.IndexOf(others[slot])
            : others.Count > 0 ? order.IndexOf(others[^1]) + 1 : order.Count, h);
        Log(() => $"placed {Title(h)} in slot {slot + 1}");
    }

    // ---- User actions ----

    void Step(int dir)
    {
        var a = Active();
        if (a.Count == 0) return;
        if (single) current = a[(Math.Max(0, a.IndexOf(current)) + dir + a.Count) % a.Count];
        else if (dir > 0) { start = PageStart(start) + perPage; if (start >= a.Count) start = 0; }
        else { start = start % perPage != 0 ? PageStart(start) : start - perPage; if (start < 0) start = PageStart(a.Count - 1); }
        Apply(a, true);
    }

    void ShowMulti()
    {
        single = false;
        var a = Active();
        start = PageStart(Math.Max(0, a.IndexOf(current)));
        multiSince = Environment.TickCount64;
        Apply(a, true);
    }

    /// <summary>Switches between two and three windows per page. Of three, the upper two stay.</summary>
    void ToggleCount()
    {
        // This button sits where the multi button was: ignore the second click of a double click
        if (Environment.TickCount64 - multiSince < SystemInformation.DoubleClickTime) return;
        var a = Active();
        if (a.Count == 0) return;
        perPage = perPage == 3 ? 2 : 3;
        start = perPage == 2 ? Math.Clamp(start, 0, Math.Max(0, a.Count - 2)) : PageStart(start);
        if (only == null)
            try { File.WriteAllText(settings, perPage.ToString()); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log(() => "setting not saved: " + e.Message); }
        Apply(a, true);
    }

    void ToggleOrderList()
    {
        long now = Environment.TickCount64;
        if (now - listSince < SystemInformation.DoubleClickTime) return;
        listSince = now;
        if (orderList.Visible) { orderList.Dismiss(); return; }
        var a = Active();
        if (a.Count > 1) orderList.Open(ListItems(a), perPage, listAnchor, work, scale);
    }

    List<OrderList.Item> ListItems(List<IntPtr> a)
    {
        var vis = Visible(a);
        return a.Select(h => new OrderList.Item(h, Title(h), vis.Contains(h))).ToList();
    }

    void Swap(IntPtr x, IntPtr y)
    {
        int i = order.IndexOf(x), j = order.IndexOf(y);
        if (i < 0 || j < 0) return;
        (order[i], order[j]) = (y, x);
        Log(() => $"swapped {Title(x)} and {Title(y)}");
        Apply(Active(), false);
    }

    void Move(IntPtr h, IntPtr target, bool behind)
    {
        if (h == target || !order.Contains(target) || !order.Remove(h)) return;
        order.Insert(order.IndexOf(target) + (behind ? 1 : 0), h);
        Log(() => $"moved {Title(h)} {(behind ? "behind" : "before")} {Title(target)}");
        Apply(Active(), false);
    }

    // ---- State ----

    void Tick()
    {
        if (paused || busy) return;
        busy = true;
        try { Update(); }
        finally { busy = false; }
    }

    void Update()
    {
        if (!FindMonitor()) { HideOverlays(); return; }
        long now = Environment.TickCount64;
        if (now < settleUntil) return;
        if (moving != 0)
        {
            // Safety net in case the end of a move is never reported
            bool down = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0;
            if (down) buttonUpSince = 0; else if (buttonUpSince == 0) buttonUpSince = now;
            if (IsWindow(moving) && (down || now - buttonUpSince < 3000)) return;
            moving = 0;
        }

        order.RemoveAll(h => !IsWindow(h) || (Usable(h) && !OnMonitor(h)));
        AddNew();
        var a = Active();
        if (a.Count == 0) { applied.Clear(); HideOverlays(); return; }

        // Leave a program in true full screen (e.g. a video) alone
        var fg = GetForegroundWindow();
        if (a.Any(h => (h == fg || applied.Contains(h)) && Outer(h).Contains(full) && !IsZoomed(h))) { HideOverlays(); return; }

        // Taskbar or Alt+Tab brings a covered program to the front
        if (fg != lastFg)
        {
            lastFg = fg;
            int i = a.IndexOf(fg);
            if (i >= 0 && !Visible(a).Contains(fg)) { current = fg; start = PageStart(i); Log(() => "fetched " + Title(fg)); }
        }

        if (now > quietUntil && applied.Count > 0 && appliedSingle == single)
        {
            if (!single && applied.FirstOrDefault(IsZoomed) is var z and not 0 && a.Contains(z)) { single = true; current = z; Log(() => "single " + Title(z)); }
            else if (single && a.Contains(current) && applied.Contains(current) && CanMaximize(current) && !IsZoomed(current))
            {
                single = false;
                start = PageStart(a.IndexOf(current));
                Log(() => "multi (restored)");
            }
        }

        if (single && !a.Contains(current)) current = Neighbour(a);
        if (start >= a.Count) start = PageStart(a.Count - 1);

        var vis = Visible(a);
        if (!vis.SequenceEqual(applied) || single != appliedSingle || work != appliedWork) { retries = 0; Apply(a, false); }
        else if (now > quietUntil && retries < MaxRetries && Drifted(vis)) { retries++; Apply(a, false); }
        else PlaceOverlays(a);
    }

    bool Drifted(List<IntPtr> vis)
    {
        if (single) return false;
        for (int i = 0; i < vis.Count; i++)
        {
            var f = Frame(vis[i]); var s = Slot(i, vis.Count);
            if (Math.Abs(f.X - s.X) > 2 || Math.Abs(f.Y - s.Y) > 2 || Math.Abs(f.Right - s.Right) > 2 || Math.Abs(f.Bottom - s.Bottom) > 2) return true;
        }
        return false;
    }

    /// <summary>When the program shown disappears, its neighbour in the order takes over.</summary>
    IntPtr Neighbour(List<IntPtr> a)
    {
        int i = order.IndexOf(current);
        if (i < 0) return a[Math.Min(lastIndex, a.Count - 1)];
        return a.FirstOrDefault(h => order.IndexOf(h) > i) is var n and not 0 ? n : a[^1];
    }

    void AddNew()
    {
        var found = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            if (!order.Contains(h) && Usable(h) && OnMonitor(h) && Eligible(h)) found.Add(h);
            return true;
        }, 0);
        if (found.Count == 0) { started = true; return; }
        if (!started)
        {
            // First run: windows in front keep their arrangement from top to bottom
            order.AddRange(found.Take(perPage).OrderBy(h => Frame(h).Top));
            order.AddRange(found.Skip(perPage));
            single = IsZoomed(found[0]);
            current = found[0];
            start = 0;
            started = true;
        }
        else
        {
            order.AddRange(found);
            current = found[0];
            start = PageStart(Active().IndexOf(current));
        }
        lastFg = GetForegroundWindow();
        Log(() => "new: " + string.Join(", ", found.Select(Title)));
    }

    // ---- Layout ----

    void Apply(List<IntPtr> a, bool byClick)
    {
        var fgBefore = GetForegroundWindow();
        var vis = Visible(a);
        quietUntil = Environment.TickCount64 + GraceMs;

        for (int i = 0; i < vis.Count; i++)
        {
            var h = vis[i];
            if (IsHungAppWindow(h)) continue;
            if (single && CanMaximize(h))
            {
                if (!IsZoomed(h)) ShowWindow(h, SW_MAXIMIZE);
            }
            else
            {
                if (IsZoomed(h)) ShowWindow(h, SW_SHOWNOACTIVATE); // restore without activating
                Fit(h, single ? work : Slot(i, vis.Count));
            }
        }
        // Raise the windows shown (via TOPMOST, Windows denies it to background programs otherwise), push the rest back
        foreach (var h in Enumerable.Reverse(vis))
        {
            // Programs that are "always on top" themselves keep that property
            if (IsHungAppWindow(h) || (GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0) continue;
            SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, OrderOnly);
            SetWindowPos(h, HWND_NOTOPMOST, 0, 0, 0, 0, OrderOnly);
        }
        foreach (var h in a.Where(x => !vis.Contains(x) && !IsHungAppWindow(x)))
            SetWindowPos(h, HWND_BOTTOM, 0, 0, 0, 0, OrderOnly);

        // Keyboard input must never end up in a covered program
        if (vis.Count > 0 && ((a.Contains(fgBefore) && !vis.Contains(fgBefore)) || (byClick && single)))
            SetForegroundWindow(vis.Contains(current) ? current : vis[0]);
        lastFg = GetForegroundWindow();

        applied = vis;
        appliedSingle = single;
        appliedWork = work;
        if (single) lastIndex = a.IndexOf(current);
        PlaceOverlays(a);
        Log(() => $"{(single ? "SINGLE" : "MULTI")} from {start + 1}, {perPage} per page, shows [{string.Join(", ", vis.Select(Title))}] of [{string.Join(", ", a.Select(Title))}]");
    }

    static void Fit(IntPtr h, Rectangle slot)
    {
        // Twice, because the invisible border can change after the first placement
        for (int k = 0; k < 2; k++)
        {
            var o = Outer(h); var f = Frame(h);
            int l = f.Left - o.Left, t = f.Top - o.Top, r = o.Right - f.Right, b = o.Bottom - f.Bottom;
            SetWindowPos(h, 0, slot.X - l, slot.Y - t, slot.Width + l + r, slot.Height + t + b, SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_NOZORDER);
            if (Frame(h) == slot) return;
        }
    }

    void PlaceOverlays(List<IntPtr> a)
    {
        int w = (int)(34 * scale), h = (int)(84 * scale), gap = (int)(6 * scale), y = work.Top + (work.Height - h) / 2;
        bool nav = a.Count > (single ? 1 : perPage);
        left.Place(nav, new Rectangle(work.Left + gap, y, w, h));
        right.Place(nav, new Rectangle(work.Right - gap - w, y, w, h));
        // Below the left arrow
        var below = new Rectangle(work.Left + gap, y + h + gap, w, w);
        multiButton.SetBars(perPage);
        multiButton.Place(single, below);
        countButton.SetBars(5 - perPage);
        countButton.Place(!single && a.Count > 2, below);
        below.Offset(0, w + gap);
        orderButton.Place(!single && a.Count > 1, below);
        listAnchor = new Point(below.Right + gap, below.Top);
        if (!orderList.Visible) return;
        if (single || a.Count < 2) orderList.Dismiss(); else orderList.SetItems(ListItems(a), perPage);
    }

    void HideOverlays()
    {
        foreach (var o in new[] { left, right, multiButton, countButton, orderButton }) o.Place(false, default);
        orderList.Dismiss();
    }

    // ---- Helpers ----

    List<IntPtr> Active() => order.Where(Usable).ToList();
    int PageStart(int i) => i / perPage * perPage;
    List<IntPtr> PageOf(List<IntPtr> a) => a.Skip(start).Take(perPage).ToList();
    List<IntPtr> Visible(List<IntPtr> a) => single ? a.Where(h => h == current).ToList() : PageOf(a);

    Rectangle Slot(int i, int n)
    {
        var s = splits[n];
        return Rectangle.FromLTRB(work.Left, work.Top + (int)Math.Round(s[i] * work.Height), work.Right, work.Top + (int)Math.Round(s[i + 1] * work.Height));
    }

    static bool Usable(IntPtr h) => IsWindowVisible(h) && !IsIconic(h) && !Cloaked(h);
    static bool CanMaximize(IntPtr h) => (GetWindowLong(h, GWL_STYLE) & WS_MAXIMIZEBOX) != 0;
    bool OnMonitor(IntPtr h) => MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST) == monitor;

    /// <summary>Regular, resizable program windows only, no dialogs or overlays.</summary>
    bool Eligible(IntPtr h)
    {
        int style = GetWindowLong(h, GWL_STYLE), ex = GetWindowLong(h, GWL_EXSTYLE);
        if ((style & WS_THICKFRAME) == 0 || (style & WS_CHILD) != 0
            || (ex & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0 || GetWindow(h, GW_OWNER) != 0) return false;
        GetWindowThreadProcessId(h, out uint pid);
        if (pid == Environment.ProcessId) return false;
        if (only == null) return true;
        try { using var p = Process.GetProcessById((int)pid); return p.ProcessName.Equals(only, StringComparison.OrdinalIgnoreCase); }
        catch (ArgumentException) { return false; }
    }

    bool FindMonitor()
    {
        IntPtr found = 0; MONITORINFO info = default;
        EnumDisplayMonitors(0, 0, (m, _, _, _) =>
        {
            var mi = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(m, ref mi) && mi.Monitor.B - mi.Monitor.T > mi.Monitor.R - mi.Monitor.L) { found = m; info = mi; return false; }
            return true;
        }, 0);
        if (found != monitor)
        {
            if (started) settleUntil = Environment.TickCount64 + SettleMs;
            monitor = found;
            applied.Clear();
        }
        if (found == 0) return false;
        full = info.Monitor.ToRectangle();
        work = info.Work.ToRectangle();
        if (GetDpiForMonitor(found, 0, out uint dpi, out _) == 0) scale = dpi / 96f;
        return true;
    }

    void Log(Func<string> s)
    {
        if (logFile != null) File.AppendAllText(logFile, $"{DateTime.Now:HH:mm:ss.fff} {s()}{Environment.NewLine}");
    }
}
