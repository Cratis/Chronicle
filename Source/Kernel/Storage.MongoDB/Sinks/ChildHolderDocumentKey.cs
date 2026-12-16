// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// A child holder's composite key with its exact stored BSON identity.
/// </summary>
/// <param name="Parts">The structured key value returned to the caller.</param>
/// <param name="StoredId">The BSON identity used for exact keyed access.</param>
internal sealed record ChildHolderDocumentKey(object Parts, BsonDocument StoredId) : Key(Parts, ArrayIndexers.NoIndexers)
{
    /// <summary>
    /// Compares the BSON identity rather than the reference to the decoded parts.
    /// </summary>
    /// <param name="other">The other document key.</param>
    /// <returns>Whether the keys identify the same document.</returns>
    public bool Equals(ChildHolderDocumentKey? other) => other is not null && StoredId.Equals(other.StoredId);

    /// <inheritdoc/>
    public override int GetHashCode() => StoredId.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() => StoredId.ToString();
}
