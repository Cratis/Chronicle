// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Sinks;

/// <summary>
/// Represents the target of a sink that stores state in an external service.
/// </summary>
[ProtoContract]
public class ExternalServiceSinkConfiguration
{
    /// <summary>
    /// Gets or sets the name of the registered external service.
    /// </summary>
    [ProtoMember(1)]
    public string Service { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the operation that creates or replaces an instance.
    /// </summary>
    [ProtoMember(2)]
    public string Upsert { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the operation that removes an instance. Empty means removals are refused.
    /// </summary>
    [ProtoMember(3)]
    public string? Remove { get; set; }

    /// <summary>
    /// Gets or sets the name of the operation that reads an instance back.
    /// </summary>
    [ProtoMember(4)]
    public string? Read { get; set; }

    /// <summary>
    /// Gets or sets whether the state can be replayed.
    /// </summary>
    [ProtoMember(5)]
    public ExternalServiceReplay Replay { get; set; }

    /// <summary>
    /// Gets or sets the further services the same state is written to, in order after the first. A removal goes the other way, the last service first.
    /// </summary>
    [ProtoMember(6)]
    public IList<ExternalServiceSinkTarget> Then { get; set; } = [];
}
