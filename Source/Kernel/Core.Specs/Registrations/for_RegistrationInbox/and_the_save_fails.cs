// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Registrations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Registrations.for_RegistrationInbox;

public class and_the_save_fails : given.an_inbox
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    readonly TaskCompletionSource _terminalSave = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override void PrepareBeforeActivation()
    {
        _silo.AddService(_telemetry);
        var storage = Substitute.For<IRegistrationIntentStorage>();
        storage.GetAll().Returns(_ => _intents.GetAll());
        storage.Save(Arg.Any<RegistrationIntent>()).Returns(call =>
        {
            var intent = call.Arg<RegistrationIntent>();
            if (intent.State == RegistrationIntentState.Pending)
            {
                return _intents.Save(intent);
            }

            _terminalSave.SetResult();
            return Task.FromException(new InvalidOperationException());
        });
        _eventStoreStorage.RegistrationIntents.Returns(storage);
    }

    async Task Because()
    {
        await Accept([CreateDefinition("not-persisted")], "app");
        await _terminalSave.Task.WaitAsync(TimeSpan.FromSeconds(3), TimeProvider.System);
    }

    [Fact] void should_not_count_an_unpersisted_completion() => _telemetry.DidNotReceiveWithAnyArgs().DeferredCompletion(default, default);
}
