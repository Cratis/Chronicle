// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Integration.for_Reactors;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Integration.for_Observers.when_registering_a_renamed_reactor.Declared;

[FormerlyKnownAs("Cratis.Chronicle.Integration.for_Observers.when_registering_a_renamed_reactor.Original.SendWelcomeEmail")]
public class SendWelcomeNotification : IReactor
{
    public Task Handle(SomeEvent @event) => Task.CompletedTask;
}
