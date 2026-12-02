// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public partial class and_there_are_linked_or_non_regular_entries : Specification
{
    DirectoryInfo _directory;
    string _old;
    string _new;
    string _link;
    string _fifo;
    string _nested;
    string _hardLink;
    string _partial;

    public static bool IsLinux => OperatingSystem.IsLinux();

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory();
        _old = CreateDump("core.host.2", 1);
        _new = CreateDump("core.host.1", 2);
        _partial = CreateDump("core.host.3.partial", 0);
        _link = Path.Combine(_directory.FullName, "core.host.4");
        _fifo = Path.Combine(_directory.FullName, "core.host.5");
        _nested = Path.Combine(_directory.FullName, "core.host.6", "core.host.7");
        _hardLink = Path.Combine(_directory.FullName, "core.host.8");
        File.CreateSymbolicLink(_link, "missing-target");
        MakeFifo(_fifo, 0x180).ShouldEqual(0); // User read/write.
        Directory.CreateDirectory(Path.GetDirectoryName(_nested)!);
        File.WriteAllText(_nested, "nested dump");
        MakeHardLink(CreateDump("another-file", 0), _hardLink).ShouldEqual(0);
    }

    Task Because() => CrashDumpRetention.Apply(given.a_dump_directory.Settings(Path.Combine(_directory.FullName, "core.%h.%t")), 1, NullLogger.Instance);

    [Fact(SkipUnless = nameof(IsLinux), Skip = "The no-follow filesystem adapter runs on Linux.")]
    void should_only_remove_an_old_regular_dump_directly_in_the_directory()
    {
        File.Exists(_old).ShouldBeFalse();
        File.Exists(_new).ShouldBeTrue();
        File.Exists(_partial).ShouldBeTrue();
        new FileInfo(_link).LinkTarget.ShouldEqual("missing-target");
        Directory.EnumerateFileSystemEntries(_directory.FullName).ShouldContain(_fifo);
        File.Exists(_nested).ShouldBeTrue();
        File.Exists(_hardLink).ShouldBeTrue();
    }

    void Destroy() => _directory?.Delete(recursive: true);

    string CreateDump(string name, int days)
    {
        var path = Path.Combine(_directory.FullName, name);
        File.WriteAllText(path, "dump");
        File.SetLastWriteTimeUtc(path, DateTime.UnixEpoch.AddDays(days));
        return path;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "mkfifo", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int MakeFifo(string path, uint mode);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "link", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int MakeHardLink(string existing, string link);
}
