// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.given;

/// <summary>
/// A fake status that keeps every binding status written to it.
/// </summary>
public class FakeStatus : IFederationStatus
{
    readonly Dictionary<string, FederationBindingStatus> _bindings = [];

    public List<FederationBindingStatus> History { get; } = [];

    public void RecordPull(string linkId, int events, long bytes)
    {
    }

    public void RecordThrottled(string linkId)
    {
    }

    public FederationLinkStatus GetLink(string linkId) => throw new NotSupportedException();

    public void RecordInbound(string linkId, int events, long bytes)
    {
    }

    public FederationInboundStatus GetInbound(string linkId) => throw new NotSupportedException();

    public void RecordSessionOpened(string subject)
    {
    }

    public void RecordSessionClosed(string subject)
    {
    }

    public bool HasSession(string subject) => throw new NotSupportedException();

    public void SetBinding(string bindingId, FederationBindingStatus status)
    {
        _bindings[bindingId] = status;
        History.Add(status);
    }

    public FederationBindingStatus GetBinding(string bindingId) =>
        _bindings.TryGetValue(bindingId, out var status) ? status : FederationBindingStatus.Unknown;

    public void RecordDialExchange(FederationDialDirection direction)
    {
    }

    public void RecordDialRenewed()
    {
    }

    public void RecordDialClosed()
    {
    }

    public void RecordDialFailed(string error)
    {
    }

    public int DialDenials { get; private set; }

    public void RecordDialDenied(FederationDialDirection direction) => DialDenials++;

    public FederationDialStatus GetDial() => FederationDialStatus.None;
}
