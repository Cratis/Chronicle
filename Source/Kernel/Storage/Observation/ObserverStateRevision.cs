// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>Opaque compare-and-swap token for an observer snapshot.</summary>
/// <param name="Value">The token value.</param>
public record ObserverStateRevision(Guid Value) : ConceptAs<Guid>(Value)
{
    /// <summary>The observer has no record.</summary>
    public static readonly ObserverStateRevision Absent = new(Guid.Empty);

    /// <summary>The observer has a legacy record with no token.</summary>
    public static readonly ObserverStateRevision Unversioned = new(Guid.AllBitsSet);

    /// <summary>Creates a fresh token for a snapshot save.</summary>
    /// <returns>The proposed token.</returns>
    public static ObserverStateRevision New() => new(Guid.CreateVersion7());

    /// <summary>Decodes the ETag associated with a snapshot.</summary>
    /// <param name="etag">The snapshot ETag.</param>
    /// <returns>The expected revision.</returns>
    public static ObserverStateRevision FromETag(string? etag) => etag switch
    {
        null => Absent,
        "unversioned" => Unversioned,
        _ => new(Guid.ParseExact(etag, "N"))
    };

    /// <summary>Decodes the nullable token on a record that exists.</summary>
    /// <param name="revision">The stored value.</param>
    /// <returns>The revision of the record.</returns>
    public static ObserverStateRevision FromStored(Guid? revision) => revision is Guid value ? new(value) : Unversioned;

    /// <summary>Encodes the revision as the snapshot ETag.</summary>
    /// <returns>The ETag, or null when no record exists.</returns>
    public string? ToETag()
    {
        if (this == Absent) return null;
        return this == Unversioned ? "unversioned" : Value.ToString("N");
    }
}
