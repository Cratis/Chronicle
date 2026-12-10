// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Services.ReadModels.for_MaterializedReadModels.when_observing_instances;

public class and_the_call_is_cancelled : for_ReadModels.given.all_dependencies
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);

    readonly CancellationTokenSource _call = new();
    readonly TaskCompletionSource _firstPage = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    MaterializedReadModels _materializedService;
    IDisposable? _subscription;

    void Establish()
    {
        var pages = Observable.Create<IEnumerable<ExpandoObject>>(observer =>
        {
            observer.OnNext([]);
            return Disposable.Create(() => _released.TrySetResult());
        });
        _sink.ObserveInstances(Arg.Any<ReadModelContainerName?>(), Arg.Any<int>(), Arg.Any<int>()).Returns(pages);
        _sink.GetInstances(Arg.Any<ReadModelContainerName?>(), Arg.Any<int>(), Arg.Any<int>()).Returns(new ReadModelInstances([], 0));
        _materializedService = new(_grainFactory, _readBindings, _complianceHelper, NullLogger<MaterializedReadModels>.Instance, NamespaceCasingContext.Create());
    }

    async Task Because()
    {
        var request = new ObserveInstancesRequest
        {
            EventStore = "test-store",
            Namespace = "test-namespace",
            ReadModel = "test-read-model",
            PageSize = 10
        };
        _subscription = _materializedService.ObserveInstances(request, new CallContext(new CallOptions(cancellationToken: _call.Token)))
            .Subscribe(
                _ => _firstPage.TrySetResult(),
                error =>
                {
                    _firstPage.TrySetException(error);
                    _completed.TrySetException(error);
                },
                () => _completed.TrySetResult());

        await _firstPage.Task.WaitAsync(_deadline);
        await _call.CancelAsync();
    }

    [Fact] async Task should_end_the_stream_and_release_the_sink_subscription() =>
        await Task.WhenAll(_completed.Task, _released.Task).WaitAsync(_deadline);

    void Destroy()
    {
        _subscription?.Dispose();
        _call.Dispose();
    }
}
