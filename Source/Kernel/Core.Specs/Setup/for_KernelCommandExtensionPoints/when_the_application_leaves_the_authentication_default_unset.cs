// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider.given;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints;

public class when_the_application_leaves_the_authentication_default_unset : given.a_host_shared_with_an_application_requiring_authentication
{
    readonly RecordingLoggerProvider _logs = new();
    string[] _kernelTargets;
    string[] _warnings;

    protected override bool? RequireAuthenticationByDefault => null;

    protected override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        services.AddSingleton<ILoggerProvider>(_logs);
    }

    void Establish() => _kernelTargets =
    [
        .. _provider.GetRequiredService<ICommandHandlerProviders>().Handlers.Where(_ => _.CommandType.Assembly == typeof(WellKnownServices).Assembly).Select(_ => _.CommandType.FullName!),
        .. _provider.GetRequiredService<IQueryPerformerProviders>().Performers.Where(_ => _.Type.Assembly == typeof(WellKnownServices).Assembly).Select(_ => _.FullyQualifiedName.Value)
    ];

    async Task Because()
    {
        await _provider.GetRequiredService<AuthorizationConfigurationValidator>().Validate(TestContext.Current.CancellationToken);
        await CommandExecutor.Execute(_pipeline, new RenameIdentity(EventStore, Namespace, IdentitySubject, "Renamed"));
        await Perform<IdentityDetails>(nameof(IdentityDetails.GetIdentities), new() { ["eventStore"] = EventStore, ["namespace"] = Namespace });
        await Execute(new given.TheCommand());
        _warnings = [.. _logs.Entries.Where(_ => _.Category.EndsWith("UndeclaredAuthorizationWarnings", StringComparison.Ordinal)).Select(_ => _.Message)];
    }

    [Fact] void should_warn_about_the_undeclared_application_command() => _warnings.Any(_ => _.Contains(typeof(given.TheCommand).FullName!, StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_not_name_any_kernel_target() => _kernelTargets.Where(target => _warnings.Any(_ => _.Contains(target, StringComparison.Ordinal))).ShouldBeEmpty();
    [Fact] void should_serve_kernel_targets() => _kernelTargets.ShouldNotBeEmpty();
}
