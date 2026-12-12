// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnation;

public class when_removing_a_listed_legacy_namespace_with_an_expected_incarnation : given.an_owner
{
    Exception _error;

    void Establish()
    {
        _state = null!;
        _listing.Add(new(_name, _clock.GetUtcNow()));
    }

    async Task Because() => _error = await Catch.Exception(() => _owner.Remove(NamespaceIncarnationId.New()));

    [Fact] void should_refuse_with_a_mismatch() => ((NamespaceCommitRejected)_error).Reason.ShouldEqual(NamespaceCommitRejectionReason.IncarnationMismatch);
    [Fact] void should_not_open_a_lifecycle() => _writes.ShouldBeEmpty();
}
