// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices;

/// <summary>
/// Represents how state is written to an external service in Sql storage.
/// </summary>
public class ExternalServiceWrites
{
    /// <summary>
    /// Gets or sets a value indicating whether sinks may write to the external service.
    /// </summary>
    public bool AllowWrites { get; set; }

    /// <summary>
    /// Gets or sets the named operations.
    /// </summary>
    public IDictionary<string, ExternalServiceOperation> Operations { get; set; } = new Dictionary<string, ExternalServiceOperation>();
}
