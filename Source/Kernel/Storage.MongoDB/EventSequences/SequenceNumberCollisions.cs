// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences;

/// <summary>Identifies definitive MongoDB write failures and the event sequence key that caused them.</summary>
internal static class SequenceNumberCollisions
{
    /// <summary>Gets whether the rejected write failed only because the event sequence key already exists.</summary>
    /// <param name="error">The server write failure.</param>
    /// <returns>True for definitive rejections on the event sequence key.</returns>
    internal static bool IsSequenceNumberCollision(MongoException error) => !HasUnknownCommit(error) && error switch
    {
        MongoWriteException { WriteConcernError: null } write => IsSequenceNumberCollision(write.WriteError),
        MongoBulkWriteException<Event> { WriteConcernError: null } bulk =>
            bulk.WriteErrors.Count > 0 && bulk.WriteErrors.All(IsSequenceNumberCollision),
        _ => false
    };

    /// <summary>Gets whether a duplicate key definitively rejected the write.</summary>
    /// <param name="error">The server write failure.</param>
    /// <returns>True when a duplicate key was reported and the outcome is not uncertain.</returns>
    internal static bool IsDefinitiveDuplicateKey(MongoException error) => !HasUnknownCommit(error) && error switch
    {
        MongoWriteException { WriteConcernError: null } write => write.WriteError.Category == ServerErrorCategory.DuplicateKey,
        MongoBulkWriteException<Event> { WriteConcernError: null } bulk =>
            bulk.WriteErrors.Any(write => write.Category == ServerErrorCategory.DuplicateKey),
        _ => false
    };

    static bool HasUnknownCommit(MongoException error) => error.HasErrorLabel("UnknownTransactionCommitResult");

    static bool IsSequenceNumberCollision(WriteError error)
    {
        if (error.Category != ServerErrorCategory.DuplicateKey) return false;

        // Only inspect the text before the duplicate value, which may itself contain arbitrary strings.
        var key = error.Message.IndexOf(" dup key:", StringComparison.Ordinal);
        return key >= 0 && error.Message.AsSpan(0, key).EndsWith(" index: _id_", StringComparison.Ordinal);
    }
}
