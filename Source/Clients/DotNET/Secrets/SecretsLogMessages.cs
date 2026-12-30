// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Secrets;

internal static partial class SecretsLogMessages
{
    [LoggerMessage(LogLevel.Debug, "Setting secret '{Name}' with scope {Scope}")]
    internal static partial void SetSecret(this ILogger<Secrets> logger, string name, SecretStoreScope scope);

    [LoggerMessage(LogLevel.Debug, "Removing secret '{Name}' with scope {Scope}")]
    internal static partial void RemoveSecret(this ILogger<Secrets> logger, string name, SecretStoreScope scope);
}
