// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

[PerFactSpecificationLifecycle]
public class with_privileged_admission : given.an_import_being_committed
{
    const string Issuer = "https://identity.example.com";

    [Theory]
    [InlineData(ImportAdmission.Administrator)]
    [InlineData(ImportAdmission.TrustedInProcess)]
    public async Task should_retry_the_append_without_an_explicit_grant(ImportAdmission basis)
    {
        var cache = Substitute.For<IStoreEntitlementsCache>();
        cache.IsFresh.Returns(true);
        cache.Snapshot.Returns(StoreEntitlementsSnapshot.Empty);
        var authentication = new Authentication
        {
            Enabled = true,
            Authority = Issuer,
            EnforceStoreEntitlements = true,
            ExternalAdministratorClaim = new() { Type = "role", Value = "operator" }
        };
        var caller = basis == ImportAdmission.Administrator ? Administrator() : null;
        var state = await Admit(authentication, cache, caller);
        state.Basis.ShouldEqual(basis);
        state.Caller.ShouldEqual(caller is null ? null : PrincipalKey.From(caller, authentication));

        cache.ClearReceivedCalls();
        await Retry(authentication, cache, new ImportEventsStepState { Admission = state.Basis, Caller = state.Caller });

        _record.State.ShouldEqual(ImportState.Completed);
        _committedChunks.ShouldEqual([0, 1]);
        await _sequence.Received(2).AppendImportChunk(_key.ImportId, 0, Arg.Any<EventSequenceNumber>(), Arg.Any<bool>(), Arg.Any<IReadOnlyList<ImportEventToAppend>>());
        cache.ReceivedCalls().ShouldBeEmpty();
    }

    static ClaimsPrincipal Administrator() => new(new ClaimsIdentity(
        [new Claim("sub", "external", ClaimValueTypes.String, Issuer), new Claim("role", "operator", ClaimValueTypes.String, Issuer)], ExternalAuthority.AuthenticationType));

    async Task<(PrincipalKey? Caller, ImportAdmission? Basis)> Admit(Authentication authentication, IStoreEntitlementsCache cache, ClaimsPrincipal? caller)
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IImport>((string)_key, null).Returns(_import);
        _import.Complete(2, 4, Arg.Any<PrincipalKey?>(), Arg.Any<ImportAdmission?>()).Returns(new ImportOperationResult(_record));
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(cache)
            .AddSingleton(grainFactory)
            .AddSingleton(Options.Create(new ChronicleOptions { Authentication = authentication }))
            .AddChronicleAdministratorAuthorization();
        if (caller is null) services.AddSingleton(new InProcessKernelHost());
        else services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = caller } });
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var command = new CompleteImport(_key.EventStore, _key.Namespace, _key.ImportId, 2, 4);
        var context = new CommandContext(CorrelationId.New(), typeof(CompleteImport), command, [], new(), ServiceProvider: scope.ServiceProvider);
        (await new StoreEntitlementCommandFilter().OnExecution(context)).ShouldBeNull();
        await command.Handle(grainFactory, scope.ServiceProvider);
        var args = _import.ReceivedCalls().Single().GetArguments();
        return ((PrincipalKey?)args[2], (ImportAdmission?)args[3]);
    }

    async Task Retry(Authentication authentication, IStoreEntitlementsCache cache, ImportEventsStepState state)
    {
        var attempts = 0;
        _sequence.AppendImportChunk(_key.ImportId, 0, Arg.Any<EventSequenceNumber>(), Arg.Any<bool>(), Arg.Any<IReadOnlyList<ImportEventToAppend>>())
            .Returns(call => ++attempts == 1
                ? Task.FromException<ImportChunkAppendResult>(new TimeoutException())
                : Task.FromResult(Appended(call.ArgAt<EventSequenceNumber>(2), call.ArgAt<IReadOnlyList<ImportEventToAppend>>(4))));
        _work = new(_key, _import, _storage, _ => _sequence, 1000, 3, retryDelay: _ => TimeSpan.Zero)
        {
            MayAppend = () => ImportAppendAuthorization.Permits(authentication, _key, state, cache)
        };
        await _work.Run(CancellationToken.None);
    }
}
