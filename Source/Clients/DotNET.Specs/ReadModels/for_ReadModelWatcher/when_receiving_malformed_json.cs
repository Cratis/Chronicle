// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;

namespace Cratis.Chronicle.ReadModels.for_ReadModelWatcher;

public class when_receiving_malformed_json : given.a_watcher
{
    readonly Subject<Contracts.ReadModels.ReadModelChangeset> _frames = new();
    readonly List<ReadModelChangeset<SomeModel>> _changes = [];

    void Establish()
    {
        _readModelsService.Watch(Arg.Any<Contracts.ReadModels.WatchRequest>()).Returns(_frames);
        _watcher.Observable.Subscribe(_changes.Add);
        _watcher.Start();
    }

    void Because()
    {
        Publish("first", "{}");
        Publish("malformed", "{");
        Publish("last", "{}");
    }

    void Destroy()
    {
        _watcher.Dispose();
        _frames.Dispose();
    }

    [Fact] void should_deliver_only_the_valid_changes_in_order() => _changes.Select(change => change.ModelKey.Value).ShouldEqual(["first", "last"]);

    void Publish(string key, string json) => _frames.OnNext(new()
    {
        Namespace = _eventStoreNamespace,
        ModelKey = key,
        ReadModel = json
    });
}
