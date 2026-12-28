// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Builds the filter for listing collections by name in a form that every MongoDB deployment accepts.
/// </summary>
/// <remarks>
/// MongoDB Atlas Flex and shared tiers only accept a plain string or a regular expression for the name. They refuse an
/// operator document such as <c language="text">$in</c> with "can't get regex from filter doc not a regex".
/// </remarks>
internal static class CollectionNameFilter
{
    /// <summary>
    /// Creates a filter that matches collections with any of the names.
    /// </summary>
    /// <param name="names">The collection names to match exactly.</param>
    /// <returns>The filter document.</returns>
    internal static BsonDocument MatchingAny(params string[] names) =>
        new("name", new BsonRegularExpression($"^({string.Join('|', names.Select(Regex.Escape))})$"));
}
