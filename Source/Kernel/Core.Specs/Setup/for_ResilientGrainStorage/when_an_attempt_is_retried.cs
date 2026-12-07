// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Storage;
using Polly.Registry;

namespace Cratis.Chronicle.Setup.for_ResilientGrainStorage;

public class when_an_attempt_is_retried : Specification
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    readonly TaskCompletionSource _firstAttempt = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _retryStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _continueRetry = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly GrainState<string> _state = new();
    readonly GrainId _grainId = GrainId.Create("type", "key");
    ServiceProvider _services;
    ResilientGrainStorage _first;
    ResilientGrainStorage _second;
    bool _secondCompletedDuringRetry;
    bool _firstWasStillPending;
    int _attempts;

    void Establish()
    {
        var services = new ServiceCollection();
        var siloBuilder = Substitute.For<ISiloBuilder>();
        siloBuilder.Services.Returns(services);
        siloBuilder.Configuration.Returns(new ConfigurationBuilder().Build());
        siloBuilder.AddStorageProviders();
        services.Configure<ResilientStorageOptions>(ResilientGrainStorage.ResiliencePipelineKey, options =>
        {
            options.MaxConcurrentOperations = 1;
            options.Retry.Delay = TimeSpan.Zero;
            options.Retry.MaxRetryAttempts = 1;
            options.Retry.OnRetry = _ =>
            {
                _retryStarted.SetResult();
                return new ValueTask(_continueRetry.Task);
            };
        });
        _services = services.BuildServiceProvider();
        var pipelines = _services.GetRequiredService<ResiliencePipelineProvider<string>>();
        var storage = Substitute.For<IGrainStorage>();
        storage.ReadStateAsync("first", _grainId, _state).Returns(_ => ++_attempts == 1 ? _firstAttempt.Task : Task.CompletedTask);
        storage.ReadStateAsync("second", _grainId, _state).Returns(Task.CompletedTask);
        _first = new(storage, pipelines);
        _second = new(storage, pipelines);
    }

    async Task Because()
    {
        var first = _first.ReadStateAsync("first", _grainId, _state);
        var second = _second.ReadStateAsync("second", _grainId, _state);
        var secondWasPendingDuringAttempt = !second.IsCompleted;
        _firstAttempt.SetException(new TimeoutException());
        try
        {
            await _retryStarted.Task.WaitAsync(_deadline);
            await second.WaitAsync(_deadline);
            _secondCompletedDuringRetry = secondWasPendingDuringAttempt;
            _firstWasStillPending = !first.IsCompleted;
        }
        finally
        {
            _continueRetry.TrySetResult();
            await Task.WhenAll(first, second).WaitAsync(_deadline);
        }
    }

    void Destroy() => _services?.Dispose();

    [Fact] void should_run_waiting_storage_after_the_attempt_but_before_the_retry() => _secondCompletedDuringRetry.ShouldBeTrue();
    [Fact] void should_keep_the_first_operation_pending_during_backoff() => _firstWasStillPending.ShouldBeTrue();
    [Fact] void should_retry_the_failed_operation_once() => _attempts.ShouldEqual(2);
}
