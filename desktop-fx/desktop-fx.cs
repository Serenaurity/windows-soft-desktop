// desktop-fx: small weather-style effects that fall behind the focused window and in front of the
// others. Clicks pass through.
//   desktop-fx.exe <snow|sakura|rain|firefly|lantern|star> [amount=1] [speed=1] [size=1] [opacity=1]
//   desktop-fx.exe last                     start again with the effect and options used last (for logon)
//   desktop-fx.exe off                      fade out and exit
//   desktop-fx.exe shot <effect> <file.png> draw one frame to a picture (for tuning, nothing on screen)
// Starting another effect replaces the running one. Hides itself for full-screen apps and
// while the PC is locked, stops drawing while the focused window covers the screen, and halves the frame rate on battery.
// Build: see build.ps1
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// ---------------------------------------------------------------- sprites
// Premultiplied ARGB picture with an empty 1px edge, plus half-size copies for clean shrinking.
sealed class Sprite {
  public readonly int W, H; public readonly uint[] Px; public readonly Sprite Half;

  Sprite(int w, int h, uint[] px) {
    W = w; H = h; Px = px;
    if (w < 8 || h < 8) return;
    int hw = w / 2, hh = h / 2; uint[] d = new uint[hw * hh];
    for (int y = 1; y < hh - 1; y++) for (int x = 1; x < hw - 1; x++) {
      uint a = px[2 * y * w + 2 * x], b = px[2 * y * w + 2 * x + 1], c = px[(2 * y + 1) * w + 2 * x], e = px[(2 * y + 1) * w + 2 * x + 1], o = 0;
      for (int s = 0; s < 32; s += 8) o |= (((a >> s & 255) + (b >> s & 255) + (c >> s & 255) + (e >> s & 255)) / 4) << s;
      d[y * hw + x] = o;
    }
    Half = new Sprite(hw, hh, d);
  }

  public delegate void Painter(Graphics g);
  public static Sprite Paint(int w, int h, Painter p) {
    using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) {
      using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; p(g); }
      BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
      int[] raw = new int[w * h]; Marshal.Copy(d.Scan0, raw, 0, raw.Length); b.UnlockBits(d);
      uint[] px = new uint[w * h];
      for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) px[y * w + x] = unchecked((uint)raw[y * w + x]);
      return new Sprite(w, h, px);
    }
  }

  // Alpha and colour as a function of the distance from the centre (0) to the edge (1).
  public delegate double Falloff(double r);
  public static Sprite Round(int w, int h, Color inner, Color outer, Falloff alpha, Falloff mix) {
    uint[] px = new uint[w * h];
    for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) {
      double dx = (x + .5 - w / 2.0) / (w / 2.0 - 1), dy = (y + .5 - h / 2.0) / (h / 2.0 - 1), r = Math.Sqrt(dx * dx + dy * dy);
      if (r >= 1) continue;
      double a = Math.Max(0, Math.Min(1, alpha(r))), m = Math.Max(0, Math.Min(1, mix(r)));
      px[y * w + x] = (uint)(a * 255) << 24 | (uint)((inner.R + (outer.R - inner.R) * m) * a) << 16
        | (uint)((inner.G + (outer.G - inner.G) * m) * a) << 8 | (uint)((inner.B + (outer.B - inner.B) * m) * a);
    }
    return new Sprite(w, h, px);
  }
  public static double Smooth(double from, double to, double v) {
    v = Math.Max(0, Math.Min(1, (v - from) / (to - from))); return v * v * (3 - 2 * v);
  }
}

// ---------------------------------------------------------------- drawing surface
sealed unsafe class Canvas : IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int Size, W, H; public short Planes, Bits; public int Comp, Img, X, Y, Used, Imp, Pal; }
  [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
  [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, uint use, out IntPtr bits, IntPtr sec, uint off);
  [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

  public readonly int W, H; public readonly IntPtr Dc, Bits;
  readonly IntPtr bmp, old; readonly uint* px;
  readonly List<Rectangle> used = new List<Rectangle>();

  public Canvas(int w, int h) {
    W = w; H = h; Dc = CreateCompatibleDC(IntPtr.Zero);
    BITMAPINFO bi = new BITMAPINFO(); bi.Size = 40; bi.W = w; bi.H = -h; bi.Planes = 1; bi.Bits = 32;
    IntPtr bits; bmp = CreateDIBSection(Dc, ref bi, 0, out bits, IntPtr.Zero, 0);
    if (bmp == IntPtr.Zero) { DeleteDC(Dc); throw new OutOfMemoryException("CreateDIBSection"); }
    Bits = bits; px = (uint*)bits; old = SelectObject(Dc, bmp);
  }
  public void Dispose() { SelectObject(Dc, old); DeleteObject(bmp); DeleteDC(Dc); }

  // Only what the last frame touched has to be wiped.
  public void Clear() {
    foreach (Rectangle r in used)
      for (int y = r.Top; y < r.Bottom; y++) { uint* d = px + y * W + r.Left, e = d + r.Width; while (d < e) *d++ = 0; }
    used.Clear();
  }

  // Centre x,y; scale; clockwise angle; bilinear, so slow movement stays smooth.
  public void Draw(Sprite s, double x, double y, double sx, double sy, double angle, double alpha) {
    int ia = (int)(Math.Min(1, alpha) * 256);
    if (ia <= 0) return;
    if (Math.Abs(sx) < .04) sx = .04; if (Math.Abs(sy) < .04) sy = .04;
    while (s.Half != null && Math.Max(Math.Abs(sx), Math.Abs(sy)) <= .5) { s = s.Half; sx *= 2; sy *= 2; }
    double c = Math.Cos(angle), n = Math.Sin(angle), hw = s.W * Math.Abs(sx) / 2, hh = s.H * Math.Abs(sy) / 2;
    double ex = Math.Abs(c) * hw + Math.Abs(n) * hh + 1, ey = Math.Abs(n) * hw + Math.Abs(c) * hh + 1;
    int x0 = Math.Max(0, (int)Math.Floor(x - ex)), x1 = Math.Min(W, (int)Math.Ceiling(x + ex));
    int y0 = Math.Max(0, (int)Math.Floor(y - ey)), y1 = Math.Min(H, (int)Math.Ceiling(y + ey));
    if (x0 >= x1 || y0 >= y1) return;
    used.Add(new Rectangle(x0, y0, x1 - x0, y1 - y0));
    int du = (int)(c / sx * 65536), dv = (int)(-n / sy * 65536), sw = s.W, maxU = (s.W - 1) << 16, maxV = (s.H - 1) << 16;
    fixed (uint* src = s.Px) for (int yy = y0; yy < y1; yy++) {
      double dx = x0 + .5 - x, dy = yy + .5 - y;
      long u = (long)(((dx * c + dy * n) / sx + s.W / 2.0 - .5) * 65536), v = (long)(((dy * c - dx * n) / sy + s.H / 2.0 - .5) * 65536);
      uint* d = px + yy * W + x0;
      for (int xx = x0; xx < x1; xx++, d++, u += du, v += dv) {
        if (u < 0 || v < 0 || u >= maxU || v >= maxV) continue;
        uint* p = src + (int)(v >> 16) * sw + (int)(u >> 16);
        uint fu = (uint)(u >> 8) & 255, fv = (uint)(v >> 8) & 255, w3 = fu * fv >> 8, w1 = fu - w3, w2 = fv - w3, w0 = 256 - fu - fv + w3;
        uint a = p[0], b = p[1], e = p[sw], f = p[sw + 1];
        if ((a | b | e | f) == 0) continue;
        uint rb = ((a & 0xFF00FF) * w0 + (b & 0xFF00FF) * w1 + (e & 0xFF00FF) * w2 + (f & 0xFF00FF) * w3) >> 8 & 0xFF00FF;
        uint ag = ((a >> 8 & 0xFF00FF) * w0 + (b >> 8 & 0xFF00FF) * w1 + (e >> 8 & 0xFF00FF) * w2 + (f >> 8 & 0xFF00FF) * w3) >> 8 & 0xFF00FF;
        rb = rb * (uint)ia >> 8 & 0xFF00FF; ag = ag * (uint)ia >> 8 & 0xFF00FF;
        uint inv = 256 - (ag >> 16), o = *d;
        *d = (rb + ((o & 0xFF00FF) * inv >> 8 & 0xFF00FF)) | (ag + ((o >> 8 & 0xFF00FF) * inv >> 8 & 0xFF00FF)) << 8;
      }
    }
  }
}

// ---------------------------------------------------------------- effects
sealed class P { public double X, Y, Z, VX, VY, Rot, Spin, Phase, Rate, Life, Age; public int Kind; }

abstract class Effect {
  protected static readonly Random R = new Random();
  protected static double Rnd(double a, double b) { return a + R.NextDouble() * (b - a); }
  protected double W, H, U, T; // U: pixels per unit (screen scaling x size option)
  const double BASE_AMOUNT = .75; // share of each Count drawn at amount=1
  double speed;
  protected readonly List<P> Ps = new List<P>();
  protected abstract int Count { get; }                 // for a 1920x1080 screen
  protected abstract void Spawn(P p, bool anywhere);    // anywhere: first fill, otherwise enter from an edge
  protected abstract bool Move(P p, double dt);         // false: spawn again
  protected abstract void Paint(Canvas c, P p);
  protected virtual void Extra(Canvas c, double dt) { }
  protected double Wind { get { return Math.Sin(T * .13) * .6 + Math.Sin(T * .37 + 1) * .4; } }

  public void Init(int w, int h, double scale, double amount, double spd) {
    W = w; H = h; U = scale; speed = spd;
    int n = (int)Math.Ceiling(Count * BASE_AMOUNT * amount * Math.Min(3, w * (double)h / (1920 * 1080)));
    for (int i = 0; i < n; i++) { P p = new P(); Spawn(p, true); Ps.Add(p); }
  }
  public void Frame(Canvas c, double dt) {
    dt *= speed; T += dt;
    foreach (P p in Ps) { p.Age += dt; if (!Move(p, dt)) { p.Age = 0; Spawn(p, false); } Paint(c, p); }
    Extra(c, dt);
  }
  public static readonly string[] Names = { "snow", "sakura", "rain", "firefly", "lantern", "star" };
  public static Effect Create(string n) {
    switch (n) {
      case "snow": return new Snow(); case "sakura": return new Sakura(); case "rain": return new Rain();
      case "firefly": return new Firefly(); case "lantern": return new Lantern(); case "star": return new Star();
    }
    return null;
  }
}

sealed class Snow : Effect {
  // The blue-grey rim keeps white flakes visible on white windows.
  static readonly Sprite Soft = Sprite.Round(32, 32, Color.FromArgb(232, 241, 255), Color.FromArgb(120, 155, 205),
    delegate(double r) { return r < .5 ? 1 - .25 * r : .87 * (1 - Sprite.Smooth(.45, 1, r)); }, delegate(double r) { return Sprite.Smooth(0, 1, r); });
  static readonly Sprite Crystal = Sprite.Paint(64, 64, delegate(Graphics g) {
    g.TranslateTransform(32, 32);
    for (int pass = 0; pass < 2; pass++)
      using (Pen p = new Pen(pass == 0 ? Color.FromArgb(120, 105, 140, 190) : Color.White, pass == 0 ? 6.5f : 3.2f)) {
        p.StartCap = p.EndCap = LineCap.Round;
        for (int i = 0; i < 6; i++) {
          g.DrawLine(p, 0, 0, 0, -26);
          g.DrawLine(p, 0, -16, -7, -23); g.DrawLine(p, 0, -16, 7, -23);
          g.DrawLine(p, 0, -8, -5, -13); g.DrawLine(p, 0, -8, 5, -13);
          g.RotateTransform(60);
        }
      }
  });
  protected override int Count { get { return 120; } }
  protected override void Spawn(P p, bool any) {
    p.Z = Math.Pow(R.NextDouble(), 1.8); p.Kind = p.Z > .45 && R.Next(3) == 0 ? 1 : 0;
    p.X = Rnd(-60, W + 60); p.Y = any ? Rnd(0, H) : -20 * U;
    p.VY = (24 + 62 * p.Z) * U * Rnd(.85, 1.15); p.Phase = Rnd(0, 6.28); p.Rate = Rnd(.4, 1.1);
    p.Rot = Rnd(0, 6.28); p.Spin = Rnd(-.7, .7);
  }
  protected override bool Move(P p, double dt) {
    p.X += (Math.Sin(T * p.Rate + p.Phase) * 14 + Wind * (12 + 34 * p.Z)) * U * dt;
    p.Y += p.VY * dt; p.Rot += p.Spin * dt;
    if (p.X < -70) p.X = W + 60; else if (p.X > W + 70) p.X = -60;
    return p.Y < H + 20 * U;
  }
  protected override void Paint(Canvas c, P p) {
    double s = p.Kind == 1 ? (11 + 9 * p.Z) / 64 : (3.5 + 7.5 * p.Z) / 32;
    c.Draw(p.Kind == 1 ? Crystal : Soft, p.X, p.Y, s * U, s * U, p.Rot, .5 + .45 * p.Z);
  }
}

sealed class Sakura : Effect {
  static void Petal(Graphics g, Color root, Color tip) { // root at 0,0 pointing up, about 24 x 34
    using (GraphicsPath b = new GraphicsPath()) {
      b.AddBezier(0, 0, -15, -9, -15, -27, -4.5f, -34); b.AddLine(-4.5f, -34, 0, -28); b.AddLine(0, -28, 4.5f, -34);
      b.AddBezier(4.5f, -34, 15, -27, 15, -9, 0, 0); b.CloseFigure();
      using (LinearGradientBrush f = new LinearGradientBrush(new PointF(0, 1), new PointF(0, -35), root, tip)) g.FillPath(f, b);
      using (Pen e = new Pen(Color.FromArgb(70, 205, 95, 140), 1f)) { g.DrawPath(e, b); g.DrawLine(e, 0, -3, 0, -20); }
    }
  }
  static Sprite One(Color root, Color tip) { return Sprite.Paint(40, 40, delegate(Graphics g) { g.TranslateTransform(20, 37); Petal(g, root, tip); }); }
  static readonly Sprite[] Kinds = {
    One(Color.FromArgb(240, 130, 170), Color.FromArgb(255, 208, 224)), One(Color.FromArgb(246, 160, 190), Color.FromArgb(255, 228, 237)),
    Sprite.Paint(80, 80, delegate(Graphics g) {
      g.TranslateTransform(40, 41);
      for (int i = 0; i < 5; i++) { Petal(g, Color.FromArgb(236, 110, 158), Color.FromArgb(255, 218, 231)); g.RotateTransform(72); }
      using (Pen p = new Pen(Color.FromArgb(220, 190, 60, 110), 1.2f)) using (Brush y = new SolidBrush(Color.FromArgb(255, 226, 120)))
        for (int i = 0; i < 7; i++) { g.DrawLine(p, 0, 0, 0, -9); g.FillEllipse(y, -1.8f, -11, 3.6f, 3.6f); g.RotateTransform(360f / 7); }
    }) };
  protected override int Count { get { return 42; } }
  protected override void Spawn(P p, bool any) {
    p.Kind = R.Next(9) == 0 ? 2 : R.Next(2); p.Z = R.NextDouble();
    p.X = Rnd(-W * .15, W); p.Y = any ? Rnd(0, H) : -30 * U;
    p.VY = (34 + 40 * p.Z) * U; p.Phase = Rnd(0, 6.28); p.Rate = Rnd(.7, 1.5); p.Rot = Rnd(0, 6.28); p.Spin = Rnd(-.9, .9);
  }
  protected override bool Move(P p, double dt) {
    double sway = Math.Sin(T * p.Rate + p.Phase);
    p.X += (sway * 34 + 22 + Wind * 26) * U * dt;
    p.Y += p.VY * (1 - .35 * Math.Abs(sway)) * dt;       // a petal slows down at the end of each swing
    p.Rot += (p.Spin + sway * .8) * dt;
    if (p.X > W + 40 * U) p.X = -30 * U;
    return p.Y < H + 30 * U;
  }
  protected override void Paint(Canvas c, P p) {
    double s = (p.Kind == 2 ? (17 + 7 * p.Z) / 80 : (11 + 9 * p.Z) / 40) * U, tumble = Math.Cos(T * p.Rate * 1.3 + p.Phase * 2);
    if (p.Kind == 2) tumble = .8 + .2 * tumble;
    c.Draw(Kinds[p.Kind], p.X, p.Y, s, s * (tumble < 0 ? Math.Min(-.2, tumble) : Math.Max(.2, tumble)), p.Rot, .7 + .28 * p.Z);
  }
}

sealed class Rain : Effect {
  static readonly Sprite Streak = Sprite.Paint(8, 96, delegate(Graphics g) {
    using (LinearGradientBrush b = new LinearGradientBrush(new PointF(0, 0), new PointF(0, 96), Color.FromArgb(0, 125, 170, 220), Color.FromArgb(255, 172, 206, 240)))
      g.FillPolygon(b, new PointF[] { new PointF(4, 2), new PointF(5.8f, 90), new PointF(4, 94), new PointF(2.2f, 90) });
  });
  static readonly Sprite Drop = Sprite.Round(16, 16, Color.FromArgb(215, 235, 252), Color.FromArgb(110, 155, 210),
    delegate(double r) { return 1 - Sprite.Smooth(.4, 1, r); }, delegate(double r) { return r; });
  readonly List<P> splash = new List<P>();
  protected override int Count { get { return 120; } }
  protected override void Spawn(P p, bool any) {
    p.Z = R.NextDouble(); p.X = Rnd(-W * .1, W * 1.1); p.Y = any ? Rnd(-H * .1, H) : Rnd(-H * .35, -40);
    p.VY = (620 + 560 * p.Z) * U;
  }
  protected override bool Move(P p, double dt) {
    p.VX = p.VY * (.07 + .07 * Wind); p.X += p.VX * dt; p.Y += p.VY * dt;
    if (p.Y < H) return true;
    if (p.Z > .35) for (int i = R.Next(2, 4); i > 0; i--)
      splash.Add(new P { X = p.X, Y = H - 1, VX = Rnd(-55, 55) * U, VY = Rnd(-150, -70) * U, Z = Rnd(.5, 1), Life = Rnd(.25, .42) });
    return false;
  }
  protected override void Paint(Canvas c, P p) {
    c.Draw(Streak, p.X, p.Y, (.38 + .3 * p.Z) * U, (.2 + .3 * p.Z) * U, -Math.Atan2(p.VX, p.VY), .28 + .45 * p.Z);
  }
  protected override void Extra(Canvas c, double dt) {
    for (int i = splash.Count - 1; i >= 0; i--) {
      P p = splash[i]; p.Age += dt; p.VY += 520 * U * dt; p.X += p.VX * dt; p.Y += p.VY * dt;
      if (p.Age > p.Life) { splash.RemoveAt(i); continue; }
      c.Draw(Drop, p.X, p.Y, .2 * p.Z * U, .2 * p.Z * U, 0, .8 * (1 - p.Age / p.Life));
    }
  }
}

sealed class Firefly : Effect {
  static readonly Sprite Glow = Sprite.Round(96, 96, Color.FromArgb(244, 255, 150), Color.FromArgb(150, 210, 40),
    delegate(double r) { return .5 * Math.Pow(1 - r, 2.4); }, delegate(double r) { return r * 1.6; });
  static readonly Sprite Core = Sprite.Round(24, 24, Color.FromArgb(255, 255, 225), Color.FromArgb(205, 235, 60),
    delegate(double r) { return 1 - Sprite.Smooth(.35, 1, r); }, delegate(double r) { return Sprite.Smooth(.15, .7, r); });
  protected override int Count { get { return 30; } }
  protected override void Spawn(P p, bool any) {
    p.X = Rnd(0, W); p.Y = H * (1 - Math.Pow(R.NextDouble(), 1.4)); // more of them low on the screen
    p.Z = Rnd(.55, 1); p.Rot = Rnd(0, 6.28); p.Phase = Rnd(0, 6.28); p.Rate = Rnd(.55, 1.2); p.Life = Rnd(14, 34); p.VY = Rnd(12, 30);
    if (any) p.Age = Rnd(0, p.Life);
  }
  protected override bool Move(P p, double dt) {
    p.Rot += (Math.Sin(T * p.Rate + p.Phase) + Math.Sin(T * .43 + p.Phase * 3)) * 1.1 * dt;
    double v = p.VY * U * (.6 + .4 * Math.Sin(T * .7 + p.Phase));
    p.X += Math.Cos(p.Rot) * v * dt; p.Y += Math.Sin(p.Rot) * v * .7 * dt;
    return p.Age < p.Life && p.X > -40 && p.X < W + 40 && p.Y > -40 && p.Y < H + 40;
  }
  protected override void Paint(Canvas c, P p) {
    double b = .5 + .5 * Math.Sin(T * p.Rate * 1.7 + p.Phase);
    b = (.12 + .88 * b * b) * Math.Min(1, Math.Min(p.Age, p.Life - p.Age) / 2);
    c.Draw(Glow, p.X, p.Y, .46 * p.Z * U, .46 * p.Z * U, 0, b);
    c.Draw(Core, p.X, p.Y, .26 * p.Z * U, .26 * p.Z * U, 0, b);
  }
}

sealed class Lantern : Effect {
  static readonly Sprite Glow = Sprite.Round(128, 128, Color.FromArgb(255, 190, 90), Color.FromArgb(255, 120, 30),
    delegate(double r) { return .42 * Math.Pow(1 - r, 2); }, delegate(double r) { return r; });
  static readonly Sprite Body = Sprite.Paint(64, 80, delegate(Graphics g) { // the tall paper lantern of Yi Peng
    using (GraphicsPath b = new GraphicsPath()) {
      b.AddBezier(18, 70, 14, 50, 8, 36, 9, 22); b.AddBezier(9, 22, 11, 4, 53, 4, 55, 22); b.AddBezier(55, 22, 56, 36, 50, 50, 46, 70); b.CloseFigure();
      using (LinearGradientBrush f = new LinearGradientBrush(new PointF(0, 74), new PointF(0, 5), Color.FromArgb(255, 244, 190), Color.FromArgb(226, 96, 30))) {
        ColorBlend m = new ColorBlend(3); m.Positions = new float[] { 0, .4f, 1 };
        m.Colors = new Color[] { Color.FromArgb(255, 246, 196), Color.FromArgb(255, 178, 78), Color.FromArgb(224, 92, 30) };
        f.InterpolationColors = m; g.FillPath(f, b);
      }
      g.SetClip(b);
      using (Pen p = new Pen(Color.FromArgb(60, 150, 50, 10), 1.6f)) { g.DrawBezier(p, 27, 72, 23, 50, 20, 30, 25, 6); g.DrawBezier(p, 37, 72, 41, 50, 44, 30, 39, 6); }
      g.ResetClip();
    }
    using (Pen p = new Pen(Color.FromArgb(170, 80, 25), 2.4f)) g.DrawEllipse(p, 18, 66.5f, 28, 7);
    using (Brush f = new SolidBrush(Color.FromArgb(255, 255, 235))) g.FillEllipse(f, 28, 62, 8, 9);
  });
  protected override int Count { get { return 16; } }
  protected override void Spawn(P p, bool any) {
    p.Z = Math.Pow(R.NextDouble(), 1.4); p.X = Rnd(0, W); p.Y = any ? Rnd(0, H) : H + Rnd(50, 160) * U;
    p.VY = -(13 + 17 * p.Z) * U; p.Phase = Rnd(0, 6.28); p.Rate = Rnd(.25, .55);
  }
  protected override bool Move(P p, double dt) {
    p.X += (Math.Sin(T * p.Rate + p.Phase) * 7 + Wind * 7 * (.4 + p.Z)) * U * dt; p.Y += p.VY * dt;
    p.Rot = Math.Sin(T * p.Rate * 1.6 + p.Phase) * .09;
    return p.Y > -60 * U;
  }
  protected override void Paint(Canvas c, P p) {
    double s = (.2 + .32 * p.Z) * U, flick = .84 + .1 * Math.Sin(T * 7 + p.Phase * 5) * Math.Sin(T * 3.1 + p.Phase) + .06 * Math.Sin(T * 13 + p.Phase);
    double a = Math.Min(1, Math.Max(0, p.Y / (H * .16))) * (.6 + .38 * p.Z); // fades away near the top
    c.Draw(Glow, p.X, p.Y + 14 * s, s * 1.35, s * 1.35, 0, a * flick);
    c.Draw(Body, p.X, p.Y, s, s, p.Rot, a);
  }
}

sealed class Star : Effect {
  static Sprite Sparkle(Color c) {
    return Sprite.Paint(64, 64, delegate(Graphics g) {
      using (GraphicsPath e = new GraphicsPath()) {
        e.AddEllipse(8, 8, 48, 48);
        using (PathGradientBrush b = new PathGradientBrush(e)) { b.CenterColor = Color.FromArgb(120, c); b.SurroundColors = new Color[] { Color.FromArgb(0, c) }; g.FillPath(b, e); }
      }
      PointF[] pts = new PointF[8];
      for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4, r = i % 2 == 0 ? 29 : 4.6; pts[i] = new PointF(32 + (float)(Math.Sin(a) * r), 32 - (float)(Math.Cos(a) * r)); }
      using (Brush b = new SolidBrush(c)) g.FillPolygon(b, pts);
      using (Brush b = new SolidBrush(Color.FromArgb(255, 255, 250))) g.FillEllipse(b, 28, 28, 8, 8);
    });
  }
  static Sprite Dot(Color c) {
    return Sprite.Round(24, 24, Color.White, c, delegate(double r) { return 1 - Sprite.Smooth(.25, 1, r); }, delegate(double r) { return Sprite.Smooth(.1, .5, r); });
  }
  static readonly Color Gold = Color.FromArgb(255, 200, 92), Blue = Color.FromArgb(134, 178, 255);
  static readonly Sprite[] Kinds = { Dot(Blue), Dot(Gold), Sparkle(Gold), Sparkle(Blue) };
  static readonly Sprite Tail = Sprite.Paint(256, 12, delegate(Graphics g) {
    using (LinearGradientBrush b = new LinearGradientBrush(new PointF(0, 0), new PointF(256, 0), Color.FromArgb(0, 120, 165, 255), Color.FromArgb(255, 232, 240, 255)))
      g.FillPolygon(b, new PointF[] { new PointF(2, 6), new PointF(248, 3.4f), new PointF(253, 6), new PointF(248, 8.6f) });
  });
  P meteor; double next = 2.5;
  protected override int Count { get { return 75; } }
  protected override void Spawn(P p, bool any) {
    p.X = Rnd(0, W); p.Y = H * Math.Pow(R.NextDouble(), 1.3); p.Z = R.NextDouble();
    p.Kind = R.Next(4) == 0 ? R.Next(2, 4) : R.Next(2); p.Life = Rnd(2.5, 7); p.Rot = Rnd(-.15, .15);
    if (any) p.Age = Rnd(0, p.Life);
  }
  protected override bool Move(P p, double dt) { return p.Age < p.Life; }
  protected override void Paint(Canvas c, P p) {
    double k = Math.Sin(p.Age / p.Life * Math.PI), a = k * (.78 + .22 * Math.Sin(p.Age * 5 + p.Z * 6));
    double s = (p.Kind >= 2 ? (12 + 12 * p.Z) / 64 * (.7 + .3 * k) : (3 + 4 * p.Z) / 24) * U;
    c.Draw(Kinds[p.Kind], p.X, p.Y, s, s, p.Rot, a * .95);
  }
  protected override void Extra(Canvas c, double dt) {
    if (meteor == null) {
      if ((next -= dt) > 0) return;
      double a = Rnd(.32, .62), v = Rnd(620, 880) * U; bool left = R.Next(2) == 0;
      meteor = new P { X = left ? Rnd(W * .4, W) : Rnd(0, W * .6), Y = Rnd(H * .03, H * .35), VX = Math.Cos(a) * v * (left ? -1 : 1), VY = Math.Sin(a) * v, Life = Rnd(.8, 1.2) };
      next = Rnd(4, 11);
    }
    P m = meteor; m.Age += dt; m.X += m.VX * dt; m.Y += m.VY * dt;
    if (m.Age >= m.Life) { meteor = null; return; }
    double q = m.Age / m.Life, f = Math.Min(1, q * 5) * (1 - q * q), len = .75 * Math.Min(1, q * 3), ang = Math.Atan2(m.VY, m.VX);
    c.Draw(Tail, m.X - Math.Cos(ang) * 124 * len * U, m.Y - Math.Sin(ang) * 124 * len * U, len * U, .6 * U, ang, f);
    c.Draw(Kinds[0], m.X, m.Y, .42 * U, .42 * U, 0, f);
  }
}

// ---------------------------------------------------------------- one overlay per screen
sealed class Overlay : NativeWindow, IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
  [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref POINT size, IntPtr src, ref POINT from, uint key, ref BLEND b, uint flags);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
  [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);

  readonly Rectangle area; readonly Canvas canvas; readonly Effect fx;
  bool visible, covered; double shown; // shown: own fade, 0..1
  public bool Idle { get { return !visible; } }

  public Overlay(Rectangle bounds, Effect e, double scale, double amount, double speed) {
    area = bounds; fx = e; canvas = new Canvas(bounds.Width, bounds.Height);
    fx.Init(bounds.Width, bounds.Height, scale, amount, speed);
    CreateParams p = new CreateParams();
    p.Caption = "desktop-fx"; p.X = bounds.X; p.Y = bounds.Y; p.Width = bounds.Width; p.Height = bounds.Height;
    p.Style = unchecked((int)0x80000000);                               // popup
    p.ExStyle = 0x80000 | 0x20 | 0x80 | 0x08000000;                     // layered, click-through, tool, no-activate
    CreateHandle(p);
  }
  public void Dispose() { DestroyHandle(); canvas.Dispose(); }

  public void Frame(double dt, double alpha) {
    canvas.Clear(); fx.Frame(canvas, dt);
    shown = Math.Max(0, Math.Min(1, shown + (covered ? -dt / .3 : dt / .8))); alpha *= shown;
    POINT pos, size, from; pos.X = area.X; pos.Y = area.Y; size.X = area.Width; size.Y = area.Height; from.X = from.Y = 0;
    BLEND b; b.Op = 0; b.Flags = 0; b.Alpha = (byte)(Math.Max(0, Math.Min(1, alpha)) * 255); b.Format = 1;
    UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, canvas.Dc, ref from, 0, ref b, 2);
  }
  // Called twice a second and on every focus change: hide for full-screen apps on this screen.
  public void Check(bool locked) {
    if (locked || FullScreen()) { Show(false); return; }
    Place(); covered = Covered();
    if (!covered) Show(true); else if (shown <= 0) Show(false);
  }
  void Show(bool on) {
    if (on != visible) { visible = on; ShowWindow(Handle, on ? 8 : 0); }
    if (!on) shown = 0;
  }
  // True when the window in front fills the work area (soft-maximize leaves only a thin gap).
  bool Covered() {
    RECT r; int cloaked;
    if (under == IntPtr.Zero || under == GetShellWindow() || !IsWindowVisible(under) || IsIconic(under) || !GetWindowRect(under, out r)) return false;
    if (DwmGetWindowAttribute(under, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
    Rectangle work = Screen.FromRectangle(area).WorkingArea, part = Rectangle.Intersect(work, Rectangle.FromLTRB(r.L, r.T, r.R, r.B));
    return part.Width * (double)part.Height >= .95 * work.Width * work.Height;
  }
  // Sit right below the focused window. Always-on-top windows (bar, launcher, menus) are never
  // covered, and while one of them has focus the overlay stays where it was.
  void Place() {
    const uint F = 0x0001 | 0x0002 | 0x0010 | 0x0200 | 0x0400; // no size, move, activate, owner order, notify
    IntPtr h = GetForegroundWindow(), o;
    if (h == IntPtr.Zero) return;
    string n = ClassOf(h);
    if (h == GetShellWindow() || n == "WorkerW" || n == "Progman") { // desktop: in front of all normal windows
      if (under == GetShellWindow()) return;
      SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, F); SetWindowPos(Handle, new IntPtr(-2), 0, 0, 0, 0, F);
      under = GetShellWindow(); return;
    }
    // Click-through windows count too: YASB puts an invisible full-screen one in focus while it changes the wallpaper.
    if ((GetWindowLong(h, -20) & 0x28) != 0 || Array.IndexOf(ShellClasses, n) >= 0) return;
    while ((o = GetWindow(h, 4)) != IntPtr.Zero && IsWindowVisible(o)) h = o; // a dialog: go below its main window too
    IntPtr above = Handle;
    do above = GetWindow(above, 3); while (above != IntPtr.Zero && !IsWindowVisible(above));
    if (above != h) SetWindowPos(Handle, h, 0, 0, 0, 0, F);
    under = h;
  }
  IntPtr under;
  static readonly string[] ShellClasses = { "XamlExplorerHostIslandWindow", "Windows.UI.Core.CoreWindow", "ForegroundStaging" }; // Alt+Tab, Start
  static string ClassOf(IntPtr h) { System.Text.StringBuilder c = new System.Text.StringBuilder(64); GetClassName(h, c, 64); return c.ToString(); }
  bool FullScreen() {
    IntPtr h = GetForegroundWindow(); RECT r;
    if (h == IntPtr.Zero || h == GetShellWindow() || !GetWindowRect(h, out r)) return false;
    if (r.L > area.Left || r.T > area.Top || r.R < area.Right || r.B < area.Bottom) return false;
    if ((GetWindowLong(h, -16) & 0x01C00000) == 0x01C00000) return false; // a normal maximized window with a title bar
    if ((GetWindowLong(h, -20) & 0x20) != 0) return false;                // another click-through overlay
    string n = ClassOf(h);
    return n != "WorkerW" && n != "Progman" && Array.IndexOf(ShellClasses, n) < 0;
  }
}

static class Program {
  [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
  [DllImport("dwmapi.dll")] static extern int DwmFlush();
  const double BASE_OPACITY = .65; // strength at opacity=1
  static readonly string LastFile = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "desktop-fx", "last.txt");
  static volatile bool locked, screensChanged;

  static double Opt(string[] args, string name, double min, double max) {
    double v;
    foreach (string a in args)
      if (a.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase) && double.TryParse(a.Substring(name.Length + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v))
        return Math.Max(min, Math.Min(max, v));
    return 1;
  }

  [STAThread] static int Main(string[] args) {
    SetProcessDpiAwarenessContext(new IntPtr(-4));
    string cmd = args.Length > 0 ? args[0].ToLowerInvariant() : "snow";
    if (cmd == "shot") return args.Length > 2 ? Shot(args[1], args[2]) : 1;
    if (cmd == "last") {
      try { args = System.IO.File.ReadAllText(LastFile).Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); } catch (System.IO.IOException) { args = new string[0]; }
      cmd = args.Length > 0 && Array.IndexOf(Effect.Names, args[0]) >= 0 ? args[0] : "snow";
    } else if (Array.IndexOf(Effect.Names, cmd) >= 0) {
      try { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LastFile)); System.IO.File.WriteAllText(LastFile, string.Join(" ", args).ToLowerInvariant()); }
      catch (System.IO.IOException) { } catch (UnauthorizedAccessException) { }
    }
    if (cmd != "off" && Array.IndexOf(Effect.Names, cmd) < 0) return 1;

    using (EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\DesktopFxStop"))
    using (Mutex one = new Mutex(false, "Local\\DesktopFx")) {
      bool mine = Take(one, 0);
      if (!mine) { stop.Set(); mine = Take(one, 4000); }
      if (!mine) return 2;                              // the old copy did not leave
      try { stop.Reset(); if (cmd != "off") Run(cmd, args, stop); }
      finally { one.ReleaseMutex(); }
    }
    return 0;
  }
  static bool Take(Mutex m, int ms) { try { return m.WaitOne(ms); } catch (AbandonedMutexException) { return true; } }

  static List<Overlay> Open(string name, string[] args) {
    double dpi; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96.0;
    double scale = dpi * Opt(args, "size", .3, 4), amount = Opt(args, "amount", .05, 5), speed = Opt(args, "speed", .1, 5);
    List<Overlay> all = new List<Overlay>();
    foreach (Screen s in Screen.AllScreens) all.Add(new Overlay(s.Bounds, Effect.Create(name), scale, amount, speed));
    return all;
  }

  static void Run(string name, string[] args, WaitHandle stop) {
    Microsoft.Win32.SystemEvents.SessionSwitch += delegate(object o, Microsoft.Win32.SessionSwitchEventArgs e) {
      if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) locked = true;
      if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) locked = false;
    };
    Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { screensChanged = true; };
    double opacity = BASE_OPACITY * Opt(args, "opacity", .05, 1.5), fade = 0, last = 0, checkAt = 0, frame = 1 / 60.0;
    bool leaving = false; IntPtr focus = IntPtr.Zero;
    List<Overlay> all = Open(name, args);
    Stopwatch w = Stopwatch.StartNew();
    try {
      while (true) {
        Application.DoEvents();
        double now = w.Elapsed.TotalSeconds;
        IntPtr fg = Overlay.GetForegroundWindow();
        if (now >= checkAt || fg != focus) {
          checkAt = now + .5; focus = fg;
          if (screensChanged) { screensChanged = false; foreach (Overlay o in all) o.Dispose(); all.Clear(); all = Open(name, args); }
          foreach (Overlay o in all) o.Check(locked);
          frame = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline ? 1 / 30.0 : 1 / 60.0;
        }
        bool any = false; foreach (Overlay o in all) any |= !o.Idle;
        if (!leaving && stop.WaitOne(any ? 0 : 150)) leaving = true;
        if (!any) { if (leaving) return; last = w.Elapsed.TotalSeconds; continue; }

        // Follow the monitor's own rhythm, skipping refreshes on fast screens.
        double t0 = w.Elapsed.TotalSeconds;
        if (DwmFlush() != 0 || w.Elapsed.TotalSeconds - t0 < .0005) Thread.Sleep(5);
        now = w.Elapsed.TotalSeconds;
        if (now - last < frame * .8) continue;
        double dt = Math.Min(.05, now - last); last = now;
        fade = Math.Max(0, Math.Min(1, fade + (leaving ? -dt / .35 : dt / .8)));
        if (leaving && fade <= 0) return;
        foreach (Overlay o in all) if (!o.Idle) o.Frame(dt, fade * opacity);
      }
    } finally { foreach (Overlay o in all) o.Dispose(); }
  }

  static int Shot(string name, string file) {
    Effect e = Effect.Create(name); if (e == null) return 1;
    const int w = 960, h = 540;
    using (Canvas c = new Canvas(w, h)) {
      e.Init(w, h, 1.25, 2, 1);
      for (int i = 0; i < 190; i++) { c.Clear(); e.Frame(c, 1 / 60.0); }
      using (Bitmap b = new Bitmap(w, h)) using (Graphics g = Graphics.FromImage(b)) using (Bitmap top = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, c.Bits)) {
        g.Clear(Color.FromArgb(24, 26, 38)); g.FillRectangle(Brushes.White, w * 2 / 3, 0, w / 3, h); // dark and white window
        g.DrawImage(top, 0, 0, w, h); b.Save(file, ImageFormat.Png);
      }
    }
    return 0;
  }
}
