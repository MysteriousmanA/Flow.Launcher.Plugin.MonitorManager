using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class MoveProtection
{
    internal const string Default = "exefile.exe";
    private readonly HashSet<string> names;

    public MoveProtection(string? value)
    {
        names = (value ?? Default).Split(['\r', '\n', ',', ';', '，', '；'],
                StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(Normalize).Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    internal IEnumerable<string> Executables => names.Select(name => name + ".exe");

    private static string Normalize(string value)
    {
        string name = Path.GetFileName(value.Trim().Trim('"'));
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    internal bool Matches(string image) => names.Contains(Normalize(image));

    public bool Blocks(uint process)
    {
        if (names.Count == 0) return false;
        // An inaccessible process might be protected. Leave its windows alone.
        return Executable(process) is not string name || Matches(name);
    }

    internal static string? Executable(uint process)
    {
        using var handle = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, process);
        if (handle.IsInvalid) return null;
        int length = 512;
        var path = new StringBuilder(length);
        if (!QueryFullProcessImageNameW(handle, 0, path, ref length))
        {
            if (Marshal.GetLastWin32Error() != 122) return null;
            length = 32768;
            path = new StringBuilder(length);
            if (!QueryFullProcessImageNameW(handle, 0, path, ref length)) return null;
        }
        return Path.GetFileName(path.ToString());
    }

    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint process);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder path, ref int length);
}
