// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.EventStoreSubscriptions;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Registrations;

namespace Cratis.Chronicle.Specs.for_EventStore.when_registering_external_event_store_subscriptions;

public class and_an_audience_is_configured_for_the_store : Specification
{
    readonly Dictionary<string, string[]> _audiences = [];
    EventStore _store;

    void Establish()
    {
        var registry = RegisteredEventTypesForSpecifications.Create((typeof(Requested), new("requested", 1)), (typeof(Reported), new("reported", 1)));
        var subscriptions = Substitute.For<IEventStoreSubscriptions>();
        subscriptions.Subscribe(Arg.Any<EventStoreSubscriptionId>(), Arg.Any<string>(), Arg.Any<Action<IEventStoreSubscriptionBuilder>>())
            .Returns(call =>
            {
                var store = call.Arg<string>();
                var builder = new EventStoreSubscriptionBuilder(registry, call.Arg<EventStoreSubscriptionId>(), store);
                call.Arg<Action<IEventStoreSubscriptionBuilder>>()(builder);
                _audiences[store] = [.. builder.Build().NamedTags.Where(tag => tag.Name.Value == WellKnownTags.Audience).Select(tag => tag.Value)];
                return Task.CompletedTask;
            });
        var projections = Substitute.For<IProjections>();
        projections.GetExternalEventStoreSubscriptions().Returns([]);
        var discovered = Substitute.For<IClientArtifactsProvider>();
        discovered.Reactors.Returns([typeof(LobbyReactor), typeof(IdentityReactor)]);
        discovered.Reducers.Returns([]);
        var artifacts = new ExplicitArtifacts()
            .RegisterReactor<LobbyReactor>(ReactorRegistrationOptions.FromEventStore("lobby"))
            .RegisterReactor<IdentityReactor>(ReactorRegistrationOptions.FromEventStore("identity"))
            .CreateSnapshot().ApplyTo(discovered);
        var reactors = Substitute.For<IReactors>();
        foreach (var type in artifacts.Reactors)
        {
            var handler = Substitute.For<IReactorHandler>();
            handler.ReactorType.Returns(type);
            var handledEventTypes = ReactorInvoker.GetEventTypesFor(registry, type);
            handler.EventTypes.Returns(handledEventTypes);
            reactors.GetHandlerFor(type).Returns(handler);
        }

        var options = new ChronicleOptions();
        options.Audiences["lobby"] = [" studio ", "direct.team", ""];
        _store = (EventStore)RuntimeHelpers.GetUninitializedObject(typeof(EventStore));
        Set("_eventStoreName", new EventStoreName("current"));
        Set("_chronicleOptions", options);
        Set("_clientArtifactsProvider", artifacts);
        Set("_contributions", ImplicitSubscriptionContributionsForSpecifications.CreateUnsupported());
        Set("<EventTypes>k__BackingField", registry);
        Set("<Reactors>k__BackingField", reactors);
        Set("<Reducers>k__BackingField", Substitute.For<IReducers>());
        Set("<Projections>k__BackingField", projections);
        Set("<Subscriptions>k__BackingField", subscriptions);
    }

    async Task Because() => await (Task)typeof(EventStore).GetMethod("RegisterExternalEventStoreSubscriptionsAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_store, [])!;

    [Fact] void should_filter_the_store_on_its_audiences() => _audiences["lobby"].ShouldContainOnly("studio", "direct.team");
    [Fact] void should_leave_a_store_without_an_audience_unfiltered() => _audiences["identity"].ShouldBeEmpty();

    void Set(string field, object value) => typeof(EventStore).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_store, value);

    public record Requested;
    public record Reported;
    public class LobbyReactor : IReactor
    {
        public Task Handle(Requested @event) => Task.CompletedTask;
    }
    public class IdentityReactor : IReactor
    {
        public Task Handle(Reported @event) => Task.CompletedTask;
    }
}
