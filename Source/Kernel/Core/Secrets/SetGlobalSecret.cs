// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the command for storing a global secret, one every event store and namespace of the kernel sees unless it has a narrower one of the same name.
/// </summary>
/// <param name="Name">The name operations refer to the secret by.</param>
/// <param name="Value">The value. The kernel never returns it: no query, event, log or error message carries it.</param>
/// <remarks>
/// A global secret is visible to every event store, so only an administrator can set it.
/// </remarks>
[Command]
[Cratis.Arc.Authorization.Authorize(Policy = WellKnownAuthorizationPolicies.AdministratorOperations)]
[BelongsTo(WellKnownServices.Secrets)]
public record SetGlobalSecret(string Name, string Value)
{
    /// <inheritdoc/>
    public override string ToString() => $"SetGlobalSecret {{ Name = {Name} }}";

    /// <summary>
    /// Handles the command by storing the secret.
    /// </summary>
    /// <param name="store">The <see cref="ISecretStore"/> holding the secrets.</param>
    /// <param name="logger">The <see cref="ILogger"/>.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Handle(ISecretStore store, ILogger<SetGlobalSecret> logger)
    {
        await store.Set(SecretAddress.Global(Name), Value);
        logger.SecretSet(Name, SecretScope.Global);
    }
}
