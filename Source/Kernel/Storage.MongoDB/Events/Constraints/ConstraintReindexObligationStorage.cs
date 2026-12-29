// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Storage.Events.Constraints;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Events.Constraints;

/// <summary>
/// Stores the constraint index rebuilds an event store owes, one document per obligation.
/// </summary>
/// <param name="obligations">The collection holding the obligations.</param>
public class ConstraintReindexObligationStorage(IMongoCollection<BsonDocument> obligations) : IConstraintReindexObligationStorage
{
    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<ConstraintReindexObligation>> GetAll()
    {
        var documents = await obligations.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
        return [.. documents.Select(FromDocument)];
    }

    /// <inheritdoc/>
    public async Task Save(ConstraintReindexObligation obligation)
    {
        var document = new BsonDocument
        {
            { "_id", IdFor(obligation.Id) },
            { "constraints", new BsonArray(obligation.Constraints.Select(_ => _.Value)) },
            { "previous", new BsonArray(obligation.Previous.Select(_ => new StoredConstraintDefinition(_.Name.Value, _.Name.Value, 1, _).ToBsonDocument())) },
            { "covered", new BsonArray(obligation.Covered.Select(ToBson)) },
            { "created", obligation.Created.UtcDateTime }
        };
        await obligations.ReplaceOneAsync(new BsonDocument("_id", document["_id"]), document, new ReplaceOptions { IsUpsert = true });
    }

    /// <inheritdoc/>
    public Task Remove(ConstraintReindexObligationId id) => obligations.DeleteOneAsync(new BsonDocument("_id", IdFor(id)));

    static string IdFor(ConstraintReindexObligationId id) => id.Value.ToString();

    static BsonDocument ToBson(ConstraintIndexTarget target) => new()
    {
        { "namespace", target.Namespace.Value },
        { "eventSequenceId", target.EventSequenceId.Value },
        { "constraint", target.Constraint.Value }
    };

    static ConstraintReindexObligation FromDocument(BsonDocument document) => new(
        Guid.Parse(document["_id"].AsString),
        [.. document["constraints"].AsBsonArray.Select(_ => new ConstraintName(_.AsString))],
        [.. document["previous"].AsBsonArray.Select(_ => BsonSerializer.Deserialize<StoredConstraintDefinition>(_.AsBsonDocument).Definition)],
        [.. document["covered"].AsBsonArray.Select(_ => new ConstraintIndexTarget(_["namespace"].AsString, _["eventSequenceId"].AsString, _["constraint"].AsString))],
        new DateTimeOffset(document["created"].ToUniversalTime()));
}
