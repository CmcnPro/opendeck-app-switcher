using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace AppSwitcher;

internal static partial class Program
{
    private sealed record StartApp(string Name, string AppID)
    {
        public override string ToString() => Name;
    }

    private static Task BrowseApps(string context, bool chinese)
    {
        var completion = new TaskCompletionSource<AppSettings?>();
        var thread = new Thread(() =>
        {
            try { completion.SetResult(ShowAppPicker(chinese)); }
            catch (Exception e) { Log(e); MessageBox.Show(chinese ? "无法读取 Windows 应用列表。请检查插件日志。" : "Could not load Windows apps. Check the plugin log.", chinese ? "应用切换" : "Application Switcher"); completion.SetResult(null); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return FinishBrowseApps(completion.Task, context);
    }

    private static async Task FinishBrowseApps(Task<AppSettings?> selection, string context)
    {
        var app = await selection;
        if (app != null) await SaveSelection(context, app);
        else if (Apps.ContainsKey(context)) await Send(new { @event = "sendToPropertyInspector", action = ActionId, context, payload = new { cancelled = true } });
    }

    private static AppSettings? ShowAppPicker(bool chinese)
    {
        using var process = Process.Start(new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; @(Get-StartApps | Where-Object { $_.AppID -like '*!*' } | Select-Object Name, AppID) | ConvertTo-Json -Compress" }
        }) ?? throw new InvalidOperationException("Could not start PowerShell");
        string json = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException("Get-StartApps failed");
        // ConvertTo-Json unwraps a single pipeline element.
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "[]" : json);
        var elements = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToArray() : new[] { doc.RootElement };
        var apps = elements.Select(e => new StartApp(Get(e, "Name"), Get(e, "AppID")))
            .Where(a => a.Name.Length > 0 && a.AppID.Length > 0).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        using var form = new Form { Text = chinese ? "选择 Windows 商店应用" : "Choose a Windows Store app", Width = 520, Height = 520, StartPosition = FormStartPosition.CenterScreen, MinimizeBox = false, MaximizeBox = false, TopMost = true };
        var search = new TextBox { Dock = DockStyle.Top, PlaceholderText = chinese ? "输入名称搜索" : "Search by name" };
        var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        var ok = new Button { Text = chinese ? "确定" : "OK", Dock = DockStyle.Bottom, Height = 36, DialogResult = DialogResult.OK };
        form.Controls.Add(list); form.Controls.Add(search); form.Controls.Add(ok); form.AcceptButton = ok;
        void Filter()
        {
            list.BeginUpdate(); list.Items.Clear();
            list.Items.AddRange(apps.Where(a => a.Name.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase) || a.AppID.Contains(search.Text, StringComparison.OrdinalIgnoreCase)).Cast<object>().ToArray());
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            list.EndUpdate();
        }
        search.TextChanged += (_, _) => Filter();
        list.DoubleClick += (_, _) => { if (list.SelectedItem != null) { form.DialogResult = DialogResult.OK; form.Close(); } };
        Filter();
        if (form.ShowDialog() != DialogResult.OK || list.SelectedItem is not StartApp selected) return null;
        return new AppSettings(appId: selected.AppID, name: selected.Name);
    }

    private static Icon? ExtractStoreIcon(string appId)
    {
        if (SHParseDisplayName("shell:AppsFolder\\" + appId, IntPtr.Zero, out var pidl, 0, out _) != 0 || pidl == IntPtr.Zero) return null;
        try
        {
            var result = SHGetFileInfo(pidl, 0, out var info, (uint)Marshal.SizeOf<SHFILEINFO>(), 0x100 | 0x8);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
            try { return (Icon)Icon.FromHandle(info.hIcon).Clone(); }
            finally { DestroyIcon(info.hIcon); }
        }
        finally { Marshal.FreeCoTaskMem(pidl); }
    }

    private static void ActivateOrStartStoreApp(string appId)
    {
        IntPtr candidate = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || GetWindow(hwnd, 4) != IntPtr.Zero) return true;
            bool match = WindowHasAppId(hwnd, appId);
            if (!match) EnumChildWindows(hwnd, (child, _) => { if (WindowHasAppId(child, appId)) { match = true; return false; } return true; }, IntPtr.Zero);
            if (match) { candidate = hwnd; return false; }
            return true;
        }, IntPtr.Zero);
        if (candidate != IntPtr.Zero)
        {
            ShowWindowAsync(candidate, IsIconic(candidate) ? 9 : 5);
            SetForegroundWindow(candidate);
            return;
        }
        var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        start.ArgumentList.Add("shell:AppsFolder\\" + appId);
        Process.Start(start);
    }

    private static bool WindowHasAppId(IntPtr hwnd, string appId)
    {
        GetWindowThreadProcessId(hwnd, out uint pid);
        IntPtr process = OpenProcess(0x1000, false, pid);
        if (process == IntPtr.Zero) return false;
        try
        {
            uint length = 0;
            if (GetApplicationUserModelId(process, ref length, null) != 122 || length == 0 || length > 4096) return false;
            var buffer = new StringBuilder((int)length);
            return GetApplicationUserModelId(process, ref length, buffer) == 0 && string.Equals(buffer.ToString(), appId, StringComparison.OrdinalIgnoreCase);
        }
        finally { CloseHandle(process); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHParseDisplayName(string name, IntPtr binding, out IntPtr pidl, uint attributes, out uint attributesOut);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")] private static extern IntPtr SHGetFileInfo(IntPtr path, uint attributes, out SHFILEINFO info, uint size, uint flags);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr hwnd, EnumWindowsProc callback, IntPtr lParam);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder? id);
}
