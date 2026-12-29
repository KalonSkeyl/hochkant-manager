using System.Diagnostics;
using static Hochkant.Native;

namespace Hochkant;

/// <summary>
/// Verwaltet alle normalen Fenster auf dem Hochkant-Bildschirm.
/// Multi: bis zu zwei oder drei untereinander, seitenweise. Single: eines maximiert.
/// Nicht gezeigte Programme bleiben offen und liegen verdeckt hinter den gezeigten.
/// </summary>
sealed class Manager : IDisposable
{
    const int GraceMs = 450;      // so lange zählen Änderungen nach eigenem Umbau nicht als Nutzeraktion
    const int MaxRetries = 3;     // danach akzeptieren, dass ein Programm die Größe verweigert
    const int SettleMs = 3000;    // Wartezeit, bis Windows nach Standby oder Drehen die Fenster zurückgelegt hat
    const int EdgeTolerance = 8;  // Pixel, ab denen eine Kante als gezogen gilt
    const uint OrderOnly = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER;

    readonly string only, logFile;
    readonly List<IntPtr> order = new();
    readonly List<IntPtr> hooks = new();
    readonly WinEventProc proc;
    readonly System.Windows.Forms.Timer poll = new() { Interval = 500 }, soon = new() { Interval = 40 };
    readonly Overlay left, right, multiButton, countButton;
    static readonly string settings = Path.Combine(AppContext.BaseDirectory, "fenster-pro-seite.txt");
    int perPage = 3;              // 2 oder 3
    // Trennlinien als Anteil der Höhe, je Anzahl Fenster auf der Seite
    readonly Dictionary<int, double[]> splits = new() { [1] = new[] { 0d, 1 }, [2] = new[] { 0d, .5, 1 }, [3] = new[] { 0d, 1 / 3d, 2 / 3d, 1 } };

    IntPtr monitor, current, moving, lastFg;
    Rectangle full, work;
    float scale = 1;
    bool single, started, paused, busy;
    int start;                    // Index des obersten gezeigten Programms in der Multi-Ansicht
    int retries, lastIndex;
    long multiSince, quietUntil, settleUntil, buttonUpSince;
    List<IntPtr> applied = new();
    bool appliedSingle;
    Rectangle appliedWork;

    public Manager(string only, string logFile)
    {
        this.only = only;
        this.logFile = logFile;
        left = new Overlay(Glyph.Left, "Hochkant zurück", () => Step(-1));
        right = new Overlay(Glyph.Right, "Hochkant weiter", () => Step(1));
        multiButton = new Overlay(Glyph.Multi, "Hochkant Multi-Ansicht", ShowMulti);
        countButton = new Overlay(Glyph.Multi, "Hochkant 2 oder 3 Fenster", ToggleCount);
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
        left.Dispose(); right.Dispose(); multiButton.Dispose(); countButton.Dispose();
    }

    // ---- Ereignisse ----

    void OnEvent(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time)
    {
        if (paused || h == 0 || idObject != 0 || idChild != 0) return;
        if (ev == EVENT_SYSTEM_MOVESIZESTART) { moving = h; buttonUpSince = 0; return; }
        if (ev == EVENT_SYSTEM_MOVESIZEEND) { moving = 0; Dropped(h); return; }
        if (ev == EVENT_OBJECT_LOCATIONCHANGE && !order.Contains(h)) return;
        if (!soon.Enabled) soon.Start();
    }

    /// <summary>Fenster wurde losgelassen: aufnehmen, umsortieren, Trennlinie ändern oder abgeben.</summary>
    void Dropped(IntPtr h)
    {
        if (monitor == 0) return;
        if (!OnMonitor(h)) { if (order.Remove(h)) Log(() => "raus " + Title(h)); Tick(); return; }
        if (!order.Contains(h) && !Eligible(h)) return;

        if (!single && !IsZoomed(h))
        {
            int slot = applied.IndexOf(h);
            var f = Frame(h);
            bool shown = slot >= 0 && !appliedSingle;
            var want = shown ? Slot(slot, applied.Count) : default;
            bool top = Math.Abs(f.Top - want.Top) > EdgeTolerance, bottom = Math.Abs(f.Bottom - want.Bottom) > EdgeTolerance;
            // Bleibt eine Kante stehen, wurde am Rand gezogen. Wandern beide, wurde das Fenster verschoben.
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

    /// <summary>Reiht ein Fenster dort ein, wo es auf der aktuellen Seite losgelassen wurde.</summary>
    void Insert(IntPtr h, Rectangle f)
    {
        var others = PageOf(Active()).Where(x => x != h).ToList();
        int count = Math.Min(perPage, others.Count + 1);
        // Maßgeblich ist die Titelzeile bzw. Mauszeiger, nicht die Fenstermitte
        int y = Math.Clamp(Cursor.Position.Y, f.Top, f.Bottom);
        int slot = 0;
        while (slot < count - 1 && y >= Slot(slot, count).Bottom) slot++;
        order.Remove(h);
        order.Insert(slot < others.Count ? order.IndexOf(others[slot])
            : others.Count > 0 ? order.IndexOf(others[^1]) + 1 : order.Count, h);
        Log(() => $"eingereiht {Title(h)} auf Platz {slot + 1}");
    }

    // ---- Bedienung ----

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

    /// <summary>Wechselt zwischen zwei und drei Fenstern pro Seite. Von dreien bleiben die oberen zwei stehen.</summary>
    void ToggleCount()
    {
        // Der Knopf liegt an derselben Stelle wie der Multi-Knopf: zweiten Klick eines Doppelklicks verwerfen
        if (Environment.TickCount64 - multiSince < SystemInformation.DoubleClickTime) return;
        var a = Active();
        if (a.Count == 0) return;
        perPage = perPage == 3 ? 2 : 3;
        start = perPage == 2 ? Math.Clamp(start, 0, Math.Max(0, a.Count - 2)) : PageStart(start);
        if (only == null)
            try { File.WriteAllText(settings, perPage.ToString()); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log(() => "Einstellung nicht gespeichert: " + e.Message); }
        Apply(a, true);
    }

    // ---- Zustand ----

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
            // Sicherheitsnetz, falls das Ende einer Bewegung nie gemeldet wird
            bool down = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0;
            if (down) buttonUpSince = 0; else if (buttonUpSince == 0) buttonUpSince = now;
            if (IsWindow(moving) && (down || now - buttonUpSince < 3000)) return;
            moving = 0;
        }

        order.RemoveAll(h => !IsWindow(h) || (Usable(h) && !OnMonitor(h)));
        AddNew();
        var a = Active();
        if (a.Count == 0) { applied.Clear(); HideOverlays(); return; }

        // Ein Programm im echten Vollbild (z. B. Video) in Ruhe lassen
        var fg = GetForegroundWindow();
        if (a.Any(h => (h == fg || applied.Contains(h)) && Outer(h).Contains(full) && !IsZoomed(h))) { HideOverlays(); return; }

        // Taskleiste/Alt+Tab holt ein verdecktes Programm nach vorn
        if (fg != lastFg)
        {
            lastFg = fg;
            int i = a.IndexOf(fg);
            if (i >= 0 && !Visible(a).Contains(fg)) { current = fg; start = PageStart(i); Log(() => "geholt " + Title(fg)); }
        }

        if (now > quietUntil && applied.Count > 0 && appliedSingle == single)
        {
            if (!single && applied.FirstOrDefault(IsZoomed) is var z and not 0 && a.Contains(z)) { single = true; current = z; Log(() => "single " + Title(z)); }
            else if (single && a.Contains(current) && applied.Contains(current) && CanMaximize(current) && !IsZoomed(current))
            {
                single = false;
                start = PageStart(a.IndexOf(current));
                Log(() => "multi (Wiederherstellen)");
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

    /// <summary>Verschwindet das gezeigte Programm, rückt sein Nachbar aus der Reihenfolge nach.</summary>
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
            // Erster Start: was vorn liegt, behält seine Anordnung von oben nach unten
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
        Log(() => "neu: " + string.Join(", ", found.Select(Title)));
    }

    // ---- Darstellung ----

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
                if (IsZoomed(h)) ShowWindow(h, SW_SHOWNOACTIVATE); // wiederherstellen ohne Aktivieren
                Fit(h, single ? work : Slot(i, vis.Count));
            }
        }
        // Gezeigte nach vorn (Umweg über TOPMOST, weil Windows es sonst Hintergrundprogrammen verweigert), Rest nach hinten
        foreach (var h in Enumerable.Reverse(vis))
        {
            // Programme, die selbst "immer im Vordergrund" sind, behalten diese Eigenschaft
            if (IsHungAppWindow(h) || (GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0) continue;
            SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, OrderOnly);
            SetWindowPos(h, HWND_NOTOPMOST, 0, 0, 0, 0, OrderOnly);
        }
        foreach (var h in a.Where(x => !vis.Contains(x) && !IsHungAppWindow(x)))
            SetWindowPos(h, HWND_BOTTOM, 0, 0, 0, 0, OrderOnly);

        // Tastatureingaben dürfen nie in einem verdeckten Programm landen
        if (vis.Count > 0 && ((a.Contains(fgBefore) && !vis.Contains(fgBefore)) || (byClick && single)))
            SetForegroundWindow(vis.Contains(current) ? current : vis[0]);
        lastFg = GetForegroundWindow();

        applied = vis;
        appliedSingle = single;
        appliedWork = work;
        if (single) lastIndex = a.IndexOf(current);
        PlaceOverlays(a);
        Log(() => $"{(single ? "SINGLE" : "MULTI")} ab {start + 1}, {perPage} pro Seite, zeigt [{string.Join(", ", vis.Select(Title))}] von [{string.Join(", ", a.Select(Title))}]");
    }

    static void Fit(IntPtr h, Rectangle slot)
    {
        // Zweimal, weil sich der unsichtbare Rand nach dem ersten Setzen ändern kann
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
        // Direkt unter dem linken Pfeil
        var below = new Rectangle(work.Left + gap, y + h + gap, w, w);
        multiButton.SetBars(perPage);
        multiButton.Place(single, below);
        countButton.SetBars(5 - perPage);
        countButton.Place(!single && a.Count > 2, below);
    }

    void HideOverlays()
    {
        foreach (var o in new[] { left, right, multiButton, countButton }) o.Place(false, default);
    }

    // ---- Hilfen ----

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

    /// <summary>Nur normale, in der Größe änderbare Programmfenster, keine Dialoge oder Overlays.</summary>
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
