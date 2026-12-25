using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace PsychomotorTesting.Infrastructure.Authentication;

// DPAPI CurrentUser, no machine-wide flag. Use only on the dedicated Windows account.
// DPAPI is not a security boundary against someone running arbitrary code as that account.
internal static class WindowsKeyProtection
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public int Size; public IntPtr Data; }

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref Blob input, string? description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, uint flags, out Blob output);

    [DllImport("crypt32.dll", SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, uint flags, out Blob output);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr LocalFree(IntPtr memory);

    internal static byte[] Protect(byte[] input) => Transform(input, true);
    internal static byte[] Unprotect(byte[] input) => Transform(input, false);

    private static byte[] Transform(byte[] bytes, bool protect)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (bytes.Length is < 1 or > 16384) throw new InvalidOperationException("Invalid key envelope.");
        var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        Blob output = default;
        try
        {
            var input = new Blob { Size = bytes.Length, Data = pin.AddrOfPinnedObject() };
            const uint noUi = 1;
            var ok = protect
                ? CryptProtectData(ref input, "ARSL authentication staging key", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, noUi, out output)
                : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, noUi, out output);
            if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows key protection failed.");
            if (output.Size is < 1 or > 16384 || output.Data == IntPtr.Zero)
                throw new InvalidOperationException("Invalid protected key output.");
            var data = new byte[output.Size];
            Marshal.Copy(output.Data, data, 0, data.Length);
            return data;
        }
        finally
        {
            if (output.Data != IntPtr.Zero)
            {
                if (output.Size is > 0 and <= 16384)
                    Marshal.Copy(new byte[output.Size], 0, output.Data, output.Size);
                _ = LocalFree(output.Data);
            }
            pin.Free();
        }
    }
}
