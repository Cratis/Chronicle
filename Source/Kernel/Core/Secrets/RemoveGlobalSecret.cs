// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the command for removing a global secret.
/// </summary>
/// <param name="Name">The name of the secret.</param>
[Command]
[Cratis.Arc.Authorization.Authorize(Policy = WellKnownAuthorizationPolicies.AdministratorOperations)]
[BelongsTo(WellKnownServices.Secrets)]
public record RemoveGlobalSecret(string Name)
{
    /// <summary>
    /// Handles the command by removing the secret.
    /// </summary>
    /// <param name="store">The <see cref="ISecretStore"/> holding the secrets.</param>
    /// <param name="logger">The <see cref="ILogger"/>.</param>
    /// <returns>True if the secret existed; false otherwise.</returns>
    public async Task<bool> Handle(ISecretStore store, ILogger<RemoveGlobalSecret> logger)
    {
        var removed = await store.Remove(SecretAddress.Global(Name));
        if (removed)
        {
            logger.SecretRemoved(Name, SecretScope.Global);
        }

        return removed;
    }
}
