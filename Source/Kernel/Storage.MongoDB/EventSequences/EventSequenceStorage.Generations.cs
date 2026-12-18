// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Strings;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences;

public partial class EventSequenceStorage
{
    /// <inheritdoc/>
    public async Task<StoredEventGenerations?> GetStoredGenerations(EventSequenceNumber sequenceNumber)
    {
        var stored = await _collection.Find(_ => _.SequenceNumber == sequenceNumber).FirstOrDefaultAsync().ConfigureAwait(false);
        if (stored is null)
        {
            return null;
        }

        var latest = stored.Revisions.LastOrDefault();
        var revisedKey = latest?.EventTypeGeneration.ToString();
        var revisedContent = revisedKey is not null && latest!.Content.TryGetValue(revisedKey, out var document) ? EventContentBson.ToJson(document) : null;

        return new(
            sequenceNumber,
            stored.Type,
            stored.EventSourceId,
            stored.Subject ?? Subject.NotSet,
            stored.AppendedGeneration is { } appended ? new EventTypeGeneration(appended) : null,
            stored.Content.ToDictionary(_ => new EventTypeGeneration(uint.Parse(_.Key)), _ => EventContentBson.ToJson(_.Value)),
            stored.Revisions.Count(),
            ToConcurrencyToken(stored.Content),
            revisedContent is null ? null : latest!.EventTypeGeneration,
            revisedContent)
        {
            DerivedGenerations = stored.DerivedGenerations?.ToDictionary(
                _ => new EventTypeGeneration(uint.Parse(_.Key)),
                _ => new GenerationProvenance(new(_.Value.SourceGeneration), _.Value.SourceIsAppended, new(_.Value.MigrationsVersion))) ?? []
        };
    }

    /// <inheritdoc/>
    public async Task<bool> TryAddGenerations(StoredEventGenerations observed, IEnumerable<GenerationToAdd> generations)
    {
        var additions = generations.ToArray();
        if (observed.EventTypeId == GlobalEventTypes.Redaction || additions.Length == 0 ||
            additions.Select(_ => _.Generation).Distinct().Count() != additions.Length)
        {
            return false;
        }

        var builder = Builders<Event>.Filter;
        var filter = builder.Eq(_ => _.SequenceNumber, observed.SequenceNumber) &
            builder.Eq(_ => _.Type, observed.EventTypeId) & builder.Size(_ => _.Revisions, observed.RevisionCount);
        var contentField = nameof(Event.Content).ToCamelCase();
        var storedContent = FromConcurrencyToken(observed.ConcurrencyToken);
        if (storedContent is null)
        {
            return false;
        }

        foreach (var generation in observed.Content.Keys)
        {
            // Match the stored BSON as read. Rebuilding it from JSON depends on the schema used when it was written.
            if (!storedContent.TryGetValue(generation.Value.ToString(), out var content) || content is not BsonDocument document)
            {
                return false;
            }

            filter &= builder.Eq($"{contentField}.{generation.Value}", document);
        }

        var updates = new List<UpdateDefinition<Event>>();
        foreach (var addition in additions)
        {
            var generation = addition.Generation.Value.ToString();
            filter &= builder.Exists($"{contentField}.{generation}", false);
            var schema = await eventTypesStorage.GetFor(observed.EventTypeId, addition.Generation);
            var provenance = new DerivedGeneration(addition.Provenance.Source.Value, addition.Provenance.SourceIsAppended, addition.Provenance.MigrationsVersion.Value);
            updates.Add(Builders<Event>.Update
                .Set($"{contentField}.{generation}", SerializeContent(addition.Content, schema.Schema))
                .Set($"{nameof(Event.ContentHashes).ToCamelCase()}.{generation}", addition.Hash.Value)
                .Set($"{nameof(Event.DerivedGenerations).ToCamelCase()}.{generation}", provenance.ToBsonDocument()));
        }

        var result = await _collection.UpdateOneAsync(filter, Builders<Event>.Update.Combine(updates)).ConfigureAwait(false);

        return result.ModifiedCount == 1;
    }

    static string ToConcurrencyToken(IDictionary<string, BsonDocument> content) =>
        Convert.ToBase64String(new BsonDocument(content.Select(_ => new BsonElement(_.Key, _.Value))).ToBson());

    static BsonDocument? FromConcurrencyToken(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        try
        {
            return BsonSerializer.Deserialize<BsonDocument>(Convert.FromBase64String(token));
        }
        catch (Exception ex) when (ex is FormatException or BsonSerializationException or EndOfStreamException)
        {
            return null;
        }
    }
}
