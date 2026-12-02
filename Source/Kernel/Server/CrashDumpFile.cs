// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server;

/// <summary>
/// A regular dump file observed during a scan.
/// </summary>
/// <param name="Name">The entry name relative to the open dump directory.</param>
/// <param name="LastWrite">The file's last-write time.</param>
/// <param name="Size">The file size in bytes.</param>
/// <param name="Inode">The file identity within the directory's filesystem.</param>
internal sealed record CrashDumpFile(string Name, DateTimeOffset LastWrite, ulong Size, ulong Inode);
