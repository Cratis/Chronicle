// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_executing_the_cleanup_checkpoint_before_jobs_storage_is_prepared : given.a_namespace_remover
{
    readonly List<string> _calls = [];

    void Establish()
    {
        _namespaceStorage.PrepareJobsStorage().Returns(_ =>
        {
            _calls.Add("prepare");
            return Task.CompletedTask;
        });
        _observer.Remove().Returns(_ =>
        {
            _calls.Add("remove");
            return Task.CompletedTask;
        });
    }

    Task Because() => _remover.Execute(_eventStore, _namespace, NamespaceRemovalStage.Cleanup);

    [Fact] void should_prepare_the_jobs_storage_before_removing_any_observer() => _calls.ShouldEqual(["prepare", "remove"]);
}
