// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;
extern alias KernelGrpc;
using Cratis.Arc;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Sequences;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute.Extensions;
using KernelAppendResult = KernelCore::Cratis.Chronicle.EventSequences.AppendResult;
using KernelEventSequence = KernelCore::Cratis.Chronicle.EventSequences.IEventSequence;

namespace Cratis.Chronicle.XUnit.Integration.for_ChronicleOrleansInProcessWebApplicationFactory;

public class when_appending_without_a_caller_while_the_application_requires_authentication_by_default : Specification
{
    given.a_build_only_factory _factory;
    IHost _host;
    KernelEventSequence _eventSequence;
    IEventSequences _eventSequences;
    CommandResult<AppendResponse> _result;

    void Establish()
    {
        _eventSequence = Substitute.For<KernelEventSequence>();
        _eventSequence.ReturnsForAll(Task.FromResult(KernelAppendResult.Success(Guid.NewGuid(), 42UL)));
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<KernelEventSequence>(Arg.Any<string>(), Arg.Any<string>()).Returns(_eventSequence);
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<global::Cratis.Chronicle.Concepts.EventStoreName>()).Returns(true);
        _factory = new(services => services.AddSingleton(TimeProvider.System));
        _host = _factory.BuildHost(services => services
            .Configure<ArcOptions>(_ => _.RequireAuthenticationByDefault = true)
            .AddSingleton(grainFactory)
            .AddSingleton(storage));
        var serviceType = typeof(KernelGrpc::Orleans.Hosting.ChronicleServerSiloBuilderExtensions).Assembly
            .GetTypes()
            .Single(type => type is { IsClass: true, IsAbstract: false } && typeof(IEventSequences).IsAssignableFrom(type));
        _eventSequences = (IEventSequences)ActivatorUtilities.CreateInstance(_host.Services, serviceType);
    }

    async Task Because() => _result = await _eventSequences.Append(new AppendRequest
    {
        EventStore = "some-event-store",
        Namespace = "Default",
        EventSequenceId = "event-log",
        EventSourceId = "some-event-source",
        EventType = new() { Id = "some-event-type", Generation = 1 },
        Content = "{}"
    });

    [Fact] void should_authorize_the_append() => _result.IsAuthorized.ShouldBeTrue();
    [Fact] void should_have_no_validation_failures() => _result.ValidationResults.ShouldBeEmpty();
    [Fact] void should_have_no_execution_exceptions() => _result.ExceptionMessages.ShouldBeEmpty();
    [Fact] void should_append_to_the_event_sequence() => _eventSequence.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(KernelEventSequence.Append)).ShouldEqual(1);

    void Destroy()
    {
        _host?.Dispose();
        _factory?.Dispose();
    }
}
