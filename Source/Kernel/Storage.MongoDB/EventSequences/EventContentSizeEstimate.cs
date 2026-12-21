// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Estimates the stored payload size without serializing BSON or converting content to JSON.
/// </summary>
internal static class EventContentSizeEstimate
{
    const int ContainerBytes = 5;
    const int ElementBytes = 8;
    const int ScalarBytes = 16;

    /// <summary>
    /// Estimates bytes across every stored generation and revision, excluding event metadata.
    /// </summary>
    /// <param name="event">The stored event.</param>
    /// <returns>The estimated payload bytes.</returns>
    internal static long Estimate(Event @event)
    {
        var bytes = EstimateContent(@event.Content);
        foreach (var revision in @event.Revisions)
        {
            bytes += EstimateContent(revision.Content);
        }
        return bytes;
    }

    static long EstimateContent(IDictionary<string, BsonDocument> content)
    {
        var bytes = (long)ContainerBytes;
        foreach (var (generation, document) in content)
        {
            bytes += ElementBytes + StringBytes(generation) + EstimateDocument(document);
        }
        return bytes;
    }

    static long EstimateDocument(BsonDocument document)
    {
        var bytes = (long)ContainerBytes;
        foreach (var element in document)
        {
            bytes += ElementBytes + StringBytes(element.Name) + EstimateValue(element.Value);
        }
        return bytes;
    }

    static long EstimateArray(BsonArray array)
    {
        var bytes = (long)ContainerBytes;
        foreach (var value in array)
        {
            bytes += ElementBytes + EstimateValue(value);
        }
        return bytes;
    }

    static long EstimateValue(BsonValue value) => value switch
    {
        BsonDocument document => EstimateDocument(document),
        BsonArray array => EstimateArray(array),
        BsonJavaScriptWithScope script => StringBytes(script.Code) + EstimateDocument(script.Scope),
        _ => EstimateScalar(value)
    };

    static long EstimateScalar(BsonValue value) => value switch
    {
        BsonString text => StringBytes(text.Value),
        BsonBinaryData binary => binary.Bytes.LongLength,
        BsonJavaScript script => StringBytes(script.Code),
        BsonRegularExpression regex => StringBytes(regex.Pattern) + StringBytes(regex.Options),
        BsonSymbol symbol => StringBytes(symbol.Name),
        _ => ScalarBytes
    };

    /// <summary>
    /// Estimates string storage from UTF-16 length rather than encoding the string.
    /// </summary>
    /// <param name="text">The stored string.</param>
    /// <returns>The estimated bytes.</returns>
    static long StringBytes(string text) => (long)text.Length * sizeof(char);
}
