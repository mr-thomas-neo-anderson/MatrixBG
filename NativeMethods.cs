// Copyright (c) 2026 Thomas (NEO) Anderson. All rights reserved.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using HandleSet = System.Collections.Generic.HashSet<System.IntPtr>;
using RectList = System.Collections.Generic.List<System.Drawing.Rectangle>;

public static class NativeMethods
{
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int x;
        public int y;
        public POINT(int x, int y) { this.x = x; this.y = y; }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE
    {
        public int cx;
        public int cy;
        public SIZE(int cx, int cy) { this.cx = cx; this.cy = cy; }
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
    public struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct UPDATELAYEREDWINDOWINFO
    {
        public int cbSize;
        public IntPtr hdcDst;
        public IntPtr pptDst;
        public IntPtr psize;
        public IntPtr hdcSrc;
        public IntPtr pptSrc;
        public int crKey;
        public IntPtr pblend;
        public uint dwFlags;
        public IntPtr prcDirty;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPOS
    {
        public IntPtr hwnd;
        public IntPtr hwndInsertAfter;
        public int x;
        public int y;
        public int cx;
        public int cy;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MARGINS
    {
        public int cxLeftWidth;
        public int cxRightWidth;
        public int cyTopHeight;
        public int cyBottomHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeMessage
    {
        public IntPtr handle;
        public uint msg;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT p;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
    }

    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    public const int WS_EX_NOACTIVATE = 0x08000000;

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;

    public const uint WM_PAINT = 0x000F;
    public const uint WM_CLOSE = 0x0010;
    public const uint WM_ERASEBKGND = 0x0014;
    public const uint WM_WINDOWPOSCHANGING = 0x0046;
    public const uint WM_NCHITTEST = 0x0084;
    public const uint WM_NCPAINT = 0x0085;
    public const uint WM_SYSCOMMAND = 0x0112;

    public const int SC_MINIMIZE = 0xF020;
    public const int SC_MAXIMIZE = 0xF030;
    public const int SC_CLOSE = 0xF060;
    public const int SC_RESTORE = 0xF120;

    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    public const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;

    public const uint SRCCOPY = 0x00CC0020;
    public const uint BLACKNESS = 0x00000042;
    public const uint ULW_ALPHA = 0x00000002;
    public const byte AC_SRC_OVER = 0x00;
    public const byte AC_SRC_ALPHA = 0x01;
    public const int DWMWA_CLOAKED = 14;

    public static readonly IntPtr HWND_TOP = new IntPtr(0);
    public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
    public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    [DllImport("winmm.dll")]
    public static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    public static extern uint timeEndPeriod(uint uPeriod);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessInformation(IntPtr hProcess, int ProcessInformationClass, ref PROCESS_POWER_THROTTLING_STATE ProcessInformation, int ProcessInformationSize);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

    [DllImport("user32.dll")]
    public static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("dwmapi.dll")]
    public static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    public static extern bool ValidateRect(IntPtr hWnd, IntPtr lpRect);

    [DllImport("user32.dll")]
    public static extern bool PeekMessage(out NativeMessage lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect);

    [DllImport("user32.dll")]
    public static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    static extern IntPtr SetWindowLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    public static int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong)
    {
return SetWindowLongPtr(hWnd, nIndex, new IntPtr(dwNewLong)).ToInt32();
}
public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
{
return (IntPtr.Size == 8) ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : SetWindowLong32(hWnd, nIndex, dwNewLong);
}
[DllImport("user32.dll", SetLastError = true)]
public static extern bool UpdateLayeredWindowIndirect(IntPtr hwnd, ref UPDATELAYEREDWINDOWINFO pULWInfo);
[DllImport("user32.dll", SetLastError = true)]
public static extern IntPtr GetDC(IntPtr hWnd);
[DllImport("user32.dll")]
public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
[DllImport("gdi32.dll", SetLastError = true)]
public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
[DllImport("gdi32.dll", SetLastError = true)]
public static extern bool DeleteDC(IntPtr hdc);
[DllImport("gdi32.dll", SetLastError = true)]
public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
[DllImport("gdi32.dll", SetLastError = true)]
public static extern bool DeleteObject(IntPtr hObject);
[DllImport("gdi32.dll", SetLastError = true)]
public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint pila, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);
[DllImport("gdi32.dll")]
public static extern bool PatBlt(IntPtr hdc, int nXLeft, int nYLeft, int nWidth, int nHeight, uint dwRop);
[DllImport("user32.dll", CharSet = CharSet.Auto)]
public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
[DllImport("user32.dll", SetLastError = true)]
public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern bool CloseHandle(IntPtr hObject);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint flAllocationType, uint flProtect);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern bool VirtualFreeEx(IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint dwFreeType);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, [Out] RECT[] lpBuffer, UIntPtr nSize, out UIntPtr lpNumberOfBytesRead);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, [In] RECT[] lpBuffer, UIntPtr nSize, out UIntPtr lpNumberOfBytesWritten);
[DllImport("user32.dll")]
public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);
public static void DisablePowerThrottling()
{
try
{
PROCESS_POWER_THROTTLING_STATE state = new PROCESS_POWER_THROTTLING_STATE
{
Version = 1,
ControlMask = 1,
StateMask = 0
};
SetProcessInformation(Process.GetCurrentProcess().Handle, 4, ref state, Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE)));
}
catch { }
}
public static bool HasPendingMessage()
{
NativeMessage msg;
return PeekMessage(out msg, IntPtr.Zero, 0, 0, 0);
}
public static IntPtr FindSettingsWindow()
{
IntPtr w = FindWindow(null, "Matrix Wallpaper — Настройки");
return (w != IntPtr.Zero) ? w : FindWindow(null, "Matrix Wallpaper — Settings");
}
public static int GetMonitorRefreshRate(string deviceName)
{
try
{
DEVMODE dm = new DEVMODE();
dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
if (EnumDisplaySettings(deviceName, -1, ref dm) && dm.dmDisplayFrequency > 1)
return dm.dmDisplayFrequency;
}
catch { }
return 60;
}
public static IntPtr GetDesktopAnchorWindow()
{
IntPtr progman = FindWindow("Progman", null);
if (progman != IntPtr.Zero && FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
return progman;
IntPtr defParent = IntPtr.Zero;
EnumWindows(delegate (IntPtr topHandle, IntPtr topParam)
{
if (FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
{
defParent = topHandle;
return false;
}
return true;
}, IntPtr.Zero);
return (defParent != IntPtr.Zero) ? defParent : progman;
}
public static IntPtr GetDesktopListView()
{
IntPtr progman = FindWindow("Progman", null);
IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
if (defView != IntPtr.Zero)
return FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
IntPtr worker = IntPtr.Zero;
while ((worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
{
defView = FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
if (defView != IntPtr.Zero)
return FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
}
return IntPtr.Zero;
}
public static RectList GetDesktopIconRects(IntPtr lv)
{
RectList result = new RectList();
if (lv == IntPtr.Zero) return result;
int count = (int)SendMessage(lv, 0x1004, IntPtr.Zero, IntPtr.Zero);
if (count <= 0 || count > 2000) return result;
uint pid;
GetWindowThreadProcessId(lv, out pid);
if (pid == 0) return result;
IntPtr hProc = OpenProcess(0x0438, false, pid);
if (hProc == IntPtr.Zero) return result;
IntPtr remoteMem = IntPtr.Zero;
try
{
int rectSize = Marshal.SizeOf(typeof(RECT));
uint totalBytes = (uint)(rectSize * count);
remoteMem = VirtualAllocEx(hProc, IntPtr.Zero, (UIntPtr)totalBytes, 0x1000 | 0x2000, 0x04);
if (remoteMem == IntPtr.Zero) return result;
POINT clientOrigin = new POINT(0, 0);
ClientToScreen(lv, ref clientOrigin);
RECT[] rects = new RECT[count];
UIntPtr written;
WriteProcessMemory(hProc, remoteMem, rects, (UIntPtr)totalBytes, out written);
for (int i = 0; i < count; i++)
{
IntPtr itemPtr = IntPtr.Add(remoteMem, i * rectSize);
SendMessage(lv, 0x100E, (IntPtr)i, itemPtr);
}
UIntPtr read;
if (ReadProcessMemory(hProc, remoteMem, rects, (UIntPtr)totalBytes, out read))
{
for (int i = 0; i < count; i++)
{
int w = rects[i].Right - rects[i].Left;
int h = rects[i].Bottom - rects[i].Top;
if (w > 0 && h > 0)
result.Add(new Rectangle(clientOrigin.x + rects[i].Left, clientOrigin.y + rects[i].Top, w, h));
}
}
}
catch { }
finally
{
if (remoteMem != IntPtr.Zero)
VirtualFreeEx(hProc, remoteMem, UIntPtr.Zero, 0x8000);
CloseHandle(hProc);
}
return result;
}
public static bool IsSystemShellWindow(IntPtr hWnd)
{
if (hWnd == IntPtr.Zero) return true;
StringBuilder sb = new StringBuilder(256);
GetClassName(hWnd, sb, sb.Capacity);
string cls = sb.ToString();
return cls == "Progman" ||
cls == "WorkerW" ||
cls == "Shell_TrayWnd" ||
cls == "Shell_SecondaryTrayWnd" ||
cls == "Windows.UI.Core.CoreWindow" ||
cls == "TopLevelWindowForOverflowXamlIsland" ||
cls == "NotifyIconOverflowWindow" ||
cls == "EdgeUiInputTopWndClass" ||
cls == "Shell_InputSwitchTopLevelWindow" ||
cls == "Windows.UI.Input.InputSite.WindowClass" ||
cls == "Xaml_WindowedPopupClass" ||
cls == "ControlCenterWindow" ||
cls == "TrayNotifyWnd" ||
cls == "TaskListThumbnailWnd" ||
cls == "ForegroundStaging" ||
cls == "DummyDWMListenerWindow";
}
public static bool IsWindowCloaked(IntPtr hWnd)
{
int cloaked = 0;
if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0)
return cloaked != 0;
return false;
}
static bool IsNormalAppWindowOnMonitor(IntPtr hWnd, HandleSet selfHandles, IntPtr settingsWnd, Rectangle monitorWorkingArea)
{
if (selfHandles != null && selfHandles.Contains(hWnd)) return false;
if (settingsWnd != IntPtr.Zero && hWnd == settingsWnd) return false;
if (!IsWindowVisible(hWnd) || IsIconic(hWnd)) return false;
if (IsWindowCloaked(hWnd)) return false;
int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
if ((exStyle & WS_EX_TOOLWINDOW) != 0) return false;
if ((exStyle & WS_EX_NOACTIVATE) != 0) return false;
if (GetWindowTextLength(hWnd) == 0) return false;
RECT rc;
if (!GetWindowRect(hWnd, out rc)) return false;
int w = rc.Right - rc.Left;
int h = rc.Bottom - rc.Top;
if (w <= 2 || h <= 2) return false;
if (IsSystemShellWindow(hWnd)) return false;
Rectangle winRect = new Rectangle(rc.Left, rc.Top, w, h);
Rectangle inter = Rectangle.Intersect(winRect, monitorWorkingArea);
return (inter.Width > 10 && inter.Height > 10);
}
public static IntPtr GetLowestVisibleNormalWindowOnMonitor(HandleSet selfHandles, IntPtr settingsWnd, Rectangle monitorWorkingArea)
{
IntPtr lowest = IntPtr.Zero;
EnumWindows(delegate (IntPtr hWnd, IntPtr lParam)
{
if (IsZoomed(hWnd) && IsNormalAppWindowOnMonitor(hWnd, selfHandles, settingsWnd, monitorWorkingArea))
lowest = hWnd;
return true;
}, IntPtr.Zero);
return lowest;
}
public static bool IsMonitorFullyCovered(HandleSet selfHandles, IntPtr settingsWnd, Rectangle monitorWorkingArea)
{
bool covered = false;
EnumWindows(delegate (IntPtr hWnd, IntPtr lParam)
{
if (IsZoomed(hWnd) && IsNormalAppWindowOnMonitor(hWnd, selfHandles, settingsWnd, monitorWorkingArea))
{
RECT rc;
if (GetWindowRect(hWnd, out rc))
{
if (rc.Left <= monitorWorkingArea.Left + 8 &&
rc.Top <= monitorWorkingArea.Top + 8 &&
rc.Right >= monitorWorkingArea.Right - 8 &&
rc.Bottom >= monitorWorkingArea.Bottom - 8)
{
covered = true;
return false;
}
}
}
return true;
}, IntPtr.Zero);
return covered;
}
public static void SendAllWallpapersToBottom()
{
uint myPid = (uint)Process.GetCurrentProcess().Id;
IntPtr settingsWnd = FindSettingsWindow();
EnumWindows(delegate (IntPtr hWnd, IntPtr lParam)
{
if (settingsWnd != IntPtr.Zero && hWnd == settingsWnd) return true;
uint pid;
GetWindowThreadProcessId(hWnd, out pid);
if (pid == myPid && IsWindowVisible(hWnd))
SetWindowPos(hWnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
return true;
}, IntPtr.Zero);
}
}