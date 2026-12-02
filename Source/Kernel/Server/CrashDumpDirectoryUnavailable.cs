// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server;

/// <summary>
/// The exception that is thrown when a dump directory operation cannot be completed safely.
/// </summary>
/// <param name="message">The reason the operation failed.</param>
internal sealed class CrashDumpDirectoryUnavailable(string message) : Exception(message);
