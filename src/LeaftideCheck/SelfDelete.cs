using System.Diagnostics;

namespace LeaftideCheck;

internal static class SelfDelete
{
    /// <summary>
    /// Removes only this program's own file, a few seconds after it exits. Only for a downloaded copy (a file named
    /// LeaftideCheck-token.exe).
    /// </summary>
    public static void Schedule(string exePath)
    {
        // cmd.exe reads these characters inside quotes too: leave the file for the player to delete
        if (exePath.IndexOfAny(new[] { '"', '%', '!' }) >= 0)
            return;
        Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = $"/d /c \"ping -n 4 127.0.0.1 >nul & del /f /q \"{exePath}\"\"",
            WorkingDirectory = Environment.SystemDirectory,
            CreateNoWindow = true,
            UseShellExecute = false,
        });
    }
}
