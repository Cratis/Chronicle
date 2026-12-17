// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.for_EventStore.when_preparing_for_registration.given;

namespace Cratis.Chronicle.Projections.for_Projections.when_using_registered_source_metadata;

public class and_fluent_projections_use_events_from_their_own_store : an_explicit_store
{
    void Establish()
    {
        _options.ExplicitArtifacts.RegisterEventType<LocalEvent>()
            .RegisterProjection<CallbackModel>(projection => projection.From<LocalEvent>());
        _artifacts.Projections.Returns([typeof(LocalProjection)]);
        _activator.ActivateNonDisposable<IProjectionFor<DiscoveredModel>>(typeof(LocalProjection)).Returns(new LocalProjection());
        _store = CreateStore();
    }

    async Task Because() => await _store.DiscoverAll();

    [Theory]
    [InlineData(typeof(CallbackModel))]
    [InlineData(typeof(LocalProjection))]
    public void should_observe_the_event_log(Type registration) => ((Projections)_store.Projections).Definitions
        .Single(definition => definition.Identifier == registration.FullName).EventSequenceId.ShouldEqual(EventSequenceId.Log.Value);

    [EventType, EventStore("current")]
    public record LocalEvent(string Name);

    public record CallbackModel(string Name);

    public record DiscoveredModel(string Name);

    public class LocalProjection : IProjectionFor<DiscoveredModel>
    {
        /// <inheritdoc/>
        public void Define(IProjectionBuilderFor<DiscoveredModel> builder) => builder.From<LocalEvent>();
    }
}
