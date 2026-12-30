// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Contracts.Security;
using Cratis.Chronicle.Storage.ExternalServices;
using Microsoft.Extensions.DependencyInjection;
using StoredDefinition = Cratis.Chronicle.Concepts.ExternalServices.ExternalServiceDefinition;

namespace Cratis.Chronicle.ExternalServices.for_ExternalService;

[PerFactSpecificationLifecycle]
public class when_registering_operation_headers : given.stored_headers
{
    readonly List<StoredDefinition> _saved = [];
    IExternalServiceDefinitionsStorage _definitions;

    void Establish()
    {
        _operationHeaders["x-operation-replaced"] = "synthetic-operation-before";
        _storage.HasEventStore("store").Returns(true);
        _definitions = _storage.GetEventStore("store").ExternalServices;
        _definitions.Has("service").Returns(true);
        _definitions.Get("service").Returns(_definition);
        _definitions.Save(Arg.Any<StoredDefinition>()).Returns(call =>
        {
            _saved.Add(call.Arg<StoredDefinition>());
            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(false, "https://example.com", "")]
    [InlineData(true, "https://example.com", null)]
    [InlineData(false, "https://EXAMPLE.COM:443/new-path", null)]
    [InlineData(true, "https://EXAMPLE.COM:443/new-path", "")]
    public async Task should_keep_blank_values_and_apply_supplied_headers_at_the_same_address(bool batch, string url, string? blank)
    {
        var result = await Register(batch, Definition("service", url, new Dictionary<string, string>
        {
            ["X-Operation-Set"] = blank!,
            ["x-operation-replaced"] = "synthetic-operation-update",
            ["x-operation-new"] = string.Empty,
            ["x-operation-spaces"] = " "
        }));

        result.IsSuccess.ShouldBeTrue();
        var headers = _saved.Single().Endpoint.Writes!.Operations["upsert"].OperationHeaders;
        headers.Keys.ShouldContainOnly("X-Operation-Set", "x-operation-replaced", "x-operation-new", "x-operation-spaces");
        headers["X-Operation-Set"].ShouldEqual("synthetic-operation-value");
        headers["x-operation-replaced"].ShouldEqual("synthetic-operation-update");
        headers["x-operation-new"].ShouldEqual(string.Empty);
        headers["x-operation-spaces"].ShouldEqual(" ");
    }

    [Theory]
    [InlineData(false, "http://example.com:443", ExternalServiceEndpointType.Http)]
    [InlineData(false, "https://other.example", ExternalServiceEndpointType.Http)]
    [InlineData(false, "https://example.com:444", ExternalServiceEndpointType.Http)]
    [InlineData(false, "https://example.com", ExternalServiceEndpointType.Grpc)]
    [InlineData(false, "not-an-address", ExternalServiceEndpointType.Http)]
    [InlineData(true, "https://other.example", ExternalServiceEndpointType.Http)]
    public async Task should_require_the_header_value_again_when_the_address_changes(bool batch, string url, ExternalServiceEndpointType endpointType)
    {
        var update = Definition("service", url, new Dictionary<string, string> { ["X-Operation-Set"] = string.Empty }, endpointType);
        var earlier = Definition("another-service", "https://example.com", new Dictionary<string, string> { ["x-operation-new"] = "synthetic-new-value" });

        var result = await Register(batch, update, earlier);

        result.IsValid.ShouldBeFalse();
        result.HasExceptions.ShouldBeFalse();
        var message = result.ValidationResults.Single().Message;
        message.ShouldContain("X-Operation-Set");
        message.ShouldContain("upsert");
        message.ShouldNotContain("synthetic-");
        _saved.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_each_value_when_names_differ_only_in_case(bool batch)
    {
        _operationHeaders["X-Operation-Set"] = "synthetic-operation-other-case";

        var result = await Register(batch, Definition("service", "https://example.com", new Dictionary<string, string>
        {
            ["x-operation-set"] = string.Empty,
            ["X-Operation-Set"] = string.Empty
        }));

        result.IsSuccess.ShouldBeTrue();
        var headers = _saved.Single().Endpoint.Writes!.Operations["upsert"].OperationHeaders;
        headers["x-operation-set"].ShouldEqual("synthetic-operation-value");
        headers["X-Operation-Set"].ShouldEqual("synthetic-operation-other-case");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_require_the_value_again_when_the_name_matches_several_stored_headers(bool batch)
    {
        _operationHeaders["X-Operation-Set"] = "synthetic-operation-other-case";

        var result = await Register(batch, Definition("service", "https://example.com", new Dictionary<string, string> { ["X-OPERATION-SET"] = string.Empty }));

        result.IsValid.ShouldBeFalse();
        result.ValidationResults.Single().Message.ShouldContain("X-OPERATION-SET");
        _saved.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("service")]
    [InlineData("another-service")]
    public async Task should_allow_blank_headers_without_a_stored_value(string id)
    {
        var name = id == "service" ? "x-operation-empty" : "x-operation-set";
        var result = await Register(false, Definition(id, "https://other.example", new Dictionary<string, string> { [name] = string.Empty }));

        result.IsSuccess.ShouldBeTrue();
        _saved.Single().Endpoint.Writes!.Operations["upsert"].OperationHeaders[name].ShouldEqual(string.Empty);
    }

    [Fact]
    async Task should_save_supplied_values_without_reading_existing_values()
    {
        var result = await Register(false, Definition("service", "https://other.example", new Dictionary<string, string> { ["x-operation-set"] = " " }));

        result.IsSuccess.ShouldBeTrue();
        _saved.Single().Endpoint.Writes!.Operations["upsert"].OperationHeaders["x-operation-set"].ShouldEqual(" ");
        await _definitions.DidNotReceive().Has("service");
        await _definitions.DidNotReceive().Get("service");
    }

    async Task<CommandResult> Register(bool batch, ExternalServiceDefinition definition, ExternalServiceDefinition? earlier = null)
    {
        if (batch)
        {
            await using var scenario = ChronicleCommandScenario.For<AddExternalServices>();
            scenario.Services.AddSingleton(_storage);
            scenario.Services.AddSingleton(Substitute.For<IExternalServiceSecrets>().PassingThrough());
            return await scenario.Execute(new AddExternalServices("store", earlier is null ? [definition] : [earlier, definition]));
        }

        await using var single = ChronicleCommandScenario.For<AddExternalService>();
        single.Services.AddSingleton(_storage);
        single.Services.AddSingleton(Substitute.For<IExternalServiceSecrets>().PassingThrough());
        return await single.Execute(new AddExternalService(
            "store",
            definition.Id,
            definition.Name,
            definition.Endpoint.Type,
            definition.Endpoint.Http!.Url,
            AuthorizationType.None,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            new Dictionary<string, string>(),
            string.Empty,
            0,
            string.Empty,
            string.Empty,
            string.Empty,
            new Dictionary<string, string>()) { Writes = definition.Endpoint.Writes });
    }

    static ExternalServiceDefinition Definition(string id, string url, IDictionary<string, string> headers, ExternalServiceEndpointType endpointType = ExternalServiceEndpointType.Http) =>
        new()
        {
            Id = id,
            Name = id,
            Endpoint = new()
            {
                Type = endpointType,
                Http = new() { Url = url },
                Writes = new()
                {
                    AllowWrites = true,
                    Operations = new Dictionary<string, ExternalServiceOperation>
                    {
                        ["upsert"] = new()
                        {
                            Method = endpointType == ExternalServiceEndpointType.Http ? "PUT" : "example.Service/Upsert",
                            Route = endpointType == ExternalServiceEndpointType.Http ? "items/{key}" : string.Empty,
                            KeyField = endpointType == ExternalServiceEndpointType.Grpc ? "key" : string.Empty,
                            Headers = headers
                        }
                    }
                }
            }
        };
}
