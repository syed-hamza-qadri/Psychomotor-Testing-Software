using System.ComponentModel;
using System.Runtime.InteropServices;
using SQLitePCL;

namespace PsychomotorTesting.Infrastructure.Storage;

// Load the project's SQLCipher build, never fall back to unencrypted SQLite.
// Windows x64 is currently the only shipped native architecture.
internal static class SqlCipherProvider
{
    private static readonly object Sync = new();
    private static bool _initialized;
    private static IntPtr _library;
    private const uint SearchDllLoadDirectory = 0x00000100;
    private const uint SearchSystem32 = 0x00000800;

    [DllImport("kernel32.dll", EntryPoint = "LoadLibraryExW", CharSet = CharSet.Unicode,
        SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);

    internal static void Initialize()
    {
        lock (Sync)
        {
            if (_initialized) return;
            if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
                throw new PlatformNotSupportedException("SQLCipher requires Windows x64.");
            var folder = Path.Combine(AppContext.BaseDirectory, "Native", "win-x64");
            var path = Path.GetFullPath(Path.Combine(folder, "sqlcipher.dll"));
            if (!File.Exists(path) || !File.Exists(Path.Combine(folder, "libcrypto-3-x64.dll")))
                throw new FileNotFoundException("SQLCipher native binaries are missing from Native/win-x64.");

            // Retain the native handle for the lifetime of the process. Limit dependency
            // search to the DLL's directory and Windows System32, not the working directory.
            if (_library == IntPtr.Zero)
            {
                _library = LoadLibraryEx(path, IntPtr.Zero, SearchDllLoadDirectory | SearchSystem32);
                if (_library == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not load SQLCipher native library.");
            }
            if (!NativeLibrary.TryGetExport(_library, "sqlite3_key", out _) ||
                !NativeLibrary.TryGetExport(_library, "sqlite3_rekey", out _))
                throw new InvalidOperationException("The native library does not expose the SQLCipher encryption API.");

            SQLite3Provider_dynamic_cdecl.Setup("sqlcipher", new NativeExports(_library));
            raw.SetProvider(new SQLite3Provider_dynamic_cdecl());
            _initialized = true;
        }
    }

    private sealed class NativeExports(IntPtr handle) : IGetFunctionPointer
    {
        public IntPtr GetFunctionPointer(string name) =>
            NativeLibrary.TryGetExport(handle, name, out var address) ? address : IntPtr.Zero;
    }
}
