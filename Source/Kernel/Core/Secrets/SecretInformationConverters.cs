// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Converts the entries of a <see cref="ISecretStore"/> to <see cref="SecretInformation"/>.
/// </summary>
static class SecretInformationConverters
{
    /// <summary>
    /// Converts the entries, ordered by name and then scope.
    /// </summary>
    /// <param name="entries">The <see cref="SecretEntry"/> values.</param>
    /// <returns>The <see cref="SecretInformation"/> of each entry.</returns>
    internal static IEnumerable<SecretInformation> ToReadModel(IEnumerable<SecretEntry> entries) =>
        entries
            .OrderBy(_ => _.Address.Name, StringComparer.Ordinal)
            .ThenBy(_ => _.Address.Scope)
            .ThenBy(_ => _.Address.Namespace, StringComparer.Ordinal)
            .Select(_ => new SecretInformation($"{_.Address.Scope}/{_.Address.EventStore}/{_.Address.Namespace}/{_.Address.Name}", _.Address.Name, _.Address.Scope, _.Address.EventStore, _.Address.Namespace, _.Modified))
            .ToArray();
}
