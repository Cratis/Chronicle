// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager.when_constructing;

public class and_no_factory_is_given : Specification
{
    Exception? _error;
    MongoDBClientManager? _manager;

    void Because() => _error = Catch.Exception(() => _manager = new MongoDBClientManager(null!));

    [Fact] void should_refuse_the_missing_factory() => _error.ShouldBeOfExactType<ArgumentNullException>();
}
