// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Secrets;

/// <summary>
/// Represents a stored secret as the default database backend keeps it.
/// </summary>
/// <param name="EventStore">The event store the secret belongs to; empty for a global secret.</param>
/// <param name="Namespace">The namespace the secret belongs to; empty for a global or an event store secret.</param>
/// <param name="Name">The name of the secret.</param>
/// <param name="ProtectedValue">The value, encrypted with the encryption certificate ring. It is never stored in clear text.</param>
/// <param name="Modified">When the secret was last set.</param>
public record SecretRecord(string EventStore, string Namespace, string Name, string ProtectedValue, DateTimeOffset Modified)
{
    /// <summary>
    /// Gets the identifier of the record: a digest of the scope and the name, so one fixed-size key addresses it in every database.
    /// </summary>
    public string Id => IdFor(EventStore, Namespace, Name);

    /// <summary>
    /// Gets the identifier of a secret.
    /// </summary>
    /// <param name="eventStore">The event store, empty for a global secret.</param>
    /// <param name="namespace">The namespace, empty for a global or an event store secret.</param>
    /// <param name="name">The name of the secret.</param>
    /// <returns>The identifier.</returns>
    public static string IdFor(string eventStore, string @namespace, string name) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{eventStore}\u0000{@namespace}\u0000{name}")));

    /// <inheritdoc/>
    public override string ToString() => $"SecretRecord {{ EventStore = {EventStore}, Namespace = {Namespace}, Name = {Name}, Modified = {Modified:O} }}";
}
