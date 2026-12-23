// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_DatabaseDrop.given;

public class a_database_drop : Specification
{
    protected const string Name = "spec_database";
    protected const string Blocker = "session 51";
    protected int _attempts;
    protected bool _exists;
    protected Exception? _exception;
    internal DatabaseDrop _drop;

    void Establish()
    {
        _exists = true;
        _drop = new(Classify, () => Task.FromResult(_exists), () => Task.FromResult(Blocker));
    }

    protected Func<Task> Succeeds() => () =>
    {
        _attempts++;
        return Task.CompletedTask;
    };

    protected Func<Task> Fails(Exception exception) => () =>
    {
        _attempts++;
        return Task.FromException(exception);
    };

    static DatabaseDropFailure Classify(Exception exception) =>
        exception is TimeoutException ? DatabaseDropFailure.TimedOut : DatabaseDropFailure.Permanent;
}
