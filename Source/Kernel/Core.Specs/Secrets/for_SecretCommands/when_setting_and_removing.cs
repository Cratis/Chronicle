// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Secrets.given;

namespace Cratis.Chronicle.Secrets.for_SecretCommands;

public class when_setting_and_removing : Specification
{
    const string Value = "the-value-that-must-never-appear";

    InMemorySecretStore _store;
    RecordingLogger<SetSecret> _setLogger;
    RecordingLogger<SetGlobalSecret> _globalLogger;
    RecordingLogger<RemoveSecret> _removeLogger;
    string _stored;
    string _storedGlobal;
    string _storedNamespace;
    bool _removed;
    bool _removedAgain;
    string _commandText;
    string _globalCommandText;

    async Task Because()
    {
        _store = new();
        _setLogger = new();
        _globalLogger = new();
        _removeLogger = new();
        var set = new SetSecret("orders", string.Empty, "api-key", Value);
        await set.Handle(_store, _setLogger);
        await new SetSecret("orders", "tenant-a", "tenant-key", Value).Handle(_store, _setLogger);
        var global = new SetGlobalSecret("shared", Value);
        await global.Handle(_store, _globalLogger);
        _stored = await _store.Get(SecretAddress.ForEventStore("orders", "api-key"));
        _storedNamespace = await _store.Get(SecretAddress.ForNamespace("orders", "tenant-a", "tenant-key"));
        _storedGlobal = await _store.Get(SecretAddress.Global("shared"));
        _removed = await new RemoveSecret("orders", string.Empty, "api-key").Handle(_store, _removeLogger);
        _removedAgain = await new RemoveSecret("orders", string.Empty, "api-key").Handle(_store, _removeLogger);
        _commandText = set.ToString();
        _globalCommandText = global.ToString();
    }

    [Fact] void should_store_an_event_store_secret() => _stored.ShouldEqual(Value);
    [Fact] void should_store_a_namespace_secret() => _storedNamespace.ShouldEqual(Value);
    [Fact] void should_store_a_global_secret() => _storedGlobal.ShouldEqual(Value);
    [Fact] void should_remove_a_secret() => _removed.ShouldBeTrue();
    [Fact] void should_report_removing_what_is_gone() => _removedAgain.ShouldBeFalse();
    [Fact] void should_not_log_the_value() => _setLogger.Messages.Concat(_globalLogger.Messages).Concat(_removeLogger.Messages).Any(_ => _.Contains(Value)).ShouldBeFalse();
    [Fact] void should_log_the_name() => _setLogger.Messages.Exists(_ => _.Contains("api-key")).ShouldBeTrue();
    [Fact] void should_not_show_the_value_in_the_text_of_the_command() => _commandText.ShouldNotContain(Value);
    [Fact] void should_not_show_the_value_in_the_text_of_the_global_command() => _globalCommandText.ShouldNotContain(Value);
}
