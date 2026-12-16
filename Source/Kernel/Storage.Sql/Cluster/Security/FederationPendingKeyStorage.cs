// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security;

/// <summary>
/// Represents SQL storage for the cluster's pending federation key.
/// </summary>
/// <param name="database">The system database.</param>
public sealed class FederationPendingKeyStorage(IDatabase database) : IFederationPendingKeyStorage
{
    const string Slot = "pending-identity";

    /// <inheritdoc/>
    public async Task<FederationPendingKeyState?> Get()
    {
        try
        {
            await using var scope = await database.Cluster();
            return await scope.DbContext.FederationPendingKeys
                .Where(row => row.Id == Slot)
                .Select(row => new FederationPendingKeyState(row.Reason, row.StagedAt, row.StagingId, row.ProtectedPrivateKey, row.IdentitySerial, row.OperationId, row.LeaseUntil))
                .SingleOrDefaultAsync();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException("Could not load the pending federation key.");
        }
    }

    /// <inheritdoc/>
    public async Task Save(FederationPendingKeyState state)
    {
        try
        {
            await using var scope = await database.Cluster();
            await scope.DbContext.FederationPendingKeys.Upsert(new FederationPendingKeyEntity
            {
                Id = Slot,
                Reason = state.Reason,
                StagedAt = state.StagedAt,
                StagingId = state.StagingId,
                ProtectedPrivateKey = state.ProtectedPrivateKey,
                IdentitySerial = state.IdentitySerial,
                OperationId = state.OperationId,
                LeaseUntil = state.LeaseUntil
            });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException("Could not save the pending federation key.");
        }
    }

    /// <inheritdoc/>
    public async Task Delete()
    {
        await using var scope = await database.Cluster();
        await scope.DbContext.FederationPendingKeys.Where(row => row.Id == Slot).ExecuteDeleteAsync();
    }
}
