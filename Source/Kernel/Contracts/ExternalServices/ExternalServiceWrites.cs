// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.ExternalServices;

/// <summary>
/// Represents how state is written to an external service: the permission and the named operations.
/// </summary>
[ProtoContract]
public class ExternalServiceWrites
{
    /// <summary>
    /// Gets or sets whether sinks may write to the external service. The default is false.
    /// </summary>
    [ProtoMember(1)]
    public bool AllowWrites { get; set; }

    /// <summary>
    /// Gets or sets the named operations that sinks refer to.
    /// </summary>
    [ProtoMember(2, IsRequired = true)]
    public IDictionary<string, ExternalServiceOperation> Operations { get; set; } = new Dictionary<string, ExternalServiceOperation>();
}
