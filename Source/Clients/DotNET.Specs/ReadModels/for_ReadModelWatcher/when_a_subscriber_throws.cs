// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive;
using System.Reactive.Subjects;

namespace Cratis.Chronicle.ReadModels.for_ReadModelWatcher;

public class when_a_subscriber_throws : given.a_watcher
{
    readonly Subject<Contracts.ReadModels.ReadModelChangeset> _frames = new();
    readonly List<ReadModelChangeset<SomeModel>> _changes = [];
    int _failedNotifications;

    void Establish()
    {
        _readModelsService.Watch(Arg.Any<Contracts.ReadModels.WatchRequest>()).Returns(_frames);
        _watcher.Observable.Subscribe(Observer.Create<ReadModelChangeset<SomeModel>>(_ =>
        {
            _failedNotifications++;
            throw new InvalidOperationException("Subscriber failed");
        }));
        _watcher.Observable.Subscribe(_changes.Add);
        _watcher.Start();
    }

    void Because()
    {
        Publish("first");
        Publish("second");
    }

    void Destroy()
    {
        _watcher.Dispose();
        _frames.Dispose();
    }

    [Fact] void should_deliver_both_updates_to_the_healthy_subscriber() => _changes.Select(change => change.ModelKey.Value).ShouldEqual(["first", "second"]);
    [Fact] void should_keep_the_throwing_subscriber_subscribed() => _failedNotifications.ShouldEqual(2);

    void Publish(string key) => _frames.OnNext(new()
    {
        Namespace = _eventStoreNamespace,
        ModelKey = key,
        ReadModel = "{}"
    });
}
