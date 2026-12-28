// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_a_repeated_compatibility_check_answers_for_a_replaced_connection : given.a_connection_whose_compatibility_check_was_not_answered
{
    TaskCompletionSource<CompatibilityResponse> _lateAnswer;

    async Task Because()
    {
        _lateAnswer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _repeatAnswer = () => _lateAnswer.Task;
        await AdvanceToTheRepeat();
        var replacedRepeat = _connection.CompatibilityCheckRepeat;

        _isConnected = false;
        _compatibility[_a] = () => Answer("replacement");
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _lateAnswer.SetResult(await Answer("replaced"));
        await replacedRepeat.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_keep_the_answer_of_the_current_connection() => _connection.Capabilities.ShouldContainOnly("replacement");
}
