// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage;

/// <summary>Determines whether PostgreSQL can store DateTime read-model columns as instants.</summary>
public interface IPostgreSqlDateTimeColumnGate
{
    /// <summary>Checks whether every active server can read keys from either column type.</summary>
    /// <returns>True when the cluster can read both types; otherwise false.</returns>
    bool IsReached();
}
