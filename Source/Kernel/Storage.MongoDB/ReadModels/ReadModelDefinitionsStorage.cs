// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections;

/// <summary>
/// Represents a <see cref="IReadModelDefinitionsStorage"/> for projection definitions in MongoDB.
/// </summary>
/// <param name="eventStoreDatabase">The <see cref="IEventStoreDatabase"/>.</param>
public class ReadModelDefinitionsStorage(
    IEventStoreDatabase eventStoreDatabase) : IReadModelDefinitionsStorage
{
    IMongoCollection<ReadModel> Collection => eventStoreDatabase.GetCollection<ReadModel>(WellKnownCollectionNames.ReadModelDefinitions);

    /// <inheritdoc/>
    public async Task<IEnumerable<ReadModelDefinition>> GetAll()
    {
        var filter = Builders<ReadModel>.Filter.Empty;

        // Retention decides from these definitions whether a collection can be dropped, so they are never read from a
        // secondary that lags behind.
        var readModels = await Collection.WithReadPreference(ReadPreference.Primary).Find(filter).ToListAsync();
        var readModelDefinitions = new List<ReadModelDefinition>();
        foreach (var readModel in readModels)
        {
            readModelDefinitions.Add(await CreateDefinitionFrom(readModel));
        }

        return readModelDefinitions;
    }

    /// <inheritdoc/>
    public Task Delete(ReadModelIdentifier identifier) =>
        Collection.DeleteOneAsync(rm => rm.Id == identifier.Value);

    /// <inheritdoc/>
    public async Task<ReadModelDefinition> Get(ReadModelIdentifier identifier)
    {
        var readModel = await Collection.Find(rm => rm.Id == identifier.Value).SingleAsync();
        return await CreateDefinitionFrom(readModel);
    }

    /// <inheritdoc/>
    public async Task<ReadModelDefinition?> FindOrDefault(ReadModelIdentifier identifier)
    {
        var readModel = await Collection.Find(rm => rm.Id == identifier.Value).SingleOrDefaultAsync();
        return readModel is null ? null : await CreateDefinitionFrom(readModel);
    }

    /// <inheritdoc/>
    public Task<bool> Has(ReadModelIdentifier identifier) =>
        Collection.Find(rm => rm.Id == identifier.Value).AnyAsync();

    /// <inheritdoc/>
    public Task Save(ReadModelDefinition definition)
    {
        var readModel = new ReadModel(
            definition.Identifier,
            definition.ContainerName,
            definition.DisplayName,
            definition.Owner,
            definition.Source,
            definition.ObserverType,
            definition.ObserverIdentifier,
            definition.Sink,
            definition.Schemas.ToDictionary(_ => _.Key.ToString(), _ => _.Value.ToSchemaDocument()),
            definition.Indexes.Select(index => index.Properties[0].Path.Path).ToArray())
        {
            IndexDefinitions = ReadModelIndexesBson.Serialize(definition.Indexes),
            TimesOfDay = definition.TimesOfDay
        };
        return Collection.ReplaceOneAsync(rm => rm.Id == readModel.Id, readModel, new ReplaceOptions { IsUpsert = true });
    }

    async Task<ReadModelDefinition> CreateDefinitionFrom(ReadModel readModel)
    {
        Dictionary<ReadModelGeneration, JsonSchema> schemas = new();
        foreach (var (key, schema) in readModel.Schemas)
        {
            var generation = (ReadModelGeneration)key;
            schemas[generation] = await JsonSchema.FromJsonAsync(schema.ToSchemaJson());
        }
        return new(
            readModel.Id,
            readModel.ContainerName,
            readModel.DisplayName,
            readModel.Owner,
            readModel.Source,
            readModel.ObserverType,
            readModel.ObserverIdentifier,
            readModel.Sink,
            schemas,
            readModel.IndexDefinitions.Count > 0 ? ReadModelIndexesBson.Deserialize(readModel.IndexDefinitions) : readModel.Indexes.Select(path => new IndexDefinition(path)).ToArray())
        {
            TimesOfDay = readModel.TimesOfDay
        };
    }
}
