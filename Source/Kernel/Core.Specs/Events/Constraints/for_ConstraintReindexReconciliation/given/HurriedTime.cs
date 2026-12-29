// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciliation.given;

/// <summary>
/// Lets every wait end after a millisecond.
/// </summary>
public class HurriedTime : TimeProvider
{
    static readonly TimeSpan _shortest = TimeSpan.FromMilliseconds(1);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        System.CreateTimer(callback, state, Shorten(dueTime), Shorten(period));

    static TimeSpan Shorten(TimeSpan time) => time > _shortest ? _shortest : time;
}
