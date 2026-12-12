// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_the_lifecycle_was_replaced_before_the_expected_incarnation_finished : given.a_namespace_remover
{
    readonly NamespaceIncarnationId _expected = NamespaceIncarnationId.New();
    Exception _error;

    void Establish()
    {
        var replacement = NamespaceLifecycle.Open(_namespace, NamespaceIncarnationId.New(), DateTimeOffset.UtcNow).BeginRemoval(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _incarnations.SupportsLifecycle(_eventStore).Returns(true);
        _incarnations.Remove(_eventStore, _namespace, _expected).Returns(Task.FromException(new NamespaceClosing(_namespace)));
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        lifecycles.Get(_namespace).Returns(replacement);
        var capability = Substitute.For<IHaveNamespaceIncarnations>();
        capability.NamespaceLifecycles.Returns(lifecycles);
        _incarnations.GetStorage(_eventStore).Returns(capability);
    }

    async Task Because() => _error = await Catch.Exception(() => _remover.Remove(_eventStore, _namespace, _expected));

    [Fact] void should_refuse_with_a_mismatch() => ((NamespaceCommitRejected)_error).Reason.ShouldEqual(NamespaceCommitRejectionReason.IncarnationMismatch);
}
