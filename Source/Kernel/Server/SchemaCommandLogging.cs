// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server;

/// <summary>
/// Log messages for <see cref="SchemaCommandRunner"/>.
/// </summary>
internal static partial class SchemaCommandLogging
{
    [LoggerMessage(LogLevel.Warning, "Schema action {Action} was cancelled by a stop signal before it completed; run it again to finish")]
    internal static partial void SchemaActionCancelled(this ILogger logger, string action);
}
