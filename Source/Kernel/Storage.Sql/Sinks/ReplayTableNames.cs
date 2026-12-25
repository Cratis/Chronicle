// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Names the physical tables of a replay. PostgreSQL silently truncates a long identifier, which gives different replay
/// and backup tables the same name, so a name that does not fit ends in a digest of the whole name there.
/// </summary>
internal static class ReplayTableNames
{
    const int HashLength = 16;

    /// <summary>
    /// Gets the name of the table a replay rebuilds a read model into.
    /// </summary>
    /// <param name="databaseType">The <see cref="DatabaseType"/> the table lives in.</param>
    /// <param name="container">The container being replayed.</param>
    /// <returns>The physical name of the replay table.</returns>
    public static string For(DatabaseType databaseType, string container) =>
        Bounded(databaseType, ReplayContainerNames.ReplayFor(container));

    /// <summary>
    /// Gets the name of the table a promotion keeps the previous state in.
    /// </summary>
    /// <param name="databaseType">The <see cref="DatabaseType"/> the table lives in.</param>
    /// <param name="revertContainer">The logical name of the backup.</param>
    /// <returns>The physical name of a new backup table.</returns>
    public static string ForBackup(DatabaseType databaseType, string revertContainer) => Bounded(databaseType, revertContainer);

    /// <summary>
    /// Checks whether a name is stored as it is by every database.
    /// </summary>
    /// <param name="name">The name to check.</param>
    /// <returns>True if no database shortens the name, false if PostgreSQL would.</returns>
    public static bool FitsEveryDatabase(string name) => Encoding.UTF8.GetByteCount(name) <= PrimaryKeyNames.PostgreSqlMaxIdentifierBytes;

    /// <summary>
    /// Finds another registered container whose physical live or replay table has this PostgreSQL name.
    /// </summary>
    /// <param name="container">The logical container being operated on.</param>
    /// <param name="table">The physical table whose ownership is in question.</param>
    /// <param name="registered">The registered read models to check.</param>
    /// <returns>The first owner, or null if no other container owns the table.</returns>
    public static ReadModelDefinition? PhysicalOwnerOf(string container, string table, IEnumerable<ReadModelDefinition> registered) =>
        registered.FirstOrDefault(definition =>
        {
            var other = definition.ContainerName.Value;
            return other != container && (PrimaryKeyNames.TableIdentifier(DatabaseType.PostgreSql, other) == table
                || For(DatabaseType.PostgreSql, other) == table);
        });

    static string Bounded(DatabaseType databaseType, string name)
    {
        if (databaseType != DatabaseType.PostgreSql || FitsEveryDatabase(name))
        {
            return name;
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(name)))[..HashLength];
        var suffix = $"_{hash}";
        return $"{PrimaryKeyNames.Truncate(databaseType, name, PrimaryKeyNames.PostgreSqlMaxIdentifierBytes - suffix.Length)}{suffix}";
    }
}
