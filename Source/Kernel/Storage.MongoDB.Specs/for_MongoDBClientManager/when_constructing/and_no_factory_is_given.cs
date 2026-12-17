// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager.when_constructing;

public class and_no_factory_is_given : Specification
{
    Exception? _error;

    void Because() => _error = Catch.Exception(() => GC.KeepAlive(new MongoDBClientManager(null!)));

    [Fact] void should_refuse_the_missing_factory() => _error.ShouldBeOfExactType<ArgumentNullException>();
}
