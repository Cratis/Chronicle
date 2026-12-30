// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Storage.Patching;
using Cratis.Chronicle.Storage.Secrets;
using Cratis.Chronicle.Storage.Security;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Cluster.Patching;
using Cratis.Chronicle.Storage.Sql.Cluster.Security;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Represents an implementation of <see cref="ISystemStorage"/> for SQL storage.
/// </summary>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
public class SystemStorage(IDatabase database) : ISystemStorage
{
    const int SystemInformationId = 0;
    const int PatchingKernelVersionId = 1;

    /// <inheritdoc/>
    public IUserStorage Users { get; } = new UserStorage(database);

    /// <inheritdoc/>
    public IAdministratorStorage Administrators { get; } = new AdministratorStorage(database);

    /// <inheritdoc/>
    public IApplicationStorage Applications { get; } = new ApplicationStorage(database);

    /// <inheritdoc/>
    public IDataProtectionKeyStorage DataProtectionKeys { get; } = new DataProtectionKeyStorage(database);

    /// <inheritdoc/>
    public IPatchStorage Patches { get; } = new PatchStorage(database);

    /// <inheritdoc/>
    public ISecretStorage Secrets { get; } = new Cluster.Secrets.SecretStorage(database);

    /// <inheritdoc/>
    public async Task<SystemInformation?> GetSystemInformation()
    {
        await using var scope = await database.ClusterWithStartupRetry();
        var entity = await scope.DbContext.SystemInformation.FindAsync(SystemInformationId);
        if (entity is null)
        {
            return null;
        }
        return SemanticVersion.TryParse(entity.Version, out var version) ? new SystemInformation(version!) : null;
    }

    /// <inheritdoc/>
    public async Task SetSystemInformation(SystemInformation systemInformation)
    {
        await using var scope = await database.ClusterWithStartupRetry();
        await scope.DbContext.SystemInformation.Upsert(new SystemInformationEntity
        {
            Id = SystemInformationId,
            Version = systemInformation.Version.ToString(),
        });
    }

    /// <inheritdoc/>
    public async Task<SemanticVersion?> GetPatchingKernelVersion()
    {
        await using var scope = await database.ClusterWithStartupRetry();
        var entity = await scope.DbContext.SystemInformation.FindAsync(PatchingKernelVersionId);
        return entity is not null && SemanticVersion.TryParse(entity.Version, out var version) ? version : null;
    }

    /// <inheritdoc/>
    public async Task SetPatchingKernelVersion(SemanticVersion version)
    {
        await using var scope = await database.ClusterWithStartupRetry();
        await scope.DbContext.SystemInformation.Upsert(new SystemInformationEntity
        {
            Id = PatchingKernelVersionId,
            Version = version.ToString(),
        });
        await scope.DbContext.SaveChangesAsync();
    }
}
