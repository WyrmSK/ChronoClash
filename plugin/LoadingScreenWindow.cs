using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// Remix 9.4: the loading screen's own window, over the game's, on its own thread. The game's thread stands still for most of the start
// (the plugin gets ready on it), so anything drawn by the game itself would freeze or not be there yet. Plain Windows drawing (GDI and
// GDI+), no client and no Unity, so it can be opened on its own to look at it.
// It never takes the keyboard or the foreground, stays right above the game's window (another program over the game stays over this too)
// and goes with it when it moves, changes size or is minimized.
internal sealed class LoadingScreenWindow
{
    private const double Limit = 120;        // whatever happens, it is gone after this
    private readonly string background, logo;
    private readonly string[] lines;
    private readonly string locale;
    private readonly double expected;
    private readonly uint gameThread;
    private readonly Action<string> log;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Thread thread;
    private volatile bool closing, stopped;
    private IntPtr window, game;
    private WndProc procedure;   // kept alive for Windows

    internal IntPtr Handle => window;
    internal bool Running => thread.IsAlive;
    internal double Seconds => clock.Elapsed.TotalSeconds;

    // Made on the game's own thread: its window belongs to it.
    internal LoadingScreenWindow(string background, string logo, string[] lines, double expected, Action<string> log, string locale = "")
    {
        this.background = background; this.logo = logo; this.lines = lines; this.expected = expected; this.log = log; this.locale = locale;
        gameThread = GetCurrentThreadId();
        thread = new Thread(Run) { IsBackground = true, Name = "ChronoClash loading screen" };
        thread.Start();
    }

    // The game is ready: the bar fills and the picture fades away.
    internal void Close() => closing = true;

    // The game is leaving: gone at once.
    internal void Stop() { stopped = true; thread.Join(500); }

    private void Run()
    {
        IntPtr token = IntPtr.Zero;
        var canvas = new Canvas();
        try
        {
            while (!stopped && !closing && (game = FindGame()) == IntPtr.Zero) { if (Seconds > Limit) return; Thread.Sleep(15); }
            if (stopped || closing) return;
            var input = new GdiplusStartupInput { Version = 1 };
            Check(GdiplusStartup(out token, ref input, IntPtr.Zero), "start");
            Open();
            double closedAt = -1;
            bool shown = false;
            while (!stopped && Seconds < Limit && IsWindow(game))
            {
                // Never a blocking wait for messages: the game must be able to leave at any time.
                while (PeekMessageW(out Message message, IntPtr.Zero, 0, 0, 1)) { TranslateMessage(ref message); DispatchMessageW(ref message); }
                if (closing && closedAt < 0) closedAt = Seconds;
                double left = closedAt < 0 ? 1 : 1 - (Seconds - closedAt - 0.15) / 0.35;
                if (left <= 0) break;
                if (IsIconic(game) || !GetClientRect(game, out Rect client) || client.Right < 64 || client.Bottom < 64)
                {
                    if (shown) { ShowWindow(window, 0); shown = false; }
                    Thread.Sleep(30);
                    continue;
                }
                var corner = new Point();
                ClientToScreen(game, ref corner);
                bool fresh = canvas.Size(window, client.Right, client.Bottom, background, logo, locale);
                IntPtr above = GetWindow(game, 3);
                uint flags = 0x10 | 0x40 | (above == window ? 0x4u : 0);   // no activation, shown, and no change of order when it is in place
                SetWindowPos(window, above == window ? IntPtr.Zero : above, corner.X, corner.Y, client.Right, client.Bottom, flags);
                SetLayeredWindowAttributes(window, 0, (byte)(255 * Math.Min(1, left)), 2);
                double now = Seconds;
                canvas.Draw(window, closedAt < 0 ? LoadingScreenRules.Progress(now, expected) : 1,
                    lines[LoadingScreenRules.LineAt(now) % lines.Length], LoadingScreenRules.LineAlpha(now), fresh || !shown);
                if (fresh) log("LOADING_SCREEN drawn " + client.Right + "x" + client.Bottom + " after " + clock.ElapsedMilliseconds + " ms");
                shown = true;
                Thread.Sleep(closedAt < 0 ? 30 : 12);
            }
        }
        catch (Exception error) { log("LOADING_SCREEN stopped: " + error.Message); }
        finally
        {
            canvas.Dispose();
            if (window != IntPtr.Zero) DestroyWindow(window);
            if (token != IntPtr.Zero) GdiplusShutdown(token);
        }
    }

    private IntPtr FindGame()
    {
        IntPtr found = IntPtr.Zero;
        EnumThreadWindows(gameThread, (candidate, _) => {
            if (!IsWindowVisible(candidate) || !GetClientRect(candidate, out Rect size) || size.Right < 64) return true;
            found = candidate;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private void Open()
    {
        procedure = (handle, message, w, l) => {
            if (message == 0x21) return (IntPtr)3;                                                           // a click never activates it
            if (message == 0x14) return (IntPtr)1;                                                           // no background of its own
            if (message == 0x20) { SetCursor(LoadCursorW(IntPtr.Zero, (IntPtr)32514)); return (IntPtr)1; }   // the waiting cursor
            return DefWindowProcW(handle, message, w, l);
        };
        IntPtr module = GetModuleHandleW(null);
        string name = "ChronoClashLoading" + GetCurrentThreadId();
        var type = new WindowClass { Size = (uint)Marshal.SizeOf(typeof(WindowClass)), Procedure = Marshal.GetFunctionPointerForDelegate(procedure), Instance = module, Name = name };
        if (RegisterClassExW(ref type) == 0) throw new InvalidOperationException("window class " + Marshal.GetLastWin32Error());
        // Layered (it fades), never activated, not on the taskbar; no owner: a window owned across threads would wait for the game's.
        window = CreateWindowExW(0x80000 | 0x8000000 | 0x80, name, "ChronoClash", 0x80000000, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, module, IntPtr.Zero);
        if (window == IntPtr.Zero) throw new InvalidOperationException("window " + Marshal.GetLastWin32Error());
    }

    private static void Check(int status, string what)
    {
        if (status != 0) throw new InvalidOperationException("drawing: " + what + " " + status);
    }

    // The still picture is made once per window size; after that only the strip with the line and the bar is drawn again.
    private sealed class Canvas
    {
        private int width, height;
        private IntPtr still, stillBitmap, stillOld, strip, stripBitmap, stripOld, font, family, format;
        private LoadingScreenRules.Box part;

        internal bool Size(IntPtr window, int w, int h, string background, string logo, string locale = "")
        {
            if (w == width && h == height) return false;
            Dispose();
            width = w; height = h;
            LoadingScreenRules.Box text = LoadingScreenRules.Text(w, h), bar = LoadingScreenRules.Bar(w, h);
            part = new LoadingScreenRules.Box(0, text.Y, w, bar.Bottom + 2 - text.Y);
            IntPtr screen = GetDC(window);
            still = CreateCompatibleDC(screen); stillBitmap = CreateCompatibleBitmap(screen, w, h); stillOld = SelectObject(still, stillBitmap);
            strip = CreateCompatibleDC(screen); stripBitmap = CreateCompatibleBitmap(screen, w, part.Height); stripOld = SelectObject(strip, stripBitmap);
            ReleaseDC(window, screen);
            Check(GdipCreateFromHDC(still, out IntPtr graphics), "surface");
            try
            {
                GdipGraphicsClear(graphics, 0xFF090613);
                GdipSetInterpolationMode(graphics, 7);
                GdipSetPixelOffsetMode(graphics, 4);
                Picture(graphics, background, (iw, ih) => LoadingScreenRules.Cover(w, h, iw, ih));
                // The bottom goes dark under the line and the bar.
                Shade(graphics, h * 0.73f, h * 0.86f, 0x00090613, 0xB3090613);
                Shade(graphics, h * 0.86f, h * 0.94f, 0xB3090613, 0xFF090613);
                Shade(graphics, h * 0.94f, h, 0xFF090613, 0xFF090613);
                Picture(graphics, logo, (iw, ih) => LoadingScreenRules.Logo(w, h, iw, ih));
            }
            finally { GdipDeleteGraphics(graphics); }
            int style = 0;
            if (PluginText.IsChinese(locale))
            {
                // GDI+ does not reliably substitute a missing CJK face in a layered window. Use a face Windows already has,
                // without bundling a font in the repository; the Latin faces remain the fallback for every other language.
                foreach (string name in new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei" })
                {
                    if (GdipCreateFontFamilyFromName(name, IntPtr.Zero, out family) == 0) break;
                    family = IntPtr.Zero;
                }
            }
            if (family == IntPtr.Zero && GdipCreateFontFamilyFromName("Segoe UI Semibold", IntPtr.Zero, out family) != 0)
            {
                style = 1;
                if (GdipCreateFontFamilyFromName("Segoe UI", IntPtr.Zero, out family) != 0) Check(GdipGetGenericFontFamilySansSerif(out family), "font");
            }
            Check(GdipCreateFont(family, (float)LoadingScreenRules.TextSize(w, h), style, 2, out font), "font size");
            GdipCreateStringFormat(0x1000, 0, out format);   // one line
            GdipSetStringFormatAlign(format, 1);
            GdipSetStringFormatLineAlign(format, 1);
            return true;
        }

        private static void Picture(IntPtr graphics, string path, Func<int, int, LoadingScreenRules.Box> place)
        {
            Check(GdipLoadImageFromFile(path, out IntPtr image), System.IO.Path.GetFileName(path));
            try
            {
                GdipGetImageWidth(image, out uint w);
                GdipGetImageHeight(image, out uint h);
                LoadingScreenRules.Box at = place((int)w, (int)h);
                Check(GdipDrawImageRectI(graphics, image, at.X, at.Y, at.Width, at.Height), System.IO.Path.GetFileName(path));
            }
            finally { GdipDisposeImage(image); }
        }

        private void Shade(IntPtr graphics, float top, float bottom, uint from, uint to)
        {
            // Whole rows, and the brush a little taller than what it fills: no seam between one shade and the next.
            top = (float)Math.Floor(top); bottom = (float)Math.Floor(bottom);
            var area = new RectF { X = 0, Y = top - 1, Width = width, Height = bottom - top + 2 };
            if (GdipCreateLineBrushFromRect(ref area, from, to, 1, 0, out IntPtr brush) != 0) return;
            GdipFillRectangle(graphics, brush, 0, top, width, bottom - top);
            GdipDeleteBrush(brush);
        }

        internal void Draw(IntPtr window, double progress, string line, double alpha, bool all)
        {
            BitBlt(strip, 0, 0, width, part.Height, still, 0, part.Y, 0xCC0020);
            if (GdipCreateFromHDC(strip, out IntPtr graphics) != 0) return;
            GdipSetSmoothingMode(graphics, 4);
            GdipSetPixelOffsetMode(graphics, 4);
            GdipSetTextRenderingHint(graphics, 4);
            LoadingScreenRules.Box text = LoadingScreenRules.Text(width, height), bar = LoadingScreenRules.Bar(width, height);
            Text(graphics, line, text, Math.Max(1, height / 720f), (uint)(alpha * 200) << 24);
            Text(graphics, line, text, 0, (uint)(alpha * 255) << 24 | 0xFFFFFF);
            Pill(graphics, bar.X, bar.Y - part.Y, bar.Width, bar.Height, 0x30FFFFFF, 0x30FFFFFF);
            Pill(graphics, bar.X, bar.Y - part.Y, (float)Math.Max(bar.Height, bar.Width * progress), bar.Height, 0xFF0C9C78, 0xFF45EB9C);
            GdipDeleteGraphics(graphics);
            IntPtr screen = GetDC(window);
            if (all) BitBlt(screen, 0, 0, width, height, still, 0, 0, 0xCC0020);
            BitBlt(screen, 0, part.Y, width, part.Height, strip, 0, 0, 0xCC0020);
            ReleaseDC(window, screen);
        }

        private void Text(IntPtr graphics, string line, LoadingScreenRules.Box box, float drop, uint colour)
        {
            GdipCreateSolidFill(colour, out IntPtr brush);
            var area = new RectF { X = box.X, Y = box.Y - part.Y + drop, Width = box.Width, Height = box.Height };
            GdipDrawString(graphics, line, line.Length, font, ref area, format, brush);
            GdipDeleteBrush(brush);
        }

        private static void Pill(IntPtr graphics, float x, float y, float w, float h, uint from, uint to)
        {
            GdipCreatePath(0, out IntPtr path);
            GdipAddPathArc(path, x, y, h, h, 90, 180);
            GdipAddPathArc(path, x + w - h, y, h, h, 270, 180);
            GdipClosePathFigure(path);
            var area = new RectF { X = x - 1, Y = y, Width = w + 2, Height = h };
            if (GdipCreateLineBrushFromRect(ref area, from, to, 0, 0, out IntPtr brush) == 0) { GdipFillPath(graphics, brush, path); GdipDeleteBrush(brush); }
            GdipDeletePath(path);
        }

        internal void Dispose()
        {
            if (still != IntPtr.Zero) { SelectObject(still, stillOld); DeleteObject(stillBitmap); DeleteDC(still); still = IntPtr.Zero; }
            if (strip != IntPtr.Zero) { SelectObject(strip, stripOld); DeleteObject(stripBitmap); DeleteDC(strip); strip = IntPtr.Zero; }
            if (font != IntPtr.Zero) { GdipDeleteFont(font); font = IntPtr.Zero; }
            if (family != IntPtr.Zero) { GdipDeleteFontFamily(family); family = IntPtr.Zero; }
            if (format != IntPtr.Zero) { GdipDeleteStringFormat(format); format = IntPtr.Zero; }
            width = height = 0;
        }
    }

    private delegate IntPtr WndProc(IntPtr window, uint message, IntPtr w, IntPtr l);
    private delegate bool EnumWindow(IntPtr window, IntPtr state);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct RectF { public float X, Y, Width, Height; }
    [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr Window; public uint Id; public IntPtr W, L; public uint Time; public Point At; public uint Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct GdiplusStartupInput { public uint Version; public IntPtr Debug; public int NoThread, NoCodecs; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass { public uint Size, Style; public IntPtr Procedure; public int ClassExtra, WindowExtra; public IntPtr Instance, Icon, Cursor, Background; public string Menu, Name; public IntPtr SmallIcon; }

    [DllImport("kernel32")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
    [DllImport("user32")] private static extern bool EnumThreadWindows(uint thread, EnumWindow each, IntPtr state);
    [DllImport("user32")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32")] private static extern IntPtr GetWindow(IntPtr window, uint which);
    [DllImport("user32")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] private static extern bool ShowWindow(IntPtr window, int how);
    [DllImport("user32")] private static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32")] private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassExW(ref WindowClass type);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(uint extended, string type, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr module, IntPtr state);
    [DllImport("user32")] private static extern IntPtr DefWindowProcW(IntPtr window, uint message, IntPtr w, IntPtr l);
    [DllImport("user32")] private static extern bool PeekMessageW(out Message message, IntPtr window, uint first, uint last, uint remove);
    [DllImport("user32")] private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32")] private static extern IntPtr DispatchMessageW(ref Message message);
    [DllImport("user32")] private static extern IntPtr LoadCursorW(IntPtr module, IntPtr name);
    [DllImport("user32")] private static extern IntPtr SetCursor(IntPtr cursor);
    [DllImport("user32")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32")] private static extern int ReleaseDC(IntPtr window, IntPtr context);
    [DllImport("gdi32")] private static extern IntPtr CreateCompatibleDC(IntPtr context);
    [DllImport("gdi32")] private static extern IntPtr CreateCompatibleBitmap(IntPtr context, int w, int h);
    [DllImport("gdi32")] private static extern IntPtr SelectObject(IntPtr context, IntPtr item);
    [DllImport("gdi32")] private static extern bool DeleteObject(IntPtr item);
    [DllImport("gdi32")] private static extern bool DeleteDC(IntPtr context);
    [DllImport("gdi32")] private static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fromX, int fromY, uint how);
    [DllImport("gdiplus")] private static extern int GdiplusStartup(out IntPtr token, ref GdiplusStartupInput input, IntPtr output);
    [DllImport("gdiplus")] private static extern void GdiplusShutdown(IntPtr token);
    [DllImport("gdiplus", CharSet = CharSet.Unicode)] private static extern int GdipLoadImageFromFile(string path, out IntPtr image);
    [DllImport("gdiplus")] private static extern int GdipDisposeImage(IntPtr image);
    [DllImport("gdiplus")] private static extern int GdipGetImageWidth(IntPtr image, out uint width);
    [DllImport("gdiplus")] private static extern int GdipGetImageHeight(IntPtr image, out uint height);
    [DllImport("gdiplus")] private static extern int GdipCreateFromHDC(IntPtr context, out IntPtr graphics);
    [DllImport("gdiplus")] private static extern int GdipDeleteGraphics(IntPtr graphics);
    [DllImport("gdiplus")] private static extern int GdipGraphicsClear(IntPtr graphics, uint colour);
    [DllImport("gdiplus")] private static extern int GdipSetInterpolationMode(IntPtr graphics, int mode);
    [DllImport("gdiplus")] private static extern int GdipSetPixelOffsetMode(IntPtr graphics, int mode);
    [DllImport("gdiplus")] private static extern int GdipSetSmoothingMode(IntPtr graphics, int mode);
    [DllImport("gdiplus")] private static extern int GdipSetTextRenderingHint(IntPtr graphics, int hint);
    [DllImport("gdiplus")] private static extern int GdipDrawImageRectI(IntPtr graphics, IntPtr image, int x, int y, int w, int h);
    [DllImport("gdiplus")] private static extern int GdipCreateLineBrushFromRect(ref RectF area, uint from, uint to, int mode, int wrap, out IntPtr brush);
    [DllImport("gdiplus")] private static extern int GdipCreateSolidFill(uint colour, out IntPtr brush);
    [DllImport("gdiplus")] private static extern int GdipDeleteBrush(IntPtr brush);
    [DllImport("gdiplus")] private static extern int GdipFillRectangle(IntPtr graphics, IntPtr brush, float x, float y, float w, float h);
    [DllImport("gdiplus")] private static extern int GdipCreatePath(int fill, out IntPtr path);
    [DllImport("gdiplus")] private static extern int GdipAddPathArc(IntPtr path, float x, float y, float w, float h, float start, float sweep);
    [DllImport("gdiplus")] private static extern int GdipClosePathFigure(IntPtr path);
    [DllImport("gdiplus")] private static extern int GdipFillPath(IntPtr graphics, IntPtr brush, IntPtr path);
    [DllImport("gdiplus")] private static extern int GdipDeletePath(IntPtr path);
    [DllImport("gdiplus", CharSet = CharSet.Unicode)] private static extern int GdipCreateFontFamilyFromName(string name, IntPtr fonts, out IntPtr family);
    [DllImport("gdiplus")] private static extern int GdipGetGenericFontFamilySansSerif(out IntPtr family);
    [DllImport("gdiplus")] private static extern int GdipDeleteFontFamily(IntPtr family);
    [DllImport("gdiplus")] private static extern int GdipCreateFont(IntPtr family, float size, int style, int unit, out IntPtr font);
    [DllImport("gdiplus")] private static extern int GdipDeleteFont(IntPtr font);
    [DllImport("gdiplus")] private static extern int GdipCreateStringFormat(int attributes, ushort language, out IntPtr format);
    [DllImport("gdiplus")] private static extern int GdipSetStringFormatAlign(IntPtr format, int align);
    [DllImport("gdiplus")] private static extern int GdipSetStringFormatLineAlign(IntPtr format, int align);
    [DllImport("gdiplus")] private static extern int GdipDeleteStringFormat(IntPtr format);
    [DllImport("gdiplus", CharSet = CharSet.Unicode)] private static extern int GdipDrawString(IntPtr graphics, string text, int length, IntPtr font, ref RectF area, IntPtr format, IntPtr brush);
}
