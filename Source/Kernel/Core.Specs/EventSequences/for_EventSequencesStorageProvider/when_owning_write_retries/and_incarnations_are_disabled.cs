// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_owning_write_retries;

public class and_incarnations_are_disabled : when_writing_state.given.a_provider_with_fenced_storage
{
    bool _owns;

    void Establish() => namespaceIncarnations.Enabled.Returns(false);

    void Because() => _owns = provider.OwnsWriteRetries(grainId);

    [Fact] void should_leave_the_retries_to_the_resilience_pipeline() => _owns.ShouldBeFalse();
}
