// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.given;

internal sealed class dump_directory : ICrashDumpDirectory
{
    internal IEnumerable<string> Names { get; set; } = [];

    internal Dictionary<string, Func<CrashDumpFile?>> Entries { get; } = new(StringComparer.Ordinal);

    internal List<string> DeletedNames { get; } = [];

    internal Action<string> OnDelete { get; set; } = _ => { };

    internal Action OnDispose { get; set; } = () => { };

    public IEnumerable<string> EnumerateNames() => Names;

    public CrashDumpFile? ReadRegularFile(string name) => Entries.TryGetValue(name, out var read) ? read() : null;

    public void Delete(string name)
    {
        OnDelete(name);
        Entries.Remove(name);
        DeletedNames.Add(name);
    }

    public void Dispose() => OnDispose();
}
