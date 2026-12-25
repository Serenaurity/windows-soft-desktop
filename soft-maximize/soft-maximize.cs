// soft-maximize: turns a real maximize into "almost full screen" (gap on each side),
// so Windows 11 keeps rounded corners. Maximizing again restores the previous size.
//   soft-maximize.exe                 run in background and watch every window
//   soft-maximize.exe guard [nodim]   same, and start it again within a second if it crashes (used at logon)
//   soft-maximize.exe toggle [hwnd]   toggle one window (default: foreground) and exit
//   soft-maximize.exe nodim           same as the first, without fading unfocused windows
//   soft-maximize.exe undim           make every faded window solid again and exit
//   soft-maximize.exe off             stop the background copy and make every window solid again
// Snapped (side by side) windows get the same treatment: same place, small gap, round corners.
// It also fades unfocused windows, because komorebi only does that for tiled ones.
// Build: see build.ps1
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class SoftMaximize {
  const int GAP = 6;
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
  [StructLayout(LayoutKind.Sequential)] struct PLACEMENT { public int Length, Flags, ShowCmd, MinX, MinY, MaxX, MaxY; public RECT Normal; }
  delegate void WinEventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);

  [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
  [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc p, uint pid, uint tid, uint flags);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
  [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
  [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACEMENT p);
  [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h, ref PLACEMENT p);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);

  // The old size is kept on the window itself, so watcher and hotkey share it.
  static readonly string[] Names = { "SoftMaxL", "SoftMaxT", "SoftMaxR", "SoftMaxB" };
  const int BIAS = 1000000; // a stored 0 would look like "not set"
  static void Save(IntPtr h, RECT r) {
    int[] v = { r.L, r.T, r.R, r.B };
    for (int i = 0; i < 4; i++) SetProp(h, Names[i], new IntPtr(v[i] + BIAS));
  }
  static bool Take(IntPtr h, out RECT r) {
    int[] v = new int[4]; bool ok = true;
    for (int i = 0; i < 4; i++) {
      long p = GetProp(h, Names[i]).ToInt64();
      if (p == 0) ok = false;
      v[i] = (int)(p - BIAS);
      RemoveProp(h, Names[i]);
    }
    r.L = v[0]; r.T = v[1]; r.R = v[2]; r.B = v[3];
    return ok;
  }

  static RECT Visible(IntPtr h) {
    RECT r;
    if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) GetWindowRect(h, out r);
    return r;
  }
  static bool Same(RECT a, RECT b, int tol) {
    return Math.Abs(a.L - b.L) <= tol && Math.Abs(a.T - b.T) <= tol && Math.Abs(a.R - b.R) <= tol && Math.Abs(a.B - b.B) <= tol;
  }

  static bool Toggle(IntPtr h) {
    if (h == IntPtr.Zero || h == GetShellWindow() || IsHungAppWindow(h)) return false;
    MONITORINFO mi = new MONITORINFO(); mi.Size = Marshal.SizeOf(typeof(MONITORINFO));
    PLACEMENT p = new PLACEMENT(); p.Length = Marshal.SizeOf(typeof(PLACEMENT));
    if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref mi) || !GetWindowPlacement(h, ref p)) return false;
    RECT full; full.L = mi.Work.L + GAP; full.T = mi.Work.T + GAP; full.R = mi.Work.R - GAP; full.B = mi.Work.B - GAP;
    // WINDOWPLACEMENT uses coordinates relative to the work area.
    int dx = mi.Work.L - mi.Monitor.L, dy = mi.Work.T - mi.Monitor.T;
    bool zoomed = IsZoomed(h), isFull;
    RECT cur, target;
    if (zoomed) {
      cur = p.Normal; cur.L += dx; cur.R += dx; cur.T += dy; cur.B += dy;
      isFull = Same(cur, full, 14); // window rect includes invisible borders
    } else {
      GetWindowRect(h, out cur);
      isFull = Same(Visible(h), full, 3);
    }
    if (isFull) {
      if (!Take(h, out target)) {
        int w = (full.R - full.L) * 7 / 10, ht = (full.B - full.T) * 7 / 10;
        target.L = full.L + (full.R - full.L - w) / 2; target.T = full.T + (full.B - full.T - ht) / 2;
        target.R = target.L + w; target.B = target.T + ht;
      }
    } else { Save(h, cur); target = full; }

    if (zoomed) { // leave the maximized state straight into the target size
      p.Flags = 0; p.ShowCmd = 1; p.Normal = target;
      p.Normal.L -= dx; p.Normal.R -= dx; p.Normal.T -= dy; p.Normal.B -= dy;
      if (!SetWindowPlacement(h, ref p)) return false;
    }
    if (!isFull) { // compensate for invisible resize borders
      RECT v = Visible(h), o; GetWindowRect(h, out o);
      target.L -= v.L - o.L; target.T -= v.T - o.T; target.R += o.R - v.R; target.B += o.B - v.B;
    }
    return SetWindowPos(h, IntPtr.Zero, target.L, target.T, target.R - target.L, target.B - target.T, 0x0014);
  }

  // ---- snapped windows ----
  // Windows forces square corners while a window counts as "arranged", so take it out of
  // that state and put it back in the same spot with a gap.
  [DllImport("user32.dll")] static extern bool IsWindowArranged(IntPtr h);
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
  static readonly HashSet<IntPtr> snapped = new HashSet<IntPtr>(), stuck = new HashSet<IntPtr>();
  static System.Windows.Forms.Timer snapTimer;
  static int snapChanged;
  static int Inset(int v, int edge, int dir) { return v + dir * (Math.Abs(v - edge) <= 12 ? GAP : GAP / 2); }

  static bool Unsnap(IntPtr h) {
    MONITORINFO mi = new MONITORINFO(); mi.Size = Marshal.SizeOf(typeof(MONITORINFO));
    PLACEMENT p = new PLACEMENT(); p.Length = Marshal.SizeOf(typeof(PLACEMENT));
    if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref mi) || !GetWindowPlacement(h, ref p)) return false;
    RECT v = Visible(h), t;
    t.L = Inset(v.L, mi.Work.L, 1); t.T = Inset(v.T, mi.Work.T, 1);
    t.R = Inset(v.R, mi.Work.R, -1); t.B = Inset(v.B, mi.Work.B, -1);
    int dx = mi.Work.L - mi.Monitor.L, dy = mi.Work.T - mi.Monitor.T;
    p.Flags = 0; p.ShowCmd = 4; // normal size, without stealing focus
    p.Normal.L = t.L - dx; p.Normal.R = t.R - dx; p.Normal.T = t.T - dy; p.Normal.B = t.B - dy;
    if (!SetWindowPlacement(h, ref p)) return false;
    RECT o; v = Visible(h); GetWindowRect(h, out o);
    t.L -= v.L - o.L; t.T -= v.T - o.T; t.R += o.R - v.R; t.B += o.B - v.B;
    SetWindowPos(h, IntPtr.Zero, t.L, t.T, t.R - t.L, t.B - t.T, 0x0014);
    return !IsWindowArranged(h);
  }
  static void OnSnapTick(object sender, EventArgs e) {
    if (unchecked(Environment.TickCount - snapChanged) < 350 || GetAsyncKeyState(1) < 0) return; // still moving
    // While Snap Assist asks for the second window, a shell window has focus: wait for it.
    if ((GetWindowLong(GetForegroundWindow(), -16) & 0x40000) == 0) return;
    foreach (IntPtr h in new List<IntPtr>(snapped)) {
      snapped.Remove(h);
      if (IsWindow(h) && IsWindowArranged(h) && !IsIconic(h) && !IsHungAppWindow(h) && !Unsnap(h)) stuck.Add(h);
    }
    snapTimer.Stop();
  }
  static void NoteSnap(IntPtr h) {
    if (!IsWindowArranged(h)) { stuck.Remove(h); return; }
    if (stuck.Contains(h) || GetAncestor(h, 2) != h) return;
    snapped.Add(h); snapChanged = Environment.TickCount;
    if (!snapTimer.Enabled) snapTimer.Start();
  }

  // ---- fade unfocused windows ----
  const int DIM = 220, FADE_MS = 200;   // same strength as transparency_alpha in komorebi.json
  const string DimProp = "SoftDim";     // marks windows we made layered
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
  [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
  [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
  [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr rgn, uint f);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
  class Fade { public int From, To, Start; }
  static readonly Dictionary<IntPtr, Fade> fades = new Dictionary<IntPtr, Fade>();
  static System.Windows.Forms.Timer fadeTimer, recheck;
  static WinEventProc focusCallback;

  static bool Dimmable(IntPtr h) {
    int s = GetWindowLong(h, -16), ex = GetWindowLong(h, -20), cloaked;
    if (!IsWindowVisible(h) || IsIconic(h) || (s & 0x40000) == 0) return false;  // resizable app windows only
    if ((ex & (0x80 | 0x8 | 0x08000000)) != 0) return false;                     // tool, always-on-top, no-activate
    if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false; // other workspaces
    if ((ex & 0x80000) != 0 && GetProp(h, DimProp) == IntPtr.Zero) return false; // app manages its own transparency
    return !IsHungAppWindow(h);
  }
  static int AlphaOf(IntPtr h) {
    uint k, f; byte a;
    return (GetWindowLong(h, -20) & 0x80000) != 0 && GetLayeredWindowAttributes(h, out k, out a, out f) ? a : 255;
  }
  static void Solid(IntPtr h) {
    SetWindowLong(h, -20, GetWindowLong(h, -20) & ~0x80000);
    RemoveProp(h, DimProp);
    RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080 | 0x0400);
  }
  static void FadeTo(IntPtr h, int to) {
    Fade f;
    if (fades.TryGetValue(h, out f)) { if (f.To == to) return; }
    else if (GetProp(h, DimProp) == IntPtr.Zero ? to == 255 : AlphaOf(h) == to && to != 255) return;
    int from = AlphaOf(h);
    if (GetProp(h, DimProp) == IntPtr.Zero) {
      SetProp(h, DimProp, new IntPtr(1));
      SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80000);
      if (!SetLayeredWindowAttributes(h, 0, 255, 2)) { RemoveProp(h, DimProp); return; } // e.g. admin windows
    }
    fades[h] = new Fade { From = from, To = to, Start = Environment.TickCount };
    if (!fadeTimer.Enabled) fadeTimer.Start();
  }
  static void ApplyFocus() {
    IntPtr fg = GetForegroundWindow();
    IntPtr owner = GetAncestor(fg, 3);
    // Launcher, bar, Alt+Tab, desktop and menus take focus briefly: leave everything as it is.
    if (fg == IntPtr.Zero || (!Dimmable(fg) && !Dimmable(owner))) return;
    List<IntPtr> all = new List<IntPtr>();
    EnumWindows(delegate(IntPtr h, IntPtr l) { if (Dimmable(h)) all.Add(h); return true; }, IntPtr.Zero);
    foreach (IntPtr h in all) FadeTo(h, h == fg || h == owner || GetAncestor(h, 3) == owner ? 255 : DIM);
  }
  static void OnFade(object sender, EventArgs e) {
    foreach (IntPtr h in new List<IntPtr>(fades.Keys)) {
      Fade f = fades[h];
      if (!IsWindow(h) || IsHungAppWindow(h)) { fades.Remove(h); continue; }
      double p = Math.Min(1.0, unchecked(Environment.TickCount - f.Start) / (double)FADE_MS);
      SetLayeredWindowAttributes(h, 0, (byte)(f.From + (f.To - f.From) * p), 2);
      if (p >= 1.0) { fades.Remove(h); if (f.To == 255) Solid(h); }
    }
    if (fades.Count == 0) fadeTimer.Stop();
  }
  static void OnFocus(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time) {
    ApplyFocus();
    recheck.Stop(); recheck.Start(); // workspace switches uncloak windows slightly later
  }
  static void Undim() {
    EnumWindows(delegate(IntPtr h, IntPtr l) { if (GetProp(h, DimProp) != IntPtr.Zero && !IsHungAppWindow(h)) Solid(h); return true; }, IntPtr.Zero);
  }

  static readonly HashSet<IntPtr> pending = new HashSet<IntPtr>();
  static readonly Dictionary<IntPtr, int> last = new Dictionary<IntPtr, int>();
  static System.Windows.Forms.Timer timer;
  static WinEventProc callback; // keep a reference so it is not collected

  static bool Eligible(IntPtr h) {
    int s = GetWindowLong(h, -16);
    // Needs a resizable frame and a maximize box; skips borderless games and child windows.
    return IsZoomed(h) && IsWindowVisible(h) && (s & 0x40000) != 0 && (s & 0x10000) != 0 && GetAncestor(h, 2) == h;
  }
  static void OnEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time) {
    if (obj != 0 || child != 0 || h == IntPtr.Zero) return;
    NoteSnap(h);
    if (!IsZoomed(h)) return;
    pending.Add(h);
    if (!timer.Enabled) timer.Start();
  }
  static void OnTick(object sender, EventArgs e) {
    int now = Environment.TickCount;
    foreach (IntPtr h in new List<IntPtr>(pending)) {
      int t;
      if (last.TryGetValue(h, out t) && unchecked(now - t) < 300) continue; // retry on a later tick
      pending.Remove(h);
      if (Eligible(h)) { Toggle(h); last[h] = Environment.TickCount; }
    }
    if (pending.Count == 0) {
      timer.Stop();
      if (last.Count > 200) last.Clear();
    }
  }

  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] static extern bool PostThreadMessage(uint tid, uint msg, IntPtr w, IntPtr l);
  const string MutexName = "Local\\SoftMaximizeWatcher", StopName = "Local\\SoftMaximizeStop";

  // Exit code 0 means "off" or "already running"; anything else is a crash. Gives up after 3 quick ones.
  static int Guard(string rest) {
    for (int quick = 0; quick < 3; ) {
      int start = Environment.TickCount;
      System.Diagnostics.ProcessStartInfo i = new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath, rest);
      i.UseShellExecute = false;
      using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(i)) { p.WaitForExit(); if (p.ExitCode == 0) return 0; }
      quick = unchecked(Environment.TickCount - start) < 60000 ? quick + 1 : 0;
      Thread.Sleep(500);
    }
    return 1;
  }

  static int Off() {
    bool gone;
    using (Mutex m = new Mutex(false, MutexName)) {
      try {
        gone = m.WaitOne(0);
        if (!gone) {
          using (EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.AutoReset, StopName)) { stop.Set(); gone = m.WaitOne(4000); }
        }
      } catch (AbandonedMutexException) { gone = true; }
      if (gone) { Undim(); m.ReleaseMutex(); } // also cleans up after a copy that crashed
    }
    return gone ? 0 : 1;
  }

  [STAThread] static int Main(string[] args) {
    SetProcessDpiAwarenessContext(new IntPtr(-4));
    if (args.Length > 0 && args[0] == "toggle") {
      long n = 0;
      if (args.Length > 1) long.TryParse(args[1], out n);
      return Toggle(n != 0 ? new IntPtr(n) : GetForegroundWindow()) ? 0 : 1;
    }
    if (args.Length > 0 && args[0] == "undim") { Undim(); return 0; }
    if (args.Length > 0 && args[0] == "off") return Off();
    if (args.Length > 0 && args[0] == "guard") return Guard(args.Length > 1 ? args[1] : "");
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException); // crash instead of showing a dialog
    bool first;
    using (EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.AutoReset, StopName))
    using (Mutex m = new Mutex(true, MutexName, out first)) {
      if (!first) return 0;
      stop.Reset();
      uint tid = GetCurrentThreadId();
      ThreadPool.RegisterWaitForSingleObject(stop, delegate { PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero); }, null, -1, true); // WM_QUIT
      timer = new System.Windows.Forms.Timer(); timer.Interval = 30; timer.Tick += OnTick;
      snapTimer = new System.Windows.Forms.Timer(); snapTimer.Interval = 80; snapTimer.Tick += OnSnapTick;
      callback = OnEvent;
      if (SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, callback, 0, 0, 2) == IntPtr.Zero) return 2;
      if (args.Length == 0 || args[0] != "nodim") {
        fadeTimer = new System.Windows.Forms.Timer(); fadeTimer.Interval = 15; fadeTimer.Tick += OnFade;
        recheck = new System.Windows.Forms.Timer(); recheck.Interval = 350;
        recheck.Tick += delegate { recheck.Stop(); ApplyFocus(); };
        focusCallback = OnFocus;
        SetWinEventHook(3, 3, IntPtr.Zero, focusCallback, 0, 0, 2);
        ApplyFocus();
      } else Undim();
      Application.Run();
      if (fadeTimer != null) { fadeTimer.Stop(); recheck.Stop(); }
      Undim();
      GC.KeepAlive(focusCallback);
      GC.KeepAlive(callback);
    }
    return 0;
  }
}
