// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Projections;

/// <summary>
/// Represents the from definition of a projection.
/// </summary>
[ProtoContract]
public class FromDefinition
{
    /// <summary>
    /// Gets or sets the properties and expressions for each property.
    /// </summary>
    [ProtoMember(1, IsRequired = true)]
    public IDictionary<string, string> Properties { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets the key expression, represents the key to use for identifying the model instance.
    /// </summary>
    [ProtoMember(2)]
    public string Key { get; set; }

    /// <summary>
    /// Gets or sets the optional parent key expression, typically used in child relationships for identifying parent read model.
    /// </summary>
    [ProtoMember(3)]
    public string? ParentKey { get; set; }

    /// <summary>
    /// Gets or sets whether this handler applies only to an existing, initialized read model instance.
    /// A miss is discarded permanently and never creates the instance.
    /// </summary>
    /// <remarks>Kernels that predate this flag ignore it and may create an instance on a miss.</remarks>
    [ProtoMember(4)]
    public bool UpdateOnly { get; set; }
}
