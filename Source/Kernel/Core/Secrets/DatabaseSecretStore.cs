// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Secrets;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the default <see cref="ISecretStore"/>: the configured database holds the secrets, each value encrypted with the
/// encryption certificate ring.
/// </summary>
/// <remarks>
/// A value is encrypted together with its address, and the address is checked when the value is read, so a ciphertext copied by someone
/// who can write to the database into another event store's scope reads as not stored rather than as a value of that scope.
/// </remarks>
/// <param name="storage">The <see cref="IStorage"/> holding the secret records.</param>
/// <param name="encryption">The <see cref="IEncryption"/> backed by the encryption certificate ring.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
public class DatabaseSecretStore(IStorage storage, IEncryption encryption, TimeProvider timeProvider) : ISecretStore
{
    const char Separator = '\u001f';

    ISecretStorage Secrets => storage.System.Secrets;

    /// <inheritdoc/>
    public Task Set(SecretAddress address, string value) =>
        Secrets.Save(new SecretRecord(address.EventStore, address.Namespace, address.Name, encryption.Encrypt(Bind(address, value)), timeProvider.GetUtcNow()));

    /// <inheritdoc/>
    public Task<bool> Remove(SecretAddress address) => Secrets.Remove(address.EventStore, address.Namespace, address.Name);

    /// <inheritdoc/>
    public async Task<string?> Get(SecretAddress address)
    {
        var record = await Secrets.Get(address.EventStore, address.Namespace, address.Name);
        return record is null ? null : Unbind(address, encryption.Decrypt(record.ProtectedValue));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SecretEntry>> List(string eventStore)
    {
        var records = (await Secrets.GetGlobal()).Concat(await Secrets.GetForEventStore(eventStore));
        return [.. records.Select(_ => new SecretEntry(new SecretAddress(_.EventStore, _.Namespace, _.Name), _.Modified))];
    }

    static string Bind(SecretAddress address, string value) =>
        $"{address.EventStore}{Separator}{address.Namespace}{Separator}{address.Name}{Separator}{value}";

    static string? Unbind(SecretAddress address, string bound)
    {
        var prefix = Bind(address, string.Empty);
        return bound.StartsWith(prefix, StringComparison.Ordinal) ? bound[prefix.Length..] : null;
    }
}
