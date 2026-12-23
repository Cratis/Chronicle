// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents which of a collection and the collection a promotion claims exist.
/// </summary>
/// <param name="PromotingExists">Whether the claimed collection was found. An exactly-once write only looks for it when the described collection is missing.</param>
/// <param name="PrimaryExists">Whether the described collection exists.</param>
/// <param name="PrimaryId">The UUID of the described collection; <see cref="BsonNull"/> when the server returns none.</param>
sealed record CollectionState(bool PromotingExists, bool PrimaryExists, BsonValue? PrimaryId)
{
    /// <summary>
    /// Gets whether a promotion is in progress: only the window between renaming the primary aside and renaming the
    /// rebuilt collection into place. A promoting collection next to an existing primary is a leftover of a
    /// promotion that never finished.
    /// </summary>
    public bool IsPromotionInProgress => !PrimaryExists && PromotingExists;
}
