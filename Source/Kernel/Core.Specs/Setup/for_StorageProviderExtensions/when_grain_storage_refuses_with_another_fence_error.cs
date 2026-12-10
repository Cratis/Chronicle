// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Registry;

namespace Cratis.Chronicle.Setup.for_StorageProviderExtensions;

/// <summary>
/// An unknown outcome, a required reactivation, an unsupported commit, a closing namespace and one that needs recovery are
/// not transient: replaying the write cannot change them, and replaying an unknown outcome could write twice.
/// </summary>
public class when_grain_storage_refuses_with_another_fence_error : Specification
{
    ServiceProvider _services;
    ResiliencePipeline _pipeline;
    Dictionary<string, int> _attempts;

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
        _attempts = [];
    }

    async Task Because()
    {
        Exception[] refusals =
        [
            new NamespaceCommitOutcomeUnknown(new TimeoutException()),
            new NamespaceIncarnationRequiresReactivation(),
            new NamespaceCommitNotSupported(new NotSupportedException()),
            new NamespaceClosing("default"),
            new NamespaceRecoveryRequired("default")
        ];

        foreach (var refusal in refusals)
        {
            _attempts[refusal.GetType().Name] = 0;
            await Catch.Exception(async () => await _pipeline.ExecuteAsync(_ =>
            {
                _attempts[refusal.GetType().Name]++;
                return ValueTask.FromException(refusal);
            }));
        }
    }

    void Destroy() => _services.Dispose();

    [Fact] void should_attempt_each_refusal_once() => _attempts.Values.All(count => count == 1).ShouldBeTrue();
    [Fact] void should_cover_every_refusal() => _attempts.Count.ShouldEqual(5);
}
