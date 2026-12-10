// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;

static class NamespaceDropCheckpoint
{
    internal static NamespaceLifecycle For(EventStoreNamespaceName name)
    {
        var now = DateTimeOffset.UtcNow;
        return (NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), now).BeginRemoval(Guid.NewGuid(), now) with
        {
            Stage = NamespaceRemovalStage.Drop,
        }).BeginAttempt(now);
    }

    internal static INamespaceLifecycleStorage StorageFor(NamespaceLifecycle checkpoint)
    {
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        lifecycles.Get(checkpoint.Namespace).Returns(checkpoint);
        return lifecycles;
    }
}
