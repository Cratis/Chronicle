// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Microsoft.Extensions.Logging.Abstractions;
using ReadModelPrimaryIsChanging = Cratis.Chronicle.Storage.MongoDB.Sinks.ReadModelPrimaryIsChanging;

namespace Cratis.Chronicle.Services.ReadModels.for_MaterializedReadModels.when_observing_instances;

public class and_the_primary_is_being_promoted_while_counting : for_ReadModels.given.all_dependencies
{
    readonly ReplaySubject<IEnumerable<ExpandoObject>> _source = new();
    readonly List<ObserveInstancesResponse> _responses = [];
    readonly TaskCompletionSource _outcome = new();
    Exception? _error;
    IDisposable _subscription;

    void Establish()
    {
        _sink.ObserveInstances(Arg.Any<ReadModelContainerName?>(), 0, 10).Returns(_source);
        _sink.GetInstances(Arg.Any<ReadModelContainerName?>(), 0, 10).Returns(
            _ => Task.FromException<ReadModelInstances>(new ReadModelPrimaryIsChanging(_readModelDefinition.ContainerName)),
            _ => Task.FromResult(new ReadModelInstances([new ExpandoObject()], 1)));
    }

    async Task Because()
    {
        var service = new MaterializedReadModels(_grainFactory, _readBindings, _complianceHelper, NullLogger<MaterializedReadModels>.Instance, NamespaceCasingContext.Create());
        _subscription = service.ObserveInstances(new()
        {
            EventStore = "test-store",
            Namespace = "test-namespace",
            ReadModel = _readModelDefinition.Identifier,
            PageSize = 10
        }).Subscribe(
            response =>
            {
                _responses.Add(response);
                _outcome.TrySetResult();
            },
            error =>
            {
                _error = error;
                _outcome.TrySetResult();
            });

        // The page read during the promotion, followed by the page the rename triggers.
        _source.OnNext([]);
        _source.OnNext([new ExpandoObject()]);
        await _outcome.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    void Destroy()
    {
        _subscription?.Dispose();
        _source.Dispose();
    }

    [Fact] void should_not_end_the_stream_with_an_error() => _error.ShouldBeNull();
    [Fact] void should_deliver_only_the_new_page() => _responses.Count.ShouldEqual(1);
    [Fact] void should_deliver_the_new_total_count() => _responses.Single().TotalCount.ShouldEqual(1);
}
