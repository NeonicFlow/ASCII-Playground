using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using ASCIIStudio.Core.Models;

namespace ASCIIStudio.UI.Views;

/// <summary>
/// Desktop wallpaper window placed directly behind desktop icons (SHELLDLL_DefView) and below the Windows taskbar.
/// </summary>
public partial class WallpaperHostWindow : Window
{
    private const uint WM_SPAWN_WORKER = 0x052C;
    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const uint WS_CHILD = 0x40000000;
    private const uint WS_POPUP = 0x80000000;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int SW_SHOWNOACTIVATE = 4;
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string? windowTitle);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    public bool AttachedToDesktop { get; private set; }

    public WallpaperHostWindow(Color backgroundColor, bool stretchToFill = true)
    {
        InitializeComponent();
        Background = new SolidColorBrush(backgroundColor);
        HostViewbox.Stretch = stretchToFill ? Stretch.Fill : Stretch.Uniform;

        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
    }

    public void UpdateFrame(AsciiDocument doc)
    {
        Viewer.Document = doc;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr hwnd = new WindowInteropHelper(this).Handle;

        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT);

        int physW = Math.Max(1, GetSystemMetrics(SM_CXSCREEN));
        int physH = Math.Max(1, GetSystemMetrics(SM_CYSCREEN));

        var (parentTarget, insertAfter) = FindDesktopHostTarget();
        if (parentTarget != IntPtr.Zero)
        {
            uint style = (uint)GetWindowLong(hwnd, GWL_STYLE);
            style = (style & ~WS_POPUP) | WS_CHILD;
            SetWindowLong(hwnd, GWL_STYLE, (int)style);
            SetParent(hwnd, parentTarget);
            ShowWindow(parentTarget, SW_SHOWNOACTIVATE);
            SetWindowPos(hwnd, insertAfter, 0, 0, physW, physH, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            AttachedToDesktop = true;
        }
        else
        {
            SetWindowPos(hwnd, new IntPtr(1), 0, 0, physW, physH, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
    }

    private static (IntPtr Parent, IntPtr InsertAfter) FindDesktopHostTarget()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
            return (IntPtr.Zero, IntPtr.Zero);

        SendMessageTimeout(progman, WM_SPAWN_WORKER, new IntPtr(0x0D), new IntPtr(0x01), 0, 1000, out _);
        SendMessageTimeout(progman, WM_SPAWN_WORKER, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);

        // Locate SHELLDLL_DefView owner (either Progman on Win11 24H2 or a WorkerW on Win10/11)
        IntPtr shellViewOwner = IntPtr.Zero;
        IntPtr shellView = IntPtr.Zero;
        EnumWindows((topHandle, _) =>
        {
            IntPtr sv = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (sv != IntPtr.Zero)
            {
                shellViewOwner = topHandle;
                shellView = sv;
                return false;
            }
            return true;
        }, IntPtr.Zero);

        // Case 1: Classic Win10/Win11 — sibling WorkerW created directly after the SHELLDLL_DefView owner
        if (shellViewOwner != IntPtr.Zero)
        {
            IntPtr siblingWorker = FindWindowEx(IntPtr.Zero, shellViewOwner, "WorkerW", null);
            if (siblingWorker != IntPtr.Zero)
                return (siblingWorker, IntPtr.Zero);
        }

        // Case 2: Win11 24H2 — SHELLDLL_DefView is inside Progman; placing directly behind SHELLDLL_DefView inside Progman
        // renders behind desktop icons AND above Progman's static wallpaper layer, while staying below the taskbar!
        if (shellView != IntPtr.Zero && shellViewOwner == progman)
            return (progman, shellView);

        return (IntPtr.Zero, IntPtr.Zero);
    }
}
