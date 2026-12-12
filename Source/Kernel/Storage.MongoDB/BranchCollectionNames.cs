// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents the rules by which Chronicle names the MongoDB collections of rehearsals and branches.
/// </summary>
/// <remarks>
/// A rehearsal's and a branch's read models live in suffixed collections in the namespace's read-model database, and a
/// branch's event sequences in suffixed collections in its origin's event database. Co-location is what lets a read
/// overlay its origin with <c language="text">$unionWith</c> and <c language="text">$lookup</c>, which cannot cross
/// databases. Main has no suffix, so its collections keep the names they have.
/// </remarks>
public static class BranchCollectionNames
{
    /// <summary>
    /// The maximum length, in bytes, MongoDB allows for a namespace: the database name, a dot and the collection name.
    /// </summary>
    const int MaximumNamespaceLengthInBytes = 255;

    /// <summary>
    /// Get the name of the collection a rehearsal or branch keeps its copy of a collection in.
    /// </summary>
    /// <param name="databaseName">The name of the database the collection lives in.</param>
    /// <param name="collectionName">The name of the collection as main has it.</param>
    /// <param name="suffix">The <see cref="BranchSuffix"/>; <see cref="BranchSuffix.None"/> for main.</param>
    /// <returns>The collection name, unchanged for main.</returns>
    /// <exception cref="InvalidCollectionName">The collection name already holds the suffix separator, or the namespace gets too long.</exception>
    public static string For(string databaseName, string collectionName, BranchSuffix suffix)
    {
        if (suffix.IsNone)
        {
            return collectionName;
        }

        if (collectionName.Contains(BranchSuffix.Separator))
        {
            throw new InvalidCollectionName(collectionName, $"it holds '{BranchSuffix.Separator}', which separates a collection from the rehearsal or branch it belongs to");
        }

        var name = suffix.Apply(collectionName);
        var length = Encoding.UTF8.GetByteCount(databaseName) + 1 + Encoding.UTF8.GetByteCount(name);
        return length > MaximumNamespaceLengthInBytes
            ? throw new InvalidCollectionName(name, $"together with database '{databaseName}' it is {length} bytes long and MongoDB allows at most {MaximumNamespaceLengthInBytes}")
            : name;
    }
}
