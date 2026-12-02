// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Cratis.Chronicle.Server;

/// <summary>
/// Opens directory components without following links and addresses entries relative to the open directory.
/// </summary>
/// <param name="handle">The open directory handle owned by this instance.</param>
internal sealed partial class LinuxCrashDumpDirectory(SafeFileHandle handle) : ICrashDumpDirectory
{
    const int CurrentDirectory = -100;
    const int CloseOnExec = 0x80000;
    const int SymlinkNoFollow = 0x100;
    const int FileTypeMask = 0xF000;
    const int RegularFile = 0x8000;
    const int NoSuchFile = 2;

    /// <summary>Type, link count, last-write time, inode and size.</summary>
    const uint EntryFields = 0x345;

    /// <inheritdoc/>
    public IEnumerable<string> EnumerateNames() => Directory.EnumerateFileSystemEntries($"/proc/self/fd/{handle.DangerousGetHandle()}")
        .Select(path => Path.GetFileName(path));

    /// <inheritdoc/>
    public CrashDumpFile? ReadRegularFile(string name)
    {
        if (ReadEntry(handle, name, SymlinkNoFollow, EntryFields, out var entry) != 0)
        {
            var error = Marshal.GetLastPInvokeError();
            if (error == NoSuchFile)
            {
                return null;
            }

            throw new CrashDumpDirectoryUnavailable($"Cannot inspect a crash dump entry (errno {error}).");
        }

        if ((entry.Fields & EntryFields) != EntryFields)
        {
            throw new CrashDumpDirectoryUnavailable("The filesystem could not verify the crash dump entry's metadata.");
        }

        return (entry.Mode & FileTypeMask) == RegularFile && entry.LinkCount == 1
            ? new CrashDumpFile(name, DateTimeOffset.FromUnixTimeSeconds(entry.ModifiedSeconds).AddTicks(entry.ModifiedNanoseconds / 100), entry.Size, entry.Inode)
            : null;
    }

    /// <inheritdoc/>
    public void Delete(string name)
    {
        if (UnlinkEntry(handle, name, 0) != 0)
        {
            throw new CrashDumpDirectoryUnavailable($"Cannot delete a crash dump (errno {Marshal.GetLastPInvokeError()}).");
        }
    }

    /// <inheritdoc/>
    public void Dispose() => handle.Dispose();

    /// <summary>
    /// Opens a directory without following symbolic links anywhere along its path.
    /// </summary>
    /// <param name="path">The absolute dump directory path.</param>
    /// <returns>The opened dump directory.</returns>
    /// <exception cref="CrashDumpDirectoryUnavailable">The platform or path cannot be used safely.</exception>
    internal static LinuxCrashDumpDirectory Open(string path)
    {
        // The values of O_DIRECTORY and O_NOFOLLOW differ on these two Linux architectures.
        var directoryNoFollow = (OperatingSystem.IsLinux(), RuntimeInformation.ProcessArchitecture) switch
        {
            (true, Architecture.X64) => 0x30000,
            (true, Architecture.Arm64) => 0xC000,
            _ => throw new CrashDumpDirectoryUnavailable("Safe crash dump pruning is supported only on Linux x64 and arm64.")
        };
        var flags = CloseOnExec | directoryNoFollow;
        SafeFileHandle? current = null;
        try
        {
            current = OpenComponent(CurrentDirectory, "/", flags);
            foreach (var component in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var next = OpenComponent((int)current.DangerousGetHandle(), component, flags);
                current.Dispose();
                current = next;
            }

            var directory = new LinuxCrashDumpDirectory(current);
            current = null;
            return directory;
        }
        finally
        {
            current?.Dispose();
        }
    }

    static SafeFileHandle OpenComponent(int directory, string name, int flags)
    {
        var descriptor = OpenEntry(directory, name, flags);
        if (descriptor < 0)
        {
            throw new CrashDumpDirectoryUnavailable($"Cannot open the crash dump directory without following links (errno {Marshal.GetLastPInvokeError()}).");
        }

        return new SafeFileHandle(descriptor, ownsHandle: true);
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "openat", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int OpenEntry(int directory, string name, int flags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "statx", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int ReadEntry(SafeFileHandle directory, string name, int flags, uint fields, out EntryStatus entry);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "unlinkat", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int UnlinkEntry(SafeFileHandle directory, string name, int flags);

    /// <summary>
    /// The Linux statx ABI uses fixed-width fields on both architectures. Reserve the entire native output buffer.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    struct EntryStatus
    {
        [FieldOffset(0)]
        public uint Fields;

        [FieldOffset(16)]
        public uint LinkCount;

        [FieldOffset(28)]
        public ushort Mode;

        [FieldOffset(32)]
        public ulong Inode;

        [FieldOffset(40)]
        public ulong Size;

        [FieldOffset(112)]
        public long ModifiedSeconds;

        [FieldOffset(120)]
        public uint ModifiedNanoseconds;
    }
}
