// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.ExternalServices;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.given;

public class a_read_model_stored_in_an_external_service : a_read_models_manager
{
    protected IExternalServiceDefinitionsStorage _externalServices;

    protected virtual IEnumerable<ExternalServiceDefinition> RegisteredServices => [Customers(allowWrites: true)];

    protected virtual ExternalServiceSinkConfiguration Target => new("CustomersApi", "Put", "Delete", "Get");

    protected ReadModelDefinition ReadModel => DefinitionFor("customers", "Customers") with
    {
        ObserverType = ReadModelObserverType.Projection,
        ObserverIdentifier = "customers",
        Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: Target),
        Schemas = new Dictionary<ReadModelGeneration, Schemas.JsonSchema> { [ReadModelGeneration.First] = Schemas.JsonSchema.FromJson("{\"type\":\"object\",\"properties\":{\"Name\":{\"type\":\"string\"}}}") }
    };

    void Establish()
    {
        _externalServices = Substitute.For<IExternalServiceDefinitionsStorage>();
        _externalServices.GetAll().Returns(_ => Task.FromResult<IEnumerable<ExternalServiceDefinition>>(RegisteredServices));
        _eventStoreStorage.ExternalServices.Returns(_externalServices);
    }

    protected static ExternalServiceDefinition Customers(bool allowWrites) => new(
        "customers-api",
        "CustomersApi",
        new(
            ExternalServiceEndpointType.Http,
            new("https://customers.example", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
            Writes: new(
                allowWrites,
                new Dictionary<string, ExternalServiceOperation>
                {
                    ["Put"] = new(ExternalServiceOperationRole.Upsert, "PUT", "/customers/{key}"),
                    ["Delete"] = new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}"),
                    ["Get"] = new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")
                })));
}
