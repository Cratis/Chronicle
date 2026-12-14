// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ExternalServices;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class a_grpc_external_service : Specification
{
    readonly EventStoreName _eventStore = "orders";
    readonly JsonObject _item = new() { ["maker_name"] = "ME RPM" };
    IGrpcCaptureSourceReader _grpc;
    IExternalServiceHttpClientFactory _factory;
    ExternalServiceDefinition _service;
    IEnumerable<JsonObject> _result;

    void Establish()
    {
        _service = new("spectrum", "Spectrum", new ExternalServiceEndpoint(ExternalServiceEndpointType.Grpc, new HttpEndpointConfiguration("http://spectrum:50051", ExternalServiceAuthorization.None, new Dictionary<string, string>())));
        var storage = Substitute.For<IStorage>();
        var store = Substitute.For<IEventStoreStorage>();
        var services = Substitute.For<IExternalServiceDefinitionsStorage>();
        storage.GetEventStore(_eventStore).Returns(store);
        store.ExternalServices.Returns(services);
        services.GetAll().Returns([_service]);
        _grpc = Substitute.For<IGrpcCaptureSourceReader>();
        _grpc.Read(_eventStore, _service, "spectrum.Parameters/FindParametersStream").Returns([_item]);
        _factory = Substitute.For<IExternalServiceHttpClientFactory>();
        _reader = new(storage, _factory, _grpc, Options.Create(new ChronicleOptions()));
    }

    ApiCaptureSourceReader _reader;

    async Task Because() => _result = await _reader.Read(_eventStore, new SourceDefinition(SourceType.Api, Api: "Spectrum", Route: "spectrum.Parameters/FindParametersStream"));

    [Fact] void should_return_what_the_grpc_reader_read() => _result.Single().ShouldEqual(_item);
    [Fact] void should_not_create_an_http_client() => _factory.DidNotReceive().Create(Arg.Any<ExternalServiceDefinition>());
}
