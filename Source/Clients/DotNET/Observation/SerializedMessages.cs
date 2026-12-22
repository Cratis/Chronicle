// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Wraps the unsynchronized message subject of an observer so results from concurrent deliveries are published
/// one at a time, and publishing after disposal is ignored.
/// </summary>
/// <typeparam name="TMessage">The type of message.</typeparam>
/// <param name="initial">The initial message.</param>
internal sealed class SerializedMessages<TMessage>(TMessage initial) : IDisposable
{
    readonly BehaviorSubject<TMessage> _subject = new(initial);
    readonly Lock _lock = new();
    bool _disposed;

    /// <summary>
    /// Gets the observable of messages.
    /// </summary>
    public IObservable<TMessage> Messages => _subject;

    /// <summary>
    /// Publishes a message, unless already disposed.
    /// </summary>
    /// <param name="message">The message.</param>
    public void Publish(TMessage message)
    {
        lock (_lock)
        {
            if (!_disposed)
            {
                _subject.OnNext(message);
            }
        }
    }

    /// <summary>
    /// Publishes a message when <paramref name="admit"/> still allows it, unless already disposed.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="admit">Evaluated inside the lock, immediately before writing, so nothing can slip in between the decision and the send.</param>
    /// <returns>True when the message was sent; false when it was refused or the instance is disposed.</returns>
    public bool Publish(TMessage message, Func<bool> admit)
    {
        lock (_lock)
        {
            if (_disposed || !admit())
            {
                return false;
            }

            _subject.OnNext(message);
            return true;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _subject.Dispose();
        }
    }
}
