// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Compliance;

/// <summary>
/// Represents the response for a <see cref="ReleaseManyRequest"/>.
/// </summary>
[ProtoContract]
public class ReleaseManyResponse
{
    /// <summary>
    /// Gets or sets the release results, one per item in request order.
    /// </summary>
    [ProtoMember(1)]
    public IList<ReleaseResponse> Results { get; set; } = [];
}
