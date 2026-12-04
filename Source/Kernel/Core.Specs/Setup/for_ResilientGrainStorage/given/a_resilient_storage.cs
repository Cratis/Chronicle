// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Orleans.Storage;
using Polly;
using Polly.Registry;

namespace Cratis.Chronicle.Setup.for_ResilientGrainStorage.given;

public class a_resilient_storage : Specification
{
    protected ResilientGrainStorage storage = null!;
    protected CountingStorage inner = null!;
    protected Exception? error;

    void Establish()
    {
        var pipeline = new ResiliencePipelineBuilder().AddRetry(new Polly.Retry.RetryStrategyOptions { MaxRetryAttempts = 2, Delay = TimeSpan.Zero }).Build();
        var provider = Substitute.For<ResiliencePipelineProvider<string>>();
        provider.GetPipeline(Arg.Any<string>()).Returns(pipeline);
        inner = CreateInner();
        storage = new(inner, provider, null);
    }

    protected virtual CountingStorage CreateInner() => new(false);

    protected async Task Write() => error = await Catch.Exception(() => storage.WriteStateAsync("state", GrainId.Create("type", "key"), new GrainState<string>()));

    protected class CountingStorage(bool ownsRetries) : IGrainStorage, IOwnWriteRetries
    {
        public int Attempts { get; private set; }

        public Exception? Failure { get; set; }

        public bool OwnsWriteRetries(GrainId grainId) => ownsRetries;

        public Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;

        public Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;

        public Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
        {
            Attempts++;
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }
}
