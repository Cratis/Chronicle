// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_storage_throws_and_another_writer_stored_the_same_content : given.an_append_with_settlement
{
    void Establish()
    {
        _anotherWriterStoresTheSameContent = true;
        _throwBeforeWrite = true;
    }

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_report_an_unknown_outcome() => _result.Errors.ShouldContainOnly(AppendError.AppendOutcomeUnknown);
    [Fact] void should_not_append_again() => _writes.ShouldEqual(1);
}
