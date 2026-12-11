// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Events;

/// <summary>
/// Represents a reference to a branch: its name and the identifier the application supplied.
/// </summary>
[ProtoContract]
public class BranchReference
{
    /// <summary>
    /// Gets or sets the name of the branch.
    /// </summary>
    [ProtoMember(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the identifier of the branch.
    /// </summary>
    [ProtoMember(2)]
    public string Id { get; set; } = string.Empty;
}
