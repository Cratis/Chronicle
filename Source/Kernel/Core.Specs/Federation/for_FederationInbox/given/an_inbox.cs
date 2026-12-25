// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Federation.for_FederationInbox.given;

public class an_inbox : Specification
{
    protected readonly FederationBindingState _binding = new(
        "binding", "logical-source", "https://producer.example:35100", string.Empty, "client", "remote", "Default", "local", "Default", FederationOrigin.Runtime);
    protected readonly Federation.given.ControllableTimeProvider _time = new();
    protected readonly List<(string Id, string Fingerprint)> _publications = [];
    protected readonly List<EventToAppend> _appended = [];

    IGrainFactory _grains = null!;
    INamespaceCasing _casing = null!;
    IStorage _storage = null!;

    void Establish()
    {
        var result = AppendResult.Success(CorrelationId.New(), 0);
        var sequence = Substitute.For<IEventSequence>();
        sequence.Append(default!, default!, default!, default!, default!, default!, default!, default!, default!, default!, default!, default, default)
            .ReturnsForAnyArgs(result);
        sequence.AppendPublication(default!, default!, default!, default!, default!, default!)
            .ReturnsForAnyArgs(call =>
            {
                _publications.Add((call.ArgAt<string>(0), call.ArgAt<string>(1)));
                _appended.Add(call.ArgAt<EventToAppend>(2));
                return result;
            });

        _grains = Substitute.For<IGrainFactory>();
        _grains.GetGrain<IEventSequence>(Arg.Any<string>()).Returns(sequence);
        _casing = Substitute.For<INamespaceCasing>();
        _casing.Canonicalize("local", "Default").Returns((EventStoreNamespaceName)"Default");
        _storage = Substitute.For<IStorage>();
    }

    protected FederationInbox CreateInbox() => new(_grains, _storage, _casing, _time);
}
