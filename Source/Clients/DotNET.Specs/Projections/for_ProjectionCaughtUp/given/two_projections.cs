// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.for_ProjectionCaughtUp.given;

public class two_projections : for_Projections.given.all_dependencies
{
    protected IProjections _projections;
    protected IObservers _observers;

    async Task Establish()
    {
        _eventStore.Name.Returns((EventStoreName)"test-store");
        _eventStore.Namespace.Returns((EventStoreNamespaceName)"test-namespace");
        _observers = Substitute.For<IObservers>();
        var services = Substitute.For<IServices>();
        services.Observers.Returns(_observers);
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        ((IChronicleServicesAccessor)connection).Services.Returns(services);
        _eventStore.Connection.Returns(connection);

        _clientArtifacts.Projections.Returns([typeof(InboxProjection), typeof(LogProjection)]);
        _artifactsActivator.ActivateNonDisposable<IProjectionFor<InboxModel>>(typeof(InboxProjection)).Returns(new InboxProjection());
        _artifactsActivator.ActivateNonDisposable<IProjectionFor<LogModel>>(typeof(LogProjection)).Returns(new LogProjection());

        var projections = new Projections(
            _eventStore,
            _eventTypes,
            _clientArtifacts,
            _namingPolicy,
            _artifactsActivator,
            _jsonSerializerOptions,
            NullLogger<Projections>.Instance);
        await projections.Discover();
        _projections = projections;
    }

    public record InboxModel(string Id);

    public record LogModel(string Id);

    [Projection("inbox-projection")]
    public class InboxProjection : IProjectionFor<InboxModel>
    {
        public void Define(IProjectionBuilderFor<InboxModel> builder) => builder.FromEventSequence("chosen-sequence");
    }

    [Projection("log-projection")]
    public class LogProjection : IProjectionFor<LogModel>
    {
        public void Define(IProjectionBuilderFor<LogModel> builder)
        {
        }
    }
}
