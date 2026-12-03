// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions.given;

public class an_abandoned_subscriber_call : Specification
{
    protected readonly InvalidOperationException _failure = new("The abandoned subscriber call faulted");
    int _unobserved;

    protected int Unobserved => Volatile.Read(ref _unobserved);

    protected static void CollectAbandonedCall()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    void Establish() => TaskScheduler.UnobservedTaskException += OnUnobserved;
    void Destroy() => TaskScheduler.UnobservedTaskException -= OnUnobserved;

    void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        if (args.Exception.InnerExceptions.Any(exception => ReferenceEquals(exception, _failure)))
        {
            Interlocked.Increment(ref _unobserved);
        }
    }
}
