// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Secrets;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents an implementation of <see cref="ISecrets"/>.
/// </summary>
/// <param name="eventStore">The <see cref="IEventStore"/>.</param>
/// <param name="logger">The <see cref="ILogger"/>.</param>
public class Secrets(IEventStore eventStore, ILogger<Secrets> logger) : ISecrets
{
    readonly IChronicleServicesAccessor _servicesAccessor = (eventStore.Connection as IChronicleServicesAccessor)!;

    /// <inheritdoc/>
    public async Task Set(string name, string value, SecretStoreScope scope = SecretStoreScope.EventStore)
    {
        logger.SetSecret(name, scope);
        var service = _servicesAccessor.Services.Secrets;

        if (scope == SecretStoreScope.Global)
        {
            (await service.SetGlobalSecret(new SetGlobalSecretRequest { Name = name, Value = value })).EnsureSuccess();
            return;
        }

        (await service.SetSecret(new SetSecretRequest
        {
            EventStore = eventStore.Name,
            Namespace = NamespaceOf(scope),
            Name = name,
            Value = value
        })).EnsureSuccess();
    }

    /// <inheritdoc/>
    public async Task<bool> Remove(string name, SecretStoreScope scope = SecretStoreScope.EventStore)
    {
        logger.RemoveSecret(name, scope);
        var service = _servicesAccessor.Services.Secrets;

        return scope == SecretStoreScope.Global
            ? (await service.RemoveGlobalSecret(new RemoveGlobalSecretRequest { Name = name })).EnsureSuccess()
            : (await service.RemoveSecret(new RemoveSecretRequest
            {
                EventStore = eventStore.Name,
                Namespace = NamespaceOf(scope),
                Name = name
            })).EnsureSuccess();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SecretDescription>> List()
    {
        var secrets = await _servicesAccessor.Services.Secrets.AllSecrets(new AllSecretsRequest { EventStore = eventStore.Name }).EnsureSuccess();
        return secrets.Select(_ => new SecretDescription(_.Name, (SecretStoreScope)(int)_.Scope, _.Namespace ?? string.Empty, _.Modified)).ToArray();
    }

    string NamespaceOf(SecretStoreScope scope) => scope == SecretStoreScope.Namespace ? eventStore.Namespace.Value : string.Empty;
}
