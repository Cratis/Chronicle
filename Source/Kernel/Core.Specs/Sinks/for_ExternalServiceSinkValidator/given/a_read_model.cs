// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.given;

public class a_read_model : Specification
{
    protected ExternalServiceSinkConfiguration _configuration = new("CustomersApi", "Put", "Delete", "Get");
    protected string _schema = "{\"type\":\"object\",\"properties\":{\"Name\":{\"type\":\"string\"}}}";

    protected ReadModelDefinition ReadModel => new(
        "customers",
        "customers",
        "Customers",
        ReadModelOwner.None,
        ReadModelSource.Unknown,
        ReadModelObserverType.Projection,
        "customers-observer",
        new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: _configuration),
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromJson(_schema) },
        []);

    protected static ExternalServiceDefinition Http(bool allowWrites = true, params (string Name, ExternalServiceOperation Operation)[] operations) => new(
        "customers-api",
        "CustomersApi",
        new(
            ExternalServiceEndpointType.Http,
            new("https://customers.example", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
            Writes: new(allowWrites, operations.ToDictionary(_ => _.Name, _ => _.Operation))));

    protected static ExternalServiceDefinition CompleteHttp(bool allowWrites = true) => Http(
        allowWrites,
        ("Put", new(ExternalServiceOperationRole.Upsert, "PUT", "/customers/{key}")),
        ("Delete", new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}")),
        ("Get", new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")));

    protected static Exception? Refusal(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }
}
