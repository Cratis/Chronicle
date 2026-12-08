// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Compliance;

/// <summary>
/// Represents the request for releasing (decrypting) PII fields in multiple JSON payloads with a shared schema.
/// </summary>
[ProtoContract]
public class ReleaseManyRequest
{
    /// <summary>
    /// Gets or sets the event store name.
    /// </summary>
    [ProtoMember(1)]
    public string EventStore { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the event store namespace.
    /// </summary>
    [ProtoMember(2)]
    public string Namespace { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the shared JSON schema, used to locate compliance-annotated properties.
    /// </summary>
    [ProtoMember(3)]
    public string Schema { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the items to release, in request order. A request may contain at most 1000 items.
    /// </summary>
    [ProtoMember(4)]
    public IList<ReleaseManyItem> Items { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether unavailable protected values must fail the release of an item.
    /// Defaults to best-effort release.
    /// </summary>
    [ProtoMember(5)]
    public bool Strict { get; set; }
}
