using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CatCursor
{
    public enum CursorDisplayMode
    {
        SubtleDot = 0,
        Hidden = 1,
        KeepNative = 2
    }

    public static class Win32Native
    {
        // Window styles
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int ULW_ALPHA = 0x02;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        // Hooks
        public const int WH_MOUSE_LL = 14;
        public const int WH_KEYBOARD_LL = 13;

        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_RBUTTONDOWN = 0x0204;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MBUTTONDOWN = 0x0207;
        public const int WM_MBUTTONUP = 0x0208;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int WM_MOUSEHWHEEL = 0x020E;

        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public const int WM_HOTKEY = 0x0312;
        public const int WM_NCHITTEST = 0x0084;
        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int HTCAPTION = 2;
        public const int WM_APP_FRAME = 0x8001;

        public const int VK_LBUTTON = 0x01;
        public const int VK_VOLUME_MUTE = 0xAD;
        public const int VK_VOLUME_DOWN = 0xAE;
        public const int VK_VOLUME_UP = 0xAF;

        // DWM rounded corners on Windows 11
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWCP_ROUND = 2;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_NOREPEAT = 0x4000;

        // System cursor IDs
        public const uint OCR_NORMAL = 32512;
        public const uint OCR_IBEAM = 32513;
        public const uint OCR_WAIT = 32514;
        public const uint OCR_APPSTARTING = 32650;
        public const uint OCR_HAND = 32649;

        public const int IDC_WAIT = 32514;
        public const int IDC_APPSTARTING = 32650;
        public const uint SPI_SETCURSORS = 0x0057;
        public const int CURSOR_SHOWING = 0x00000001;

        public delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
            public POINT(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int cx;
            public int cy;
            public SIZE(int w, int h) { cx = w; cy = h; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CURSORINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hCursor;
            public POINT ptScreenPos;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct ICONINFO
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetCursorInfo(ref CURSORINFO pci);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetSystemCursor(IntPtr hcur, uint id);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr CopyIcon(IntPtr hIcon);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr CreateIconIndirect(ref ICONINFO piconinfo);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr CreateCursor(IntPtr hInst, int xHotSpot, int yHotSpot, int nWidth, int nHeight, byte[] pvANDPlane, byte[] pvXORPlane);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr CreateBitmap(int nWidth, int nHeight, uint cPlanes, uint cBitsPerPel, byte[] lpvBits);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool UpdateLayeredWindow(
            IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint uPeriod);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static bool IsLeftMousePhysicallyDown()
        {
            return (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
        }

        public static void TryEnableRoundedCorners(IntPtr hwnd)
        {
            try
            {
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
            catch { }
        }

        public static void EnablePerMonitorDpiAwareness()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = (HANDLE)-4
                if (!SetProcessDpiAwarenessContext(new IntPtr(-4)))
                {
                    SetProcessDPIAware();
                }
            }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }
        }

        public static bool IsSystemCursorBusy()
        {
            CURSORINFO ci = new CURSORINFO();
            ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
            if (!GetCursorInfo(ref ci)) return false;
            if ((ci.flags & CURSOR_SHOWING) == 0) return false;
            IntPtr hWait = LoadCursor(IntPtr.Zero, new IntPtr(IDC_WAIT));
            IntPtr hAppStart = LoadCursor(IntPtr.Zero, new IntPtr(IDC_APPSTARTING));
            return (ci.hCursor == hWait || ci.hCursor == hAppStart) && ci.hCursor != IntPtr.Zero;
        }

        public static void UpdateLayeredBitmap(IntPtr hwnd, Bitmap premultipliedBitmap, int screenX, int screenY)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = premultipliedBitmap.GetHbitmap(Color.FromArgb(0));
                oldBitmap = SelectObject(memDc, hBitmap);

                SIZE size = new SIZE(premultipliedBitmap.Width, premultipliedBitmap.Height);
                POINT pointSource = new POINT(0, 0);
                POINT topPos = new POINT(screenX, screenY);
                BLENDFUNCTION blend = new BLENDFUNCTION
                {
                    BlendOp = AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = AC_SRC_ALPHA
                };

                UpdateLayeredWindow(hwnd, screenDc, ref topPos, ref size, memDc, ref pointSource, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
                if (hBitmap != IntPtr.Zero)
                {
                    SelectObject(memDc, oldBitmap);
                    DeleteObject(hBitmap);
                }
                DeleteDC(memDc);
            }
        }
    }

    public sealed class GlobalInputHook : IDisposable
    {
        private IntPtr _mouseHook = IntPtr.Zero;
        private IntPtr _keyHook = IntPtr.Zero;
        private Win32Native.LowLevelHookProc _mouseProc;
        private Win32Native.LowLevelHookProc _keyProc;

        public event Action<int, int> LeftDown;
        public event Action<int, int> LeftUp;
        public event Action<int, int> RightDown;
        public event Action<int, int> MiddleDown;
        public event Action<int> MouseWheel;
        public event Action<int> VolumeKeyPressed; // +1 = up, -1 = down, 0 = mute
        public event Action<uint> KeyDown;
        public event Action<uint> KeyUp;

        public void Install()
        {
            if (_mouseHook != IntPtr.Zero) return;
            _mouseProc = MouseCallback;
            _keyProc = KeyCallback;

            IntPtr hMod = Win32Native.GetModuleHandle(null);
            _mouseHook = Win32Native.SetWindowsHookEx(Win32Native.WH_MOUSE_LL, _mouseProc, hMod, 0);
            _keyHook = Win32Native.SetWindowsHookEx(Win32Native.WH_KEYBOARD_LL, _keyProc, hMod, 0);
        }

        private IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                Win32Native.MSLLHOOKSTRUCT info = (Win32Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32Native.MSLLHOOKSTRUCT));
                switch (msg)
                {
                    case Win32Native.WM_LBUTTONDOWN:
                        if (LeftDown != null) LeftDown(info.pt.X, info.pt.Y);
                        break;
                    case Win32Native.WM_LBUTTONUP:
                        if (LeftUp != null) LeftUp(info.pt.X, info.pt.Y);
                        break;
                    case Win32Native.WM_RBUTTONDOWN:
                        if (RightDown != null) RightDown(info.pt.X, info.pt.Y);
                        break;
                    case Win32Native.WM_MBUTTONDOWN:
                        if (MiddleDown != null) MiddleDown(info.pt.X, info.pt.Y);
                        break;
                    case Win32Native.WM_MOUSEWHEEL:
                    case Win32Native.WM_MOUSEHWHEEL:
                        short delta = (short)((info.mouseData >> 16) & 0xFFFF);
                        if (MouseWheel != null) MouseWheel(delta);
                        break;
                }
            }
            return Win32Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private IntPtr KeyCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                Win32Native.KBDLLHOOKSTRUCT info = (Win32Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32Native.KBDLLHOOKSTRUCT));
                if (msg == Win32Native.WM_KEYDOWN || msg == Win32Native.WM_SYSKEYDOWN)
                {
                    if (info.vkCode == Win32Native.VK_VOLUME_UP)
                    {
                        if (VolumeKeyPressed != null) VolumeKeyPressed(1);
                    }
                    else if (info.vkCode == Win32Native.VK_VOLUME_DOWN)
                    {
                        if (VolumeKeyPressed != null) VolumeKeyPressed(-1);
                    }
                    else if (info.vkCode == Win32Native.VK_VOLUME_MUTE)
                    {
                        if (VolumeKeyPressed != null) VolumeKeyPressed(0);
                    }
                    else
                    {
                        if (KeyDown != null) KeyDown(info.vkCode);
                    }
                }
                else if (msg == Win32Native.WM_KEYUP || msg == Win32Native.WM_SYSKEYUP)
                {
                    if (KeyUp != null) KeyUp(info.vkCode);
                }
            }
            return Win32Native.CallNextHookEx(_keyHook, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                Win32Native.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
            if (_keyHook != IntPtr.Zero)
            {
                Win32Native.UnhookWindowsHookEx(_keyHook);
                _keyHook = IntPtr.Zero;
            }
        }
    }

    // Safely manages Windows system cursor swapping with crash-proof watchdog restoration
    public sealed class SystemCursorManager : IDisposable
    {
        private bool _modified;
        private CursorDisplayMode _activeMode = CursorDisplayMode.KeepNative;
        private Process _watchdogProcess;

        public CursorDisplayMode ActiveMode { get { return _activeMode; } }

        public void Apply(CursorDisplayMode mode, bool paused)
        {
            CursorDisplayMode effective = paused ? CursorDisplayMode.KeepNative : mode;
            if (effective == _activeMode && (effective == CursorDisplayMode.KeepNative ? !_modified : _modified))
            {
                return;
            }

            if (effective == CursorDisplayMode.KeepNative)
            {
                Restore();
                _activeMode = CursorDisplayMode.KeepNative;
                return;
            }

            EnsureWatchdogRunning();

            // Replace main pointer cursors with subtle dot or transparent cursor
            // (Keep OCR_WAIT / OCR_APPSTARTING untouched so system busy spinner detection stays 100% accurate!)
            IntPtr curNormal = effective == CursorDisplayMode.SubtleDot ? CreateSubtleDotCursor(false) : CreateTransparentCursor();
            IntPtr curHand = effective == CursorDisplayMode.SubtleDot ? CreateSubtleDotCursor(true) : CreateTransparentCursor();

            if (curNormal != IntPtr.Zero)
            {
                Win32Native.SetSystemCursor(curNormal, Win32Native.OCR_NORMAL);
            }
            if (curHand != IntPtr.Zero)
            {
                Win32Native.SetSystemCursor(curHand, Win32Native.OCR_HAND);
            }

            _modified = true;
            _activeMode = effective;
        }

        public void Restore()
        {
            if (_modified)
            {
                Win32Native.SystemParametersInfo(Win32Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                _modified = false;
            }
            _activeMode = CursorDisplayMode.KeepNative;
        }

        private void EnsureWatchdogRunning()
        {
            try
            {
                if (_watchdogProcess != null && !_watchdogProcess.HasExited) return;
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                int pid = Process.GetCurrentProcess().Id;
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "--watchdog " + pid,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                _watchdogProcess = Process.Start(psi);
            }
            catch
            {
                // Ignore if watchdog cannot spawn
            }
        }

        public static void RunWatchdogLoop(int parentPid)
        {
            try
            {
                Process parent = Process.GetProcessById(parentPid);
                parent.WaitForExit();
            }
            catch
            {
                // Parent already exited
            }
            // Guarantee system cursors are always restored even after SIGKILL / Task Manager termination
            Win32Native.SystemParametersInfo(Win32Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
        }

        private static IntPtr CreateSubtleDotCursor(bool amberRing)
        {
            const int size = 32;
            const int hot = 16;
            using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    CatRenderer.ConfigureGraphics(g);
                    g.Clear(Color.Transparent);

                    // Subtle crisp precision dot matching catcursor.space (#dot)
                    using (SolidBrush halo = new SolidBrush(Color.FromArgb(230, 246, 246, 243)))
                    {
                        g.FillEllipse(halo, hot - 5.5f, hot - 5.5f, 11f, 11f);
                    }
                    Color coreColor = amberRing ? Color.FromArgb(233, 181, 58) : Color.FromArgb(22, 22, 22);
                    using (SolidBrush core = new SolidBrush(coreColor))
                    {
                        g.FillEllipse(core, hot - 3.6f, hot - 3.6f, 7.2f, 7.2f);
                    }
                    if (amberRing)
                    {
                        using (SolidBrush center = new SolidBrush(Color.FromArgb(22, 22, 22)))
                        {
                            g.FillEllipse(center, hot - 1.6f, hot - 1.6f, 3.2f, 3.2f);
                        }
                    }
                }
                return CreateCursorFromBitmap(bmp, hot, hot);
            }
        }

        private static IntPtr CreateTransparentCursor()
        {
            // Guaranteed 100% invisible cursor on all Windows versions:
            // AND plane = all 0xFF (preserve screen pixels), XOR plane = all 0x00 (draw nothing)
            byte[] andMask = new byte[128]; // 32x32 / 8 = 128 bytes
            byte[] xorMask = new byte[128];
            for (int i = 0; i < andMask.Length; i++)
            {
                andMask[i] = 0xFF;
                xorMask[i] = 0x00;
            }
            IntPtr hInst = Win32Native.GetModuleHandle(null);
            return Win32Native.CreateCursor(hInst, 16, 16, 32, 32, andMask, xorMask);
        }

        private static IntPtr CreateCursorFromBitmap(Bitmap bmp, int hotX, int hotY)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            int stride = ((w + 15) / 16) * 2; // 1bpp WORD-aligned scanline
            byte[] andMask = new byte[stride * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = bmp.GetPixel(x, y);
                    // Bit = 1 where transparent (alpha < 12), 0 where opaque
                    if (c.A < 12)
                    {
                        andMask[y * stride + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                    }
                }
            }

            IntPtr hColor = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr hMask = Win32Native.CreateBitmap(w, h, 1, 1, andMask);
            try
            {
                Win32Native.ICONINFO info = new Win32Native.ICONINFO
                {
                    fIcon = false,
                    xHotspot = hotX,
                    yHotspot = hotY,
                    hbmColor = hColor,
                    hbmMask = hMask
                };
                return Win32Native.CreateIconIndirect(ref info);
            }
            finally
            {
                if (hColor != IntPtr.Zero) Win32Native.DeleteObject(hColor);
                if (hMask != IntPtr.Zero) Win32Native.DeleteObject(hMask);
            }
        }

        public void Dispose()
        {
            Restore();
            try
            {
                if (_watchdogProcess != null && !_watchdogProcess.HasExited)
                {
                    _watchdogProcess.Kill();
                }
            }
            catch { }
        }
    }

    public static class StartupRegistryHelper
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "CatCursorWindows";

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(ValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch { return false; }
        }

        public static void SetAutoStart(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = Process.GetCurrentProcess().MainModule.FileName;
                        key.SetValue(ValueName, "\"" + exePath + "\" --minimized");
                    }
                    else
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
            }
            catch { }
        }
    }
}
