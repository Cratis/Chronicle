// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout;

/// <summary>
/// Holds a handler until it is opened. The handler does not look at its cancellation token, as one calling a slow service might not.
/// </summary>
public class DeliveryGate
{
    readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Open() => _opened.TrySetResult();

    public Task Enter()
    {
        _entered.TrySetResult();
        return _opened.Task;
    }

    public async Task<bool> IsEnteredWithin(TimeSpan duration)
    {
        try
        {
            await _entered.Task.WaitAsync(duration);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }
}
