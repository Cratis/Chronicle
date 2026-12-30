// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Secrets;

namespace Cratis.Chronicle.Storage.MongoDB.Secrets;

/// <summary>
/// Represents the document a <see cref="SecretRecord"/> is stored as.
/// </summary>
/// <param name="Id">The digest of the scope and name.</param>
/// <param name="EventStore">The event store, empty for a global secret.</param>
/// <param name="Namespace">The namespace, empty for a global or an event store secret.</param>
/// <param name="Name">The name of the secret.</param>
/// <param name="ProtectedValue">The encrypted value.</param>
/// <param name="Modified">When the secret was last set.</param>
public record SecretDocument(string Id, string EventStore, string Namespace, string Name, string ProtectedValue, DateTimeOffset Modified)
{
    /// <summary>
    /// Converts a <see cref="SecretRecord"/> to a document.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <returns>The document.</returns>
    public static SecretDocument From(SecretRecord record) => new(record.Id, record.EventStore, record.Namespace, record.Name, record.ProtectedValue, record.Modified);

    /// <summary>
    /// Converts the document to a <see cref="SecretRecord"/>.
    /// </summary>
    /// <returns>The record.</returns>
    public SecretRecord ToRecord() => new(EventStore, Namespace, Name, ProtectedValue, Modified);

    /// <inheritdoc/>
    public override string ToString() => $"SecretDocument {{ Id = {Id} }}";
}
