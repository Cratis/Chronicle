// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationReactorActivity;

/// <summary>
/// Specifies why a cohort member's activity check has not been satisfied.
/// </summary>
public class when_checking_the_current_session : Specification
{
    const string Endpoint = "172.19.0.5:11111";
    const string SurvivorSilo = Endpoint + "@156431088";
    const string OtherSilo = "172.19.0.6:11111@156431089";
    const string Session = "current-session";

    [Theory]
    [InlineData(false, null, null, null, null, null, "not-connected")]
    [InlineData(true, ObserverRunningState.Replaying, true, null, Session, SurvivorSilo, "observer-not-active")]
    [InlineData(true, ObserverRunningState.Active, false, null, Session, SurvivorSilo, "not-subscribed")]
    [InlineData(true, ObserverRunningState.Active, true, null, "other-session", SurvivorSilo, "session-not-in-connected-clients")]
    [InlineData(true, ObserverRunningState.Active, true, null, Session, OtherSilo, "silo-mismatch")]
    [InlineData(true, null, null, "Unavailable", null, null, "call-failed")]
    [InlineData(true, ObserverRunningState.Active, true, null, Session, SurvivorSilo, null)]
    void should_classify_the_failed_check(
        bool isConnected,
        ObserverRunningState? runningState,
        bool? isSubscribed,
        string? errorStatus,
        string? reportedSession,
        string? reportedSilo,
        string? reason) =>
        new CalibrationReactorActivity(0, Endpoint)
        {
            IsConnected = isConnected,
            ConnectionId = Session,
            ProbedConnectionId = Session,
            RunningState = runningState,
            IsSubscribed = isSubscribed,
            ConnectedClients = reportedSession is not null && reportedSilo is not null ? [new(reportedSession, reportedSilo)] : null,
            ErrorStatus = errorStatus
        }.Reason.ShouldEqual(reason);

    [Fact]
    void should_not_accept_a_probe_started_before_the_client_reconnected() =>
        new CalibrationReactorActivity(0, Endpoint)
        {
            IsConnected = true,
            ConnectionId = Session,
            ProbedConnectionId = "old-session",
            RunningState = ObserverRunningState.Active,
            IsSubscribed = true,
            ConnectedClients = [new(Session, SurvivorSilo)]
        }.Reason.ShouldEqual("session-not-in-connected-clients");

    [Theory]
    [InlineData(SurvivorSilo, Endpoint, true)]
    [InlineData(OtherSilo, Endpoint, false)]
    [InlineData("172.19.0.5:111110@156431088", Endpoint, false)]
    [InlineData(OtherSilo, null, true)]
    void should_match_the_endpoint_of_the_parsable_silo_address(string address, string? endpoint, bool matches) =>
        CalibrationReactorActivity.MatchesSilo(address, endpoint).ShouldEqual(matches);
}
