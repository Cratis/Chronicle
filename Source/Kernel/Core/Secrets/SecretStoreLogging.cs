// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Log messages for the secret store. None of them carries a value.
/// </summary>
internal static partial class SecretStoreLogging
{
    [LoggerMessage(LogLevel.Information, "Secret '{Name}' set in scope {Scope}")]
    internal static partial void SecretSet(this ILogger logger, string name, SecretScope scope);

    [LoggerMessage(LogLevel.Information, "Secret '{Name}' removed from scope {Scope}")]
    internal static partial void SecretRemoved(this ILogger logger, string name, SecretScope scope);
}
