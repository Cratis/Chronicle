// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Storage;
using Polly;
using Polly.Registry;

namespace Cratis.Chronicle.Setup.for_StorageProviderExtensions;

public class when_an_observer_snapshot_write_is_rejected : Specification
{
    ServiceProvider _services;
    ResiliencePipeline _pipeline;

    void Establish()
    {
        var services = new ServiceCollection();
        var siloBuilder = Substitute.For<ISiloBuilder>();
        siloBuilder.Services.Returns(services);
        siloBuilder.Configuration.Returns(new ConfigurationBuilder().Build());
        siloBuilder.AddStorageProviders();
        services.Configure<ResilientStorageOptions>(ResilientGrainStorage.ResiliencePipelineKey, options =>
        {
            options.Retry.Delay = TimeSpan.Zero;
            options.Retry.MaxRetryAttempts = 1;
        });
        _services = services.BuildServiceProvider();
        _pipeline = _services.GetRequiredService<ResiliencePipelineProvider<string>>().GetPipeline(ResilientGrainStorage.ResiliencePipelineKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_propagate_the_error_without_retrying(bool acknowledgementUnknown)
    {
        Exception error = acknowledgementUnknown
            ? new ObserverStateSaveOutcomeUnknown("observer", new InvalidOperationException())
            : new InconsistentStateException("Snapshot revision conflict");
        var attempts = 0;
        var result = await Catch.Exception(async () => await _pipeline.ExecuteAsync(_ =>
        {
            attempts++;
            return ValueTask.FromException(error);
        }));

        attempts.ShouldEqual(1);
        result.ShouldEqual(error);
    }

    void Destroy() => _services.Dispose();
}
