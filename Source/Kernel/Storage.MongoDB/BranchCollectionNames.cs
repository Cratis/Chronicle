// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.RegularExpressions;
using Cratis.Chronicle.Concepts.Branches;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents the rules by which Chronicle names the MongoDB collections of rehearsals and branches.
/// </summary>
/// <remarks>
/// The read models of a rehearsal or branch live in suffixed collections in the namespace's read-model database.
/// Co-location is what lets a read overlay its origin with <c language="text">$unionWith</c> and
/// <c language="text">$lookup</c>, which cannot cross databases. A rehearsal has an event store database of its own,
/// where its collections keep main's names. A branch has none: its event sequences and every other collection of the
/// namespace - observer state, failed partitions, constraints, jobs - live in suffixed collections in its origin's event
/// store database, the namespace's for a branch of main and the rehearsal's for a branch of a rehearsal. Main has no
/// suffix, so its collections keep the names they have.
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

    /// <summary>
    /// Get the collections of a rehearsal or branch among the collections of a database, by the names main has for them.
    /// </summary>
    /// <param name="names">The names of the collections in the database.</param>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    /// <returns>The names, without the suffix, of the collections carrying exactly this suffix.</returns>
    /// <remarks>
    /// Main's collection names never hold the separator, so a name belongs to the suffix only when what precedes it holds
    /// none either: the collections of a branch of the rehearsal Staging end with the branch's suffix, but are not the
    /// collections of a branch of main with the same identifier.
    /// </remarks>
    public static IEnumerable<string> Owned(IEnumerable<string> names, BranchSuffix suffix)
    {
        var tail = $"{BranchSuffix.Separator}{suffix.Value}";
        foreach (var name in names)
        {
            if (name.Length > tail.Length && name.EndsWith(tail, StringComparison.Ordinal))
            {
                var collection = name[..^tail.Length];
                if (!collection.Contains(BranchSuffix.Separator))
                {
                    yield return collection;
                }
            }
        }
    }

    /// <summary>
    /// Filter collection names the way MongoDB filters a listing on the name of a collection.
    /// </summary>
    /// <param name="names">The names to filter.</param>
    /// <param name="filter">The optional filter, on <c language="text">name</c> only.</param>
    /// <returns>The names that match.</returns>
    /// <exception cref="NotSupportedException">The filter is on something other than the name, or uses an operator other than equality, <c language="text">$regex</c> or <c language="text">$in</c>.</exception>
    public static IEnumerable<string> Matching(IEnumerable<string> names, FilterDefinition<BsonDocument>? filter)
    {
        if (filter is null)
        {
            return names;
        }

        var rendered = filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));
        if (rendered.ElementCount == 0)
        {
            return names;
        }

        if (rendered.ElementCount != 1 || !rendered.Contains("name"))
        {
            throw new NotSupportedException($"Listing the collections of a rehearsal or branch only supports filtering on the name, not '{rendered}'.");
        }

        var condition = rendered["name"];
        return names.Where(name => Matches(name, condition));
    }

    static bool Matches(string name, BsonValue condition) => condition switch
    {
        BsonString value => string.Equals(name, value.Value, StringComparison.Ordinal),
        BsonRegularExpression expression => expression.ToRegex().IsMatch(name),
        BsonDocument { ElementCount: 1 } document when document.Contains("$regex") => document["$regex"] is BsonRegularExpression expression
            ? expression.ToRegex().IsMatch(name)
            : new Regex(document["$regex"].AsString, RegexOptions.None, TimeSpan.FromSeconds(1)).IsMatch(name),
        BsonDocument { ElementCount: 1 } document when document.Contains("$in") => document["$in"].AsBsonArray.Any(value => Matches(name, value)),
        _ => throw new NotSupportedException($"Listing the collections of a rehearsal or branch does not support the name condition '{condition}'.")
    };
}
