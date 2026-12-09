// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreStorage;

public class when_dropping_a_namespace : given.an_event_store_storage
{
    Task Because() => _storage.DropNamespace("removed");

    [Fact] void should_forget_the_namespace_database() => _eventStoreDatabase.ForgottenNamespace!.Value.ShouldEqual("removed");
}
