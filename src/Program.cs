using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace AppSwitcher;

internal static partial class Program
{
    private const string ActionId = "com.local.appswitcher.open";
    private static readonly ClientWebSocket Socket = new();
    private static readonly SemaphoreSlim SendLock = new(1, 1);
    private record AppSettings(string path = "", string appId = "", string name = "");
    private static readonly ConcurrentDictionary<string, AppSettings> Apps = new();
    private static int BrowseOpen;

    [STAThread]
    private static async Task Main(string[] args)
    {
        try
        {
            var options = new Dictionary<string, string>();
            for (int i = 0; i + 1 < args.Length; i += 2) options[args[i]] = args[i + 1];
            await Socket.ConnectAsync(new Uri($"ws://127.0.0.1:{options["-port"]}"), CancellationToken.None);
            await Send(new { @event = options["-registerEvent"], uuid = options["-pluginUUID"] });
            var buffer = new byte[8192];
            while (Socket.State == WebSocketState.Open)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await Socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    ms.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);
                try { await Handle(JsonDocument.Parse(ms.ToArray()).RootElement); }
                catch (Exception e) { Log(e); }
            }
        }
        catch (Exception e) { Log(e); }
    }

    private static async Task Handle(JsonElement msg)
    {
        var evt = Get(msg, "event");
        var context = Get(msg, "context");
        if (context.Length == 0) return;
        var payload = msg.TryGetProperty("payload", out var p) ? p : default;
        if (evt is "willAppear" or "didReceiveSettings")
        {
            var settings = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("settings", out var s) ? s : default;
            var app = new AppSettings(Normalize(Get(settings, "path")), Get(settings, "appId"), Get(settings, "name"));
            Apps[context] = app;
            await UpdateImage(context, app);
        }
        else if (evt == "willDisappear") Apps.TryRemove(context, out _);
        else if (evt == "keyUp")
        {
            try
            {
                if (!Apps.TryGetValue(context, out var app)) throw new InvalidOperationException("应用尚未配置");
                if (app.appId.Length > 0) ActivateOrStartStoreApp(app.appId);
                else if (File.Exists(app.path)) ActivateOrStart(app.path);
                else throw new FileNotFoundException("应用程序不存在", app.path);
            }
            catch (Exception e) { Log(e); await Send(new { @event = "showAlert", context }); }
        }
        else if (evt == "sendToPlugin" && Get(payload, "command") == "browse") _ = Browse(context, IsChinese(Get(payload, "language")));
        else if (evt == "sendToPlugin" && Get(payload, "command") == "browseApps") _ = BrowseApps(context, IsChinese(Get(payload, "language")));
    }

    private static bool IsChinese(string language) => language.Replace('-', '_').Equals("zh_CN", StringComparison.OrdinalIgnoreCase);

    private static async Task Browse(string context, bool chinese)
    {
        if (Interlocked.CompareExchange(ref BrowseOpen, 1, 0) != 0)
        {
            await Send(new { @event = "sendToPropertyInspector", action = ActionId, context, payload = new { browseBusy = true } });
            return;
        }
        try
        {
            var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try
                {
                    // An invisible topmost owner keeps the native file dialog above OpenDeck.
                    using var owner = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.CenterScreen, Size = new Size(1, 1), Opacity = 0, TopMost = true };
                    owner.Show();
                    using var dialog = new OpenFileDialog { Title = chinese ? "选择要启动或切换的应用程序" : "Choose an application to launch or switch to", Filter = chinese ? "Windows 应用程序 (*.exe)|*.exe" : "Windows applications (*.exe)|*.exe", CheckFileExists = true };
                    if (Apps.TryGetValue(context, out var current) && File.Exists(current.path)) dialog.InitialDirectory = Path.GetDirectoryName(current.path);
                    completion.SetResult(dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null);
                }
                catch (Exception e) { completion.SetException(e); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            var path = await completion.Task;
            if (path != null) await SaveSelection(context, new AppSettings(path));
            else if (Apps.ContainsKey(context)) await Send(new { @event = "sendToPropertyInspector", action = ActionId, context, payload = new { cancelled = true } });
        }
        catch (Exception e)
        {
            Log(e);
            if (Apps.ContainsKey(context)) await Send(new { @event = "sendToPropertyInspector", action = ActionId, context, payload = new { browseError = true } });
        }
        finally { Interlocked.Exchange(ref BrowseOpen, 0); }
    }

    private static async Task SaveSelection(string context, AppSettings app)
    {
        if (!Apps.ContainsKey(context)) return;
        Apps[context] = app;
        await Send(new { @event = "setSettings", context, payload = app });
        await Send(new { @event = "sendToPropertyInspector", action = ActionId, context, payload = app });
        await UpdateImage(context, app);
    }

    private static async Task UpdateImage(string context, AppSettings app)
    {
        string image = "";
        if (app.appId.Length > 0 || File.Exists(app.path))
        {
            try
            {
                using var icon = app.appId.Length > 0 ? ExtractStoreIcon(app.appId) : ExtractIcon(app.path);
                if (icon != null)
                {
                    using var bitmap = icon.ToBitmap();
                    using var canvas = new Bitmap(144, 144);
                    using (var g = Graphics.FromImage(canvas))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(bitmap, 8, 8, 128, 128);
                    }
                    using var ms = new MemoryStream();
                    canvas.Save(ms, ImageFormat.Png);
                    image = "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
                }
            }
            catch (Exception e) { Log(e); }
        }
        await Send(new { @event = "setImage", context, payload = new { image, target = 0 } });
    }

    private static Icon? ExtractIcon(string path)
    {
        IntPtr[] handles = new IntPtr[1];
        uint[] ids = new uint[1];
        if (PrivateExtractIcons(path, 0, 256, 256, handles, ids, 1, 0) > 0 && handles[0] != IntPtr.Zero)
        {
            try { return (Icon)Icon.FromHandle(handles[0]).Clone(); }
            finally { DestroyIcon(handles[0]); }
        }
        return Icon.ExtractAssociatedIcon(path);
    }

    private static void ActivateOrStart(string path)
    {
        IntPtr candidate = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || GetWindow(hwnd, 4) != IntPtr.Zero) return true;
            GetWindowThreadProcessId(hwnd, out uint pid);
            try
            {
                using var process = Process.GetProcessById((int)pid);
                if (string.Equals(process.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase)) { candidate = hwnd; return false; }
            }
            catch { /* Protected or exiting process. */ }
            return true;
        }, IntPtr.Zero);
        if (candidate != IntPtr.Zero)
        {
            if (IsIconic(candidate)) ShowWindowAsync(candidate, 9);
            else ShowWindowAsync(candidate, 5);
            SetForegroundWindow(candidate);
        }
        else Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path)! });
    }

    private static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try { return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'))); }
        catch { return ""; }
    }
    private static string Get(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static async Task Send(object message)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(message);
        await SendLock.WaitAsync();
        try { if (Socket.State == WebSocketState.Open) await Socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
        finally { SendLock.Release(); }
    }
    private static void Log(Exception e) { try { File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "plugin.log"), $"{DateTime.Now:u} {e}\n"); } catch { } }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hwnd, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")] private static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, uint[] ids, uint count, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
}
