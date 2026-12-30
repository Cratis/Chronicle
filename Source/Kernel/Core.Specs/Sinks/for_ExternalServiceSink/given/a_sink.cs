// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.given;

public class a_sink : Specification
{
    protected const string Store = "store";
    protected const string Tenant = "tenant";
    protected const string Service = "CustomersApi";

    protected recording_transport _transport;
    protected ExternalServiceSink _sink;
    protected ReadModelDefinition _definition;
    protected ExternalServiceSinkConfiguration _configuration;
    protected ExternalServiceEchoBreaker _breaker;

    protected virtual ExternalServiceReplay Replay => ExternalServiceReplay.Allowed;

    protected virtual string UpsertVerb => "PUT";

    protected virtual string? Remove => "DeleteCustomer";

    void Establish()
    {
        _transport = new();
        _breaker = new();
        _configuration = new(Service, "PutCustomer", Remove, "GetCustomer", Replay);
        var schema = JsonSchema.FromJson("{\"type\":\"object\",\"properties\":{\"Name\":{\"type\":\"string\"},\"Age\":{\"type\":\"integer\"}}}");
        _definition = new(
            "customers",
            "customers",
            "Customers",
            ReadModelOwner.None,
            ReadModelSource.Unknown,
            ReadModelObserverType.Projection,
            "customers-observer",
            new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: _configuration),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);

        _sink = CreateSink(_definition, _configuration, _transport, _breaker);
    }

    protected ExternalServiceSink CreateSink(JsonSchema schema, recording_transport transport) =>
        CreateSink(_definition with { Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema } }, _configuration, transport, new());

    protected static IChangeset<AppendedEvent, ExpandoObject> Fold(string name, long age, ulong number, IEnumerable<Causation>? causation = null)
    {
        var next = new ExpandoObject();
        ((IDictionary<string, object?>)next)["Name"] = name;
        ((IDictionary<string, object?>)next)["Age"] = age;
        return Fold(next, number, causation);
    }

    protected static IChangeset<AppendedEvent, ExpandoObject> Fold(ExpandoObject next, ulong number, IEnumerable<Causation>? causation = null)
    {
        var context = EventContext.From("store", "tenant", new("Source", EventTypeGeneration.First), EventSourceType.Default, "key", EventStreamType.All, EventStreamId.Default, number, Guid.Parse("00000000-0000-0000-0000-000000000001"), null, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), "someone") with
        {
            CausedBy = Identity.System,
            Causation = causation ?? []
        };
        var comparer = new ObjectComparer();
        var initial = new ExpandoObject();
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(comparer, new AppendedEvent(context, new ExpandoObject()), initial);
        comparer.Compare(initial, next, out var differences);
        changeset.ReplaceState(next, differences);
        return changeset;
    }

    protected static IEnumerable<Causation> CapturedFrom(string service) =>
    [
        new(DateTimeOffset.UtcNow, new("capture"), new Dictionary<string, string> { ["captureName"] = "customers", ["externalService"] = service, ["route"] = "/customers" })
    ];

    static ExternalServiceSink CreateSink(ReadModelDefinition definition, ExternalServiceSinkConfiguration configuration, recording_transport transport, ExternalServiceEchoBreaker breaker)
    {
        var service = new ExternalServiceDefinition(
            "customers-api",
            Service,
            new(
                ExternalServiceEndpointType.Http,
                new("https://customers.example", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                Writes: new(
                    true,
                    new Dictionary<string, ExternalServiceOperation>
                    {
                        ["PutCustomer"] = new(ExternalServiceOperationRole.Upsert, UpsertVerb, "/customers/{key}"),
                        ["DeleteCustomer"] = new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}"),
                        ["GetCustomer"] = new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")
                    })));
        var transports = Substitute.For<IExternalServiceTransports>();
        transports.Find(Arg.Any<EventStoreName>(), Arg.Any<ExternalServiceName>()).Returns(service);
        transports.Create(Arg.Any<EventStoreName>(), Arg.Any<ExternalServiceDefinition>()).Returns(transport);
        return new(Store, Tenant, definition, configuration, transports, new ExpandoObjectConverter(new TypeFormats()), breaker);
    }
}
