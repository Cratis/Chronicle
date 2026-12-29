// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_a_shared_inventory_fails : given.a_running_inventory
{
    static readonly EventStoreName _offline = "offline";
    Exception? _runningError;
    Exception?[] _errors;
    Exception? _laterError;

    async Task Because()
    {
        _storage.GetEventStore(_offline).Returns(_ => throw new InvalidOperationException("offline"));
        _stores = [.. _stores, _offline];
        var callers = _stores.Skip(1).Take(3).Select(store => Catch.Exception(() => _provenance.Preserve(store))).ToArray();
        _release.SetResult();
        _runningError = await Catch.Exception(() => Finish(_running));
        await Finish(callers);
        _errors = [.. callers.Select(caller => caller.Result)];

        _stores = [.. _stores.Where(store => store != _offline)];
        _laterError = await Catch.Exception(() => Finish(_provenance.Preserve(_stores[1])));
    }

    [Fact] void should_not_affect_the_inventory_that_was_running() => _runningError.ShouldBeNull();
    [Fact] void should_refuse_every_caller_that_shared_it() => _errors.All(error => error is RpcException { StatusCode: StatusCode.PermissionDenied }).ShouldBeTrue();
    [Fact] void should_not_affect_a_later_caller() => _laterError.ShouldBeNull();
    [Fact] void should_run_a_new_inventory_for_the_later_caller() => _inventories.Count.ShouldEqual(3);
}
