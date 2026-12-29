// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.given;

/// <summary>
/// A sink that writes to a directory first and to a mailbox that depends on it second.
/// </summary>
public class a_sink_for_two_services : a_sink
{
    protected recording_transport _second;
    protected List<string> _log;

    protected virtual JsonSchema Schema => _definition.Schemas[ReadModelGeneration.First];

    void Establish()
    {
        _log = [];
        _transport.Name = "directory";
        _transport.Log = _log;
        _second = new() { Name = "mailbox", Log = _log };
        var configuration = new ExternalServiceSinkConfiguration(
            Service,
            "PutCustomer",
            "DeleteCustomer",
            "GetCustomer",
            Replay: ExternalServiceReplay.Allowed,
            Then: [new("MailboxApi", "PutCustomer", "DeleteCustomer", "GetCustomer")]);

        static ExternalServiceDefinition ServiceFor(string name) => new(
            name,
            name,
            new(
                ExternalServiceEndpointType.Http,
                new("https://customers.example", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                Writes: new(
                    true,
                    new Dictionary<string, ExternalServiceOperation>
                    {
                        ["PutCustomer"] = new(ExternalServiceOperationRole.Upsert, "PUT", "/customers/{key}"),
                        ["DeleteCustomer"] = new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}"),
                        ["GetCustomer"] = new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")
                    })));

        var transports = Substitute.For<IExternalServiceTransports>();
        transports.Find(Arg.Any<EventStoreName>(), Arg.Any<ExternalServiceName>()).Returns(_ => Task.FromResult(ServiceFor(_.Arg<ExternalServiceName>().Value)));
        transports.Create(Arg.Any<EventStoreName>(), Arg.Any<ExternalServiceDefinition>()).Returns(_ => _.Arg<ExternalServiceDefinition>().Name.Value == "MailboxApi" ? _second : _transport);
        _definition = _definition with
        {
            Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = Schema },
            Sink = _definition.Sink with { ExternalService = configuration }
        };
        _sink = new(Store, Tenant, _definition, configuration, transports, new ExpandoObjectConverter(new TypeFormats()), _breaker);
    }
}
