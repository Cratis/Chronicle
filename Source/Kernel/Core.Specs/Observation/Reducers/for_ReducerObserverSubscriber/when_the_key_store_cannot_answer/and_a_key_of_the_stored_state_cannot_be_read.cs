// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_key_store_cannot_answer;

public class and_a_key_of_the_stored_state_cannot_be_read : and_the_stored_state_cannot_be_released
{
    protected override void FailTheKeyStore() => _protected.FailReadingKeys();
}
