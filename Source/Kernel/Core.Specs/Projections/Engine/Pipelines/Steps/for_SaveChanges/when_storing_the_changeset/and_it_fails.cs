// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_storing_the_changeset;

public class and_it_fails : given.a_changeset_storage_that_fails
{
    const string Failure = "The disk is full";
    (LogLevel Level, string Message, KeyValuePair<string, object?>[] State, Exception? Exception)[] _warnings;

    void Establish() => _failure = new IOException(Failure);

    async Task Because()
    {
        _error = await Catch.Exception(async () => await _step.Perform(_projection, _context));
        _warnings = [.. _log.Entries.Where(_ => _.Level == LogLevel.Warning)];
    }

    [Fact] void should_have_written_the_read_model_once() => _sink.WriteModes.Count.ShouldEqual(1);
    [Fact] void should_not_fail_the_event() => _error.ShouldBeNull();
    [Fact] void should_warn_once() => _warnings.Length.ShouldEqual(1);
    [Fact] void should_name_the_projection_and_the_type_of_the_failure() =>
        (_warnings.Single().Message.Contains("test-projection"), _warnings.Single().Message.Contains(typeof(IOException).FullName!)).ShouldEqual((true, true));
    [Fact] void should_log_only_the_type_of_the_failure() =>
        _warnings.Any(_ => _.Exception is not null || _.Message.Contains(Failure) || _.State.Any(field => field.Value?.ToString()?.Contains(Failure) == true)).ShouldBeFalse();
}
