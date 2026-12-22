// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions.when_binding_configuration;

public class and_observer_subscriber_timeouts_are_configured
{
    const string FileKey = "projection#my-store#Default#event-log";

    [Fact]
    void should_load_whole_seconds_and_let_the_environment_override_a_file_entry()
    {
        var key = $"{Guid.NewGuid():N}-reactor#my-store#Default#event-log";
        var name = $"Cratis__Chronicle__ObserverSubscriberTimeouts__{key}";
        Environment.SetEnvironmentVariable(name, "3600");
        try
        {
            var options = ReadOptions($$"""
                { "storage": { "type": "inmemory" }, "observerSubscriberTimeouts": { "{{FileKey}}": 1, "{{key}}": 90 } }
                """);
            options.ObserverSubscriberTimeouts[FileKey].ShouldEqual(1);
            options.ObserverSubscriberTimeouts[key].ShouldEqual(3600);
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    async Task should_restore_global_zero_when_restarted_without_the_entry()
    {
        var initial = ReadOptions($$"""
            { "storage": { "type": "inmemory" }, "observers": { "subscriberTimeout": 0 }, "observerSubscriberTimeouts": { "{{FileKey}}": 90 } }
            """);
        var restarted = ReadOptions("""
            { "storage": { "type": "inmemory" }, "observers": { "subscriberTimeout": 0 } }
            """);
        var monitor = Substitute.For<IOptionsMonitor<ChronicleOptions>>();
        var provider = new ConfigurationForObserverProvider(monitor);
        monitor.CurrentValue.Returns(initial, restarted);

        (await provider.GetFor(FileKey)).SubscriberTimeout.ShouldEqual(90);
        (await provider.GetFor(FileKey)).ShouldBeSame(restarted.Observers);
        restarted.Observers.SubscriberTimeout.ShouldEqual(0);
    }

    [Theory]
    [InlineData("projection", "90")]
    [InlineData("projection#my-store##event-log", "90")]
    [InlineData(FileKey, "0")]
    [InlineData(FileKey, "-1")]
    [InlineData(FileKey, "3601")]
    [InlineData(FileKey, "\"minutes\"")]
    [InlineData(FileKey, "1.5")]
    [InlineData(FileKey, "null")]
    void should_reject_an_invalid_entry_at_startup(string key, string jsonValue)
    {
        var error = Catch.Exception(() => ReadOptions($$"""
            { "storage": { "type": "inmemory" }, "observerSubscriberTimeouts": { "{{key}}": {{jsonValue}} } }
            """));

        var validation = Assert.IsType<OptionsValidationException>(error);
        const string setting = nameof(ChronicleOptions.ObserverSubscriberTimeouts);
        validation.Failures.Any(failure => failure.Contains(setting, StringComparison.OrdinalIgnoreCase) && failure.Contains(key, StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    static ChronicleOptions ReadOptions(string json)
    {
        var directory = Directory.CreateTempSubdirectory("chronicle-subscriber-timeouts-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "chronicle.json"), json);
            using var fileProvider = new PhysicalFileProvider(directory.FullName);
            using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddInMemoryCollection().Build();
            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            ChronicleOptions.AddConfiguration(services, configuration, fileProvider);
            using var provider = services.BuildServiceProvider();
#pragma warning disable SYSLIB0066 // ValidateOnStart registers the synchronous startup validator.
            provider.GetRequiredService<IStartupValidator>().Validate();
#pragma warning restore SYSLIB0066
            return provider.GetRequiredService<IOptions<ChronicleOptions>>().Value;
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
