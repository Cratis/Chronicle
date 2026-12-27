// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage;

/// <summary>
/// The result of comparing the physical databases for two store names in a namespace.
/// </summary>
public enum NamespaceDatabaseComparison
{
    /// <summary>The storage provider could not prove whether the databases are the same.</summary>
    Unknown = 0,

    /// <summary>Both names open the same database.</summary>
    Same = 1,

    /// <summary>The names open different databases.</summary>
    Different = 2
}
