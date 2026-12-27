// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Gives an event to the subscriptions of a projection without letting a failing one end its subscription.
/// </summary>
/// <remarks>
/// An observable disposes a subscription whose callback throws, while the compiled projection stays cached. The retry of
/// the event would then succeed without that mapping, and so would every later event. The first failure is therefore held
/// back until the subscriptions have returned, and thrown from there. The callbacks after it are skipped: the event has
/// failed and its changes are discarded, so there is never a second failure to report.
/// </remarks>
internal sealed class ProjectionDispatch
{
    bool _isDispatching;
    ExceptionDispatchInfo? _failure;

    /// <summary>
    /// Wraps a subscription callback so that a failure during a dispatch is thrown by the dispatch.
    /// </summary>
    /// <param name="callback">The callback to wrap.</param>
    /// <returns>The wrapped callback. Outside a dispatch it throws like the callback itself.</returns>
    internal static Action<ProjectionEventContext> Guard(Action<ProjectionEventContext> callback) => context => context.Dispatch.Invoke(callback, context);

    /// <summary>
    /// Gives an event to the subscriptions, and throws the first failure once they have returned.
    /// </summary>
    /// <param name="subject">The subject the subscriptions listen to.</param>
    /// <param name="context">The event to project.</param>
    internal void Send(IObserver<ProjectionEventContext> subject, ProjectionEventContext context)
    {
        // The context of one event is given to several projection levels in turn, so nothing is kept between them.
        _failure = null;
        _isDispatching = true;
        try
        {
            subject.OnNext(context);
        }
        finally
        {
            _isDispatching = false;
        }

        _failure?.Throw();
    }

    void Invoke(Action<ProjectionEventContext> callback, ProjectionEventContext context)
    {
        if (!_isDispatching)
        {
            callback(context);
            return;
        }

        if (_failure is not null)
        {
            return;
        }

        try
        {
            callback(context);
        }
        catch (Exception exception)
        {
            _failure = ExceptionDispatchInfo.Capture(exception);
        }
    }
}
