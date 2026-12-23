using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace TickDockUI;

// The shell owns the notification area. Keep its callback alive while both
// WinUI windows are hidden, and register again after Explorer restarts.
sealed class Tray : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct IconData
    {
        public int Size;
        public nint Window;
        public uint Id, Flags, Callback;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, Mask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Timeout;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
        public uint InfoFlags;
        public Guid Guid;
        public nint Balloon;
    }

    delegate nint Proc(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data);
    [DllImport("comctl32")] static extern bool SetWindowSubclass(nint h, Proc p, nuint id, nuint data);
    [DllImport("comctl32")] static extern bool RemoveWindowSubclass(nint h, Proc p, nuint id);
    [DllImport("comctl32")] static extern nint DefSubclassProc(nint h, uint msg, nint w, nint l);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(uint op, ref IconData icon);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32")] static extern bool GetCursorPos(out PointInt32 pos);
    [DllImport("user32")] static extern nint CreatePopupMenu();
    [DllImport("user32")] static extern bool DestroyMenu(nint menu);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool AppendMenu(nint menu, uint flags, nuint id, string text);
    [DllImport("user32")] static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint h, nint rect);
    [DllImport("user32")] internal static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] internal static extern uint GetDpiForWindow(nint h);

    public static PointInt32 Cursor { get { GetCursorPos(out var p); return p; } }
    public static nint Handle(Window window) => WinRT.Interop.WindowNative.GetWindowHandle(window);
    readonly uint restart = RegisterWindowMessage("TaskbarCreated");
    readonly System.Drawing.Icon icon = Cat.Make(32);
    const uint Message = 0x8042;
    readonly Proc callback;
    IconData data;
    public event Action Click, Context;
    bool added;

    public Tray(Window owner)
    {
        callback = Dispatch;
        data = new IconData { Size = Marshal.SizeOf<IconData>(), Window = Handle(owner), Id = 1,
            Flags = 7, Callback = Message, Icon = icon.Handle, Tip = "TickDock · 单击看自选，右键设置" };
        if (!SetWindowSubclass(data.Window, callback, 1, 0)) throw new InvalidOperationException("Tray callback");
        EnsureVisible();
    }

    public void EnsureVisible()
    {
        if (!added) added = Shell_NotifyIcon(0, ref data);
    }

    nint Dispatch(nint hwnd, uint msg, nint w, nint l, nuint id, nuint extra)
    {
        if (msg == restart) { added = false; EnsureVisible(); }
        if (msg != Message) return DefSubclassProc(hwnd, msg, w, l);
        if (l == 0x202) Click?.Invoke();
        if (l == 0x205) Context?.Invoke();
        return 0;
    }

    public int Menu(bool trayOnly, bool top)
    {
        var menu = CreatePopupMenu();
        try
        {
            AppendMenu(menu, trayOnly ? 8u : 0, 1, "仅显示托盘小猫");
            AppendMenu(menu, 0, 2, "搜索与编辑自选…");
            AppendMenu(menu, 0, 3, "行情条与数据源…");
            AppendMenu(menu, 0, 4, "立即刷新");
            AppendMenu(menu, top ? 8u : 0, 5, "始终置顶");
            AppendMenu(menu, 0, 6, "回到任务栏上方");
            AppendMenu(menu, 0x800, 0, null);
            AppendMenu(menu, 0, 7, "退出 TickDock");
            var p = Cursor;
            SetForegroundWindow(data.Window);
            return TrackPopupMenu(menu, 0x102, p.X, p.Y, 0, data.Window, 0);
        }
        finally { DestroyMenu(menu); }
    }

    public void Dispose()
    {
        Shell_NotifyIcon(2, ref data);
        RemoveWindowSubclass(data.Window, callback, 1);
        icon.Dispose();
    }
}
