// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server;

/// <summary>
/// An open dump directory whose operations address only its immediate entries.
/// </summary>
internal interface ICrashDumpDirectory : IDisposable
{
    /// <summary>
    /// Enumerates the names of the directory's immediate entries, without filtering by type.
    /// </summary>
    /// <returns>The immediate entry names.</returns>
    IEnumerable<string> EnumerateNames();

    /// <summary>
    /// Inspects an entry without following links.
    /// </summary>
    /// <param name="name">The immediate entry name.</param>
    /// <returns>The metadata if the entry is a verified regular file, or null otherwise.</returns>
    CrashDumpFile? ReadRegularFile(string name);

    /// <summary>
    /// Removes an immediate entry previously verified as a regular file.
    /// </summary>
    /// <param name="name">The immediate entry name.</param>
    void Delete(string name);
}
