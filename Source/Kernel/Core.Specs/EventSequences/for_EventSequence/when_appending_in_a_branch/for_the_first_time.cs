// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class for_the_first_time : given.an_event_sequence_in_a_branch
{
    bool _preparedBeforeAdmission;
    bool _savedBeforeAdmission;
    bool _prepared;
    AppendResult _result;

    void Establish()
    {
        _catalog.EnsureWritable(_scope).Returns(_ =>
        {
            _prepared = true;
            return _branch;
        });
        _catalog.EnsureWritable(_scope, SequenceId).Returns(_ =>
        {
            _preparedBeforeAdmission = _prepared;
            _savedBeforeAdmission = StateWrites > 0;
            return _branch;
        });
    }

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_prepare_the_branch_before_admission() => _preparedBeforeAdmission.ShouldBeTrue();
    [Fact] void should_save_the_sequence_before_admission() => _savedBeforeAdmission.ShouldBeTrue();
    [Fact] void should_allow_the_append() => _result.IsSuccess.ShouldBeTrue();
}
