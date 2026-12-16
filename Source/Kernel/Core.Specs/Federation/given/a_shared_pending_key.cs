// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation.given;

public class a_shared_pending_key : Specification
{
    protected const string Reason = FederationIssuanceReasons.Enrollment;
    protected const string Operation = "owner";
    protected static readonly DateTimeOffset StagedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected FakeCertificateRegistry _registry;
    protected IFederationPendingKeyStorage _storage;
    protected IFederationPendingKeys _pendingKeys;
    protected IGrainFactory _grainFactory;
    protected FederationPendingKeyState _candidate;
    protected ISystemStorage _system;
    protected ControllableTimeProvider _clock;

    void Establish()
    {
        _registry = new();
        _clock = new();
        _storage = new Storage.InMemory.Security.FederationPendingKeyStorage();
        _system = Substitute.For<ISystemStorage>();
        _system.FederationPendingKeys.Returns(_ => _storage);
        var storage = Substitute.For<IStorage>();
        storage.System.Returns(_system);
        var provider = new FederationPendingKeysStorageProvider(storage);
        var grainId = GrainId.Create("federationpendingkeys", IFederationPendingKeys.Key);
        var persisted = new GrainState<FederationPendingKeyState>(new());
        var state = Substitute.For<IPersistentState<FederationPendingKeyState>>();
        state.State.Returns(_ => persisted.State);
        state.WhenForAnyArgs(_ => _.State = default!).Do(call => persisted.State = call.Arg<FederationPendingKeyState>());
        state.RecordExists.Returns(_ => persisted.RecordExists);
        state.WriteStateAsync().Returns(_ => provider.WriteStateAsync(nameof(FederationPendingKeyState), grainId, persisted));
        state.ClearStateAsync().Returns(_ => provider.ClearStateAsync(nameof(FederationPendingKeyState), grainId, persisted));
        _pendingKeys = new FederationPendingKeys(state, _registry, _clock);
        _grainFactory = Substitute.For<IGrainFactory>();
        _grainFactory.GetGrain<IFederationPendingKeys>(IFederationPendingKeys.Key).Returns(_pendingKeys);
        _candidate = new(Reason, StagedAt, "attempt", Convert.ToBase64String(new byte[64]), null);
    }

    protected Task SetInstalledSerial(string serial) => _registry.Append(
        "identity",
        new FederationIdentityInstalled(string.Empty, serial, default, default, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, Reason));
}
