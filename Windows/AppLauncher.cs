using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Windows.System;

namespace MPAD;

static class AppLauncher
{
    const string Discord = "discord://-/channels/@me";
    const string Spotify = "spotify:";
    const string YouTube = "https://www.youtube.com/";
    static readonly string[] Browsers = ["chrome", "msedge", "firefox", "brave", "vivaldi", "opera"];

    public static async Task Open(string target)
    {
        switch (target.ToLowerInvariant())
        {
            case Discord:
                await OpenAppOrWebsite("Discord", Discord, "https://discord.com/app");
                break;
            case "deezer:":
                if (TryRestoreApp("Deezer")) return;
                if (await TryStartDeezer())
                    await RestoreAfterLaunch("Deezer");
                else
                    await OpenWebsite("Deezer", "https://www.deezer.com/");
                break;
            case Spotify:
                await OpenAppOrWebsite("Spotify", Spotify, "https://open.spotify.com/");
                break;
            case YouTube:
                await OpenWebsite("YouTube", YouTube);
                break;
            case "chrome.exe":
                if (TryRestoreApp("chrome")) return;
                if (!TryLaunch(target))
                    throw new InvalidOperationException("Google Chrome est introuvable. Installe-le pour utiliser cette action.");
                await RestoreAfterLaunch("chrome");
                break;
            case "explorer.exe":
                if (TryRestoreApp("explorer", IsFolderWindow)) return;
                Launch(target);
                await RestoreAfterLaunch("explorer", IsFolderWindow);
                break;
            default:
                Launch(target);
                break;
        }
    }

    static async Task<bool> TryStartDeezer()
    {
        // Prefer the desktop shortcut, including installations without a URI handler.
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var root = Environment.GetFolderPath(folder);
            if (root.Length == 0) continue;
            foreach (var name in new[] { "Deezer.lnk", @"Deezer\Deezer.lnk" })
            {
                var shortcut = System.IO.Path.Combine(root, name);
                if (System.IO.File.Exists(shortcut) && TryLaunch(shortcut)) return true;
            }
        }
        try
        {
            var uri = new Uri("deezer://");
            return await Launcher.QueryUriSupportAsync(uri, LaunchQuerySupportType.Uri) == LaunchQuerySupportStatus.Available
                && await Launcher.LaunchUriAsync(uri);
        }
        catch (COMException) { return false; }
    }

    static async Task OpenAppOrWebsite(string app, string uri, string website)
    {
        if (TryRestoreApp(app)) return;
        if (await HasHandler(uri) && TryLaunch(uri))
        {
            await RestoreAfterLaunch(app);
            return;
        }
        await OpenWebsite(app, website);
    }

    static async Task<bool> HasHandler(string uri)
    {
        try { return await Launcher.QueryUriSupportAsync(new Uri(uri), LaunchQuerySupportType.Uri) == LaunchQuerySupportStatus.Available; }
        catch (COMException) { return true; } // Let the shell try when discovery is unavailable.
    }

    static async Task OpenWebsite(string site, string url)
    {
        using var selection = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            var handle = await Task.Run(() => FindAndSelectTab(site, selection.Token))
                .WaitAsync(selection.Token);
            if (handle != IntPtr.Zero)
            {
                Restore(handle);
                return;
            }
        }
        catch (OperationCanceledException) when (selection.IsCancellationRequested) { }
        Launch(url);
    }

    static IntPtr FindAndSelectTab(string site, CancellationToken cancellation)
    {
        var noContent = new NotCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
        foreach (var handle in AppWindows(Browsers))
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                var nodes = new Queue<(AutomationElement Element, int Depth)>();
                nodes.Enqueue((AutomationElement.FromHandle(handle), 0));
                for (int visited = 0; visited < 180 && nodes.TryDequeue(out var node); visited++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var info = node.Element.Current;
                    if (info.ControlType == ControlType.TabItem)
                    {
                        if (!MatchesSite(info.Name, site)) continue;
                        if (!node.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var pattern)) continue;
                        var item = (SelectionItemPattern)pattern;
                        cancellation.ThrowIfCancellationRequested();
                        if (!item.Current.IsSelected) item.Select();
                        return handle;
                    }
                    if (node.Depth == 7) continue;
                    foreach (AutomationElement child in node.Element.FindAll(TreeScope.Children, noContent))
                        nodes.Enqueue((child, node.Depth + 1));
                }
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or ArgumentException or COMException)
            {
                // A tab or window can close while the accessibility tree is being read.
            }
        }
        return IntPtr.Zero;
    }

    internal static bool MatchesSite(string title, string site)
    {
        title = title.Trim();
        if (title.StartsWith('(') && title.IndexOf(") ", StringComparison.Ordinal) is > 0 and < 7)
            title = title[(title.IndexOf(") ", StringComparison.Ordinal) + 2)..];
        if (title.Equals(site, StringComparison.OrdinalIgnoreCase)) return true;
        foreach (string separator in new[] { " - ", " – ", " — ", " | " })
        {
            if (title.StartsWith(site + separator, StringComparison.OrdinalIgnoreCase) ||
                title.EndsWith(separator + site, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    static async Task RestoreAfterLaunch(string processName, Func<IntPtr, bool>? filter = null)
    {
        // A URI handler can run in an existing process and create its window asynchronously.
        for (int attempt = 0; attempt < 12; attempt++)
        {
            if (TryRestoreApp(processName, filter)) return;
            await Task.Delay(150);
        }
    }

    static bool TryRestoreApp(string name, Func<IntPtr, bool>? filter = null)
    {
        var windows = AppWindows([name], filter);
        if (windows.Count == 0) return false;
        Restore(windows[0]);
        return true;
    }

    static List<IntPtr> AppWindows(string[] names, Func<IntPtr, bool>? filter = null)
    {
        var ids = new HashSet<uint>();
        foreach (var name in names)
        {
            foreach (var process in Process.GetProcessesByName(name))
                using (process) ids.Add((uint)process.Id);
        }

        var windows = new List<IntPtr>();
        if (ids.Count == 0) return windows;
        EnumWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle) || GetWindowTextLength(handle) == 0 || GetWindow(handle, 4) != IntPtr.Zero)
                return true;
            GetWindowThreadProcessId(handle, out var id);
            if (ids.Contains(id) && (filter == null || filter(handle))) windows.Add(handle);
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    static bool IsFolderWindow(IntPtr handle)
    {
        // The Explorer process also owns the desktop and taskbar.
        var windowClass = new StringBuilder(32);
        GetClassName(handle, windowClass, windowClass.Capacity);
        return windowClass.ToString() is "CabinetWClass" or "ExploreWClass";
    }

    static void Restore(IntPtr handle)
    {
        const int restore = 9;
        if (IsIconic(handle)) ShowWindowAsync(handle, restore);
        if (SetForegroundWindow(handle)) return;
        var flash = new Flash { Size = (uint)Marshal.SizeOf<Flash>(), Handle = handle, Flags = 2, Count = 2 };
        FlashWindowEx(ref flash);
    }

    static bool TryLaunch(string destination)
    {
        try { Launch(destination); return true; }
        catch (Win32Exception error) when (error.NativeErrorCode is 2 or 3 or 1155) { return false; }
    }

    static void Launch(string destination)
    {
        using var process = Process.Start(new ProcessStartInfo(destination)
        {
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Normal
        });
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Flash { public uint Size; public IntPtr Handle; public uint Flags, Count, Timeout; }

    delegate bool WindowVisitor(IntPtr handle, IntPtr parameter);

    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor, IntPtr parameter);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr handle, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr handle);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr handle, StringBuilder className, int capacity);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out uint id);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32.dll")] static extern bool FlashWindowEx(ref Flash info);
}
