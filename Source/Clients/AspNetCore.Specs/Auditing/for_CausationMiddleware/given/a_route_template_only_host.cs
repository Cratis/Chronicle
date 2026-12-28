// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.AspNetCore.Auditing.for_CausationMiddleware.given;

public class a_route_template_only_host : Specification
{
    protected const string Template = "/customers/{email}";

    protected IDictionary<string, string> _causationProperties;
    protected HttpResponseMessage _response;
    WebApplication _app;
    HttpClient _http;

    protected async Task StartHost(bool automatic)
    {
        var causationManager = Substitute.For<ICausationManager>();
        causationManager
            .When(_ => _.Add(CausationMiddleware.CausationType, Arg.Any<IDictionary<string, string>>()))
            .Do(callInfo => _causationProperties = callInfo.Arg<IDictionary<string, string>>());

        var store = Substitute.For<IEventStore>();
        store.Name.Returns((EventStoreName)"store");
        store.Namespace.Returns(EventStoreNamespaceName.Default);
        store.UnitOfWorkManager.Returns(new UnitOfWorkManager(store));
        store.GetEventSequence(EventSequenceId.Log).Returns(Substitute.For<IEventSequence>());

        var client = Substitute.For<IChronicleClient>();
        client.Options.Returns(new ChronicleOptions());
        client.CausationManager.Returns(causationManager);
        client.GetEventStore(Arg.Any<EventStoreName>(), null).Returns(store);
        client.GetEventStore(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>()).Returns(store);

        var resolver = Substitute.For<IEventStoreNamespaceResolver>();
        resolver.Resolve().Returns(EventStoreNamespaceName.Default);
        var artifacts = Substitute.For<IClientArtifactsProvider>();
        artifacts.OccurrenceHandlers.Returns([]);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddCratisChronicle(options =>
        {
            options.EventStore = "store";
            options.UseAutomaticMiddleware = automatic;
            options.CausationRequestDetails = CausationRequestDetails.RouteTemplateOnly;
        });
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton(resolver);
        builder.Services.AddSingleton(client);
        builder.Services.AddSingleton(artifacts);
        _app = builder.Build();
        _app.UseRouting();
        _app.UseCratisChronicle();
        _app.MapGet(Template, () => "customer");
        await _app.StartAsync();
        _http = _app.GetTestClient();
    }

    protected async Task SendRequestWithPersonalData()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/customers/jane@example.com?email=jane@example.com");
        request.Headers.Add("Origin", "https://example.com");
        request.Headers.Add("Referer", "https://example.com/customers/jane@example.com");
        _response = await _http.SendAsync(request);
    }

    async Task Destroy()
    {
        _response?.Dispose();
        _http?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
    }
}
