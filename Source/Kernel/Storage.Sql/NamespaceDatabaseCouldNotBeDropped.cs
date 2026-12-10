// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>Indicates that the provider did not complete a namespace database drop.</summary>
/// <param name="provider">The storage engine.</param>
/// <param name="database">The database's physical name.</param>
/// <param name="cause">The underlying failure.</param>
#pragma warning disable CA1064 // Kernel-only diagnostic; no public client contract is introduced.
internal sealed class NamespaceDatabaseCouldNotBeDropped(DatabaseType provider, string database, Exception cause)
    : Exception($"Could not drop namespace database '{database}' on {provider}. Check database drop permissions and access.", cause);
