using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace FastStart
{
    /// <summary>What the panel shows at one moment. Nothing is drawn while <see cref="Visible"/> is false.</summary>
    internal struct PanelContent
    {
        public bool Visible;
        /// <summary>0 to 1, or below 0 when it isn't known.</summary>
        public float Progress;
        public string Title, Left, Right;
    }

    /// <summary>
    /// A black strip along the bottom of the game's window, laid out like NOWT's mission loading screen. It is a
    /// Windows window of its own, drawn by its own thread: while mods load, the game is busy inside a single frame
    /// and can't draw anything itself. The strip also covers the loading line under the logo, which stands still
    /// then. The window never takes the focus,
    /// clicks go through it, and it hides while another program is in front. It isn't a child of the game's
    /// window on purpose: Windows would then make each of the two wait for the other.
    /// </summary>
    internal static class LoadingPanel
    {
        private const string GameWindowClass = "UnityWndClass";
        private const int StepMs = 100;

        // NOWT's colours, as 0xBBGGRR.
        private const uint Black = 0, White = 0xFFFFFF, Line = 0x423D3A, Body = 0xBDB8B4;
        internal const uint Gold = 0x4EC1F2;

        // NOWT's measures, on a screen 1080 high.
        private const int ScreenHeight = 1080, StripHeight = 160, Side = 80;
        internal const string TitleFont = "Michroma", TextFont = "Saira SemiCondensed Medium";

        /// <summary>
        /// Windows replaces a window that hasn't answered for five seconds with a greyed copy as soon as it is
        /// clicked. This turns that off for the game, which is only busy.
        /// </summary>
        public static void KeepWindowNormal() => DisableProcessWindowsGhosting();

        /// <summary>Shows what <paramref name="content"/> returns, asked ten times a second, until it returns null.</summary>
        public static void Start(Func<PanelContent?> content, Action<Exception> failed)
        {
            new Thread(() =>
            {
                try { Run(content); }
                catch (Exception e) { failed(e); }
            }) { IsBackground = true, Name = "Fast Start loading panel" }.Start();
        }

        private static void Run(Func<PanelContent?> content)
        {
            LoadFonts();
            IntPtr instance = GetModuleHandleW(null);
            var kind = new WindowClass
            {
                Size = Marshal.SizeOf<WindowClass>(),
                // Windows' own default procedure: no managed code is ever called back.
                Procedure = GetProcAddress(GetModuleHandleW("user32.dll"), "DefWindowProcW"),
                Instance = instance,
                Name = "FastStartLoadingPanel",
            };
            if (RegisterClassExW(ref kind) == 0) throw new InvalidOperationException($"no window class, error {Marshal.GetLastWin32Error()}");
            const uint layered = 0x80000, transparent = 0x20, topmost = 0x8, noActivate = 0x8000000, toolWindow = 0x80, popup = 0x80000000;
            IntPtr window = CreateWindowExW(layered | transparent | topmost | noActivate | toolWindow, kind.Name, "Loading mods", popup,
                0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
            if (window == IntPtr.Zero) throw new InvalidOperationException($"no window, error {Marshal.GetLastWin32Error()}");
            SetLayeredWindowAttributes(window, 0, 255, 2);
            try
            {
                bool shown = false;
                while (content() is PanelContent now)
                {
                    while (PeekMessageW(out Message message, IntPtr.Zero, 0, 0, 1)) DispatchMessageW(ref message);
                    Rect place = default;
                    bool show = now.Visible && FindPlace(out place);
                    if (show)
                    {
                        const uint noActivateNoOrder = 0x10 | 0x200;
                        SetWindowPos(window, new IntPtr(-1), place.Left, place.Top, place.Width, place.Height, noActivateNoOrder);
                        Draw(window, place.Width, place.Height, now);
                    }
                    if (show != shown) ShowWindow(window, show ? 8 : 0);
                    shown = show;
                    Thread.Sleep(StepMs);
                }
            }
            finally
            {
                DestroyWindow(window);
                UnregisterClassW(kind.Name, instance);
            }
        }

        /// <summary>The strip's place on the screen, or false when the game's window isn't there or isn't in front.</summary>
        private static bool FindPlace(out Rect place)
        {
            place = default;
            uint own = GetCurrentProcessId();
            GetWindowThreadProcessId(GetForegroundWindow(), out uint front);
            if (front != own) return false;
            IntPtr game = IntPtr.Zero;
            do
            {
                game = FindWindowExW(IntPtr.Zero, game, GameWindowClass, null);
                if (game == IntPtr.Zero) return false;
                GetWindowThreadProcessId(game, out front);
            }
            while (front != own);
            var corner = new Point();
            if (!IsWindowVisible(game) || !GetClientRect(game, out Rect area) || !ClientToScreen(game, ref corner) || area.Height < 200) return false;
            place.Left = corner.X;
            place.Right = corner.X + area.Width;
            place.Bottom = corner.Y + area.Height;
            place.Top = place.Bottom - HeightFor(area.Height);
            return true;
        }

        private static void Draw(IntPtr window, int width, int height, PanelContent content)
        {
            IntPtr screen = GetDC(window), canvas = CreateCompatibleDC(screen), picture = CreateCompatibleBitmap(screen, width, height);
            IntPtr before = SelectObject(canvas, picture);
            try
            {
                Paint(canvas, width, height, content);
                BitBlt(screen, 0, 0, width, height, canvas, 0, 0, 0xCC0020);
            }
            finally
            {
                SelectObject(canvas, before);
                DeleteObject(picture);
                DeleteDC(canvas);
                ReleaseDC(window, screen);
            }
        }

        /// <summary>How high the strip is in a window of this height.</summary>
        internal static int HeightFor(int windowHeight) => windowHeight * StripHeight / ScreenHeight;

        /// <summary>Draws the strip itself.</summary>
        internal static void Paint(IntPtr canvas, int width, int height, PanelContent content)
        {
            int At(int measure) => Math.Max(1, measure * height / StripHeight);
            int left = At(Side), right = width - At(Side), split = width * 2 / 3;
            Box(canvas, 0, 0, width, height, Black);
            Box(canvas, 0, 0, width, At(2), Line);
            if (content.Progress > 0) Box(canvas, 0, 0, (int)(width * Math.Min(1, content.Progress)), At(6), Gold);

            SetBkMode(canvas, 1);
            Write(canvas, content.Title, left, At(24), split, At(64), At(24), TitleFont, White, 0);
            Write(canvas, content.Left, left, At(64), split, At(94), At(20), TextFont, Gold, 0);
            if (content.Progress >= 0) Write(canvas, (int)(content.Progress * 100) + "%", split, At(24), right, At(64), At(24), TitleFont, White, 2);
            Write(canvas, content.Right, split, At(64), right, At(94), At(20), TextFont, Body, 2);
        }

        /// <summary>Lets this process use the two fonts inside this DLL. Without them Windows picks others.</summary>
        internal static void LoadFonts()
        {
            Assembly own = typeof(LoadingPanel).Assembly;
            foreach (string name in own.GetManifestResourceNames())
            {
                if (!name.EndsWith(".ttf")) continue;
                using Stream file = own.GetManifestResourceStream(name);
                var font = new byte[file.Length];
                for (int read = 0; read < font.Length;) read += file.Read(font, read, font.Length - read);
                AddFontMemResourceEx(font, font.Length, IntPtr.Zero, out _);
            }
        }

        private static void Box(IntPtr canvas, int left, int top, int right, int bottom, uint color)
        {
            IntPtr brush = CreateSolidBrush(color);
            var box = new Rect { Left = left, Top = top, Right = right, Bottom = bottom };
            FillRect(canvas, ref box, brush);
            DeleteObject(brush);
        }

        private static void Write(IntPtr canvas, string text, int left, int top, int right, int bottom, int size, string face, uint color, uint align)
        {
            if (string.IsNullOrEmpty(text)) return;
            const uint middle = 0x4, singleLine = 0x20, noPrefix = 0x800, dots = 0x8000;
            IntPtr font = CreateFontW(-size, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 4, 0, face), before = SelectObject(canvas, font);
            SetTextColor(canvas, color);
            SetTextCharacterExtra(canvas, face == TitleFont ? size * 12 / 100 : 0);
            var box = new Rect { Left = left, Top = top, Right = right, Bottom = bottom };
            DrawTextW(canvas, text, text.Length, ref box, align | middle | singleLine | noPrefix | dots);
            SelectObject(canvas, before);
            DeleteObject(font);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left, Top, Right, Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public IntPtr Window;
            public uint Id;
            public IntPtr WParam, LParam;
            public uint Time;
            public Point At;
            public uint Private;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WindowClass
        {
            public int Size;
            public uint Style;
            public IntPtr Procedure;
            public int ClassExtra, WindowExtra;
            public IntPtr Instance, Icon, Cursor, Background;
            public string Menu, Name;
            public IntPtr SmallIcon;
        }

        [DllImport("user32.dll")] private static extern void DisableProcessWindowsGhosting();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassExW(ref WindowClass kind);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool UnregisterClassW(string name, IntPtr instance);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(uint extended, string kind, string title, uint style, int x, int y, int width, int height,
            IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool PeekMessageW(out Message message, IntPtr window, uint first, uint last, uint remove);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref Message message);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect area);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr canvas);
        [DllImport("user32.dll")] private static extern int FillRect(IntPtr canvas, ref Rect box, IntPtr brush);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int DrawTextW(IntPtr canvas, string text, int length, ref Rect box, uint format);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr canvas);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr canvas, int width, int height);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr canvas, IntPtr thing);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr canvas);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(uint color);
        [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr canvas, int mode);
        [DllImport("gdi32.dll")] private static extern int SetTextCharacterExtra(IntPtr canvas, int extra);
        [DllImport("gdi32.dll")] private static extern IntPtr AddFontMemResourceEx(byte[] font, int size, IntPtr reserved, out uint count);
        [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr canvas, uint color);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline,
            uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitch, string face);
        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int fromX, int fromY, uint how);
    }
}
