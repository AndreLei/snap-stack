using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SnapStack.Export;

/// <summary>Hard links: a second name for the same file content, taking no extra disk space.</summary>
internal static class HardLink
{
    public static void Create(string linkPath, string existingFilePath)
    {
        var created = OperatingSystem.IsWindows()
            ? CreateHardLinkW(linkPath, existingFilePath, IntPtr.Zero)
            : link(existingFilePath, linkPath) == 0;

        if (!created)
        {
            var error = new Win32Exception(Marshal.GetLastPInvokeError());
            throw new IOException(
                $"Could not link '{linkPath}' to '{existingFilePath}': {error.Message} Hard links need source and output on the same volume.",
                error);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string fileName, string existingFileName, IntPtr securityAttributes);

    // POSIX link(2) on Linux and macOS; .NET has no managed API for hard links.
    [DllImport("libc", SetLastError = true)]
    private static extern int link([MarshalAs(UnmanagedType.LPUTF8Str)] string existingPath, [MarshalAs(UnmanagedType.LPUTF8Str)] string newPath);
}
