// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.ReadModels;

/// <summary>
/// Represents the response for getting all instances of a read model.
/// </summary>
[ProtoContract]
public class GetAllInstancesResponse
{
    /// <summary>
    /// Gets or sets the collection of instances as JSON strings.
    /// </summary>
    [ProtoMember(1, IsRequired = true)]
    public IList<string> Instances { get; set; } = [];

    /// <summary>
    /// Gets or sets the total number of processed events.
    /// </summary>
    [ProtoMember(2)]
    public ulong ProcessedEventsCount { get; set; }

    /// <summary>
    /// Gets or sets whether the kernel ran the compliance release pass for each row in <see cref="Instances"/>, in the same order.
    /// A missing status or <see langword="false"/> leaves release to the client.
    /// </summary>
    [ProtoMember(3)]
    public IList<bool> ReleasedByKernel { get; set; } = [];
}
