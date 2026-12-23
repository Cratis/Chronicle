// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions.when_binding_configuration;

public class and_all_values_are_configured : Specification
{
    ChronicleOptions _options;

    void Establish()
    {
        _options = new ChronicleOptions();
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cratis:Chronicle:ConnectedClients:ReviseIntervalSeconds"] = "11",
                ["Cratis:Chronicle:ConnectedClients:SubscriptionCheckIntervalSeconds"] = "120",
                ["Cratis:Chronicle:ConnectedClients:SubscriptionSettleSeconds"] = "45",
                ["Cratis:Chronicle:ConnectedClients:ReservationTtlSeconds"] = "42",
                ["Cratis:Chronicle:ConnectedClients:StaleThresholdSeconds"] = "9",
                ["Cratis:Chronicle:ConnectedClients:ObserveIntervalSeconds"] = "3",
                ["Cratis:Chronicle:ConnectedClients:KeepAliveIntervalSeconds"] = "4",
                ["Cratis:Chronicle:ConnectedClients:GraceSeconds"] = "6",
                ["Cratis:Chronicle:Overload:Enabled"] = "false",
                ["Cratis:Chronicle:Overload:MaxOldestPendingCallAgeSeconds"] = "8",
                ["Cratis:Chronicle:Overload:MaxPendingCalls"] = "12",
                ["Cratis:Chronicle:Overload:MaxRunningCalls"] = "13",
                ["Cratis:Chronicle:Overload:RecoverySeconds"] = "14",
                ["Cratis:Chronicle:Webhooks:RetryDelaySeconds"] = "7",
                ["Cratis:Chronicle:Webhooks:CircuitBreakerSamplingDurationSeconds"] = "45",
                ["Cratis:Chronicle:Webhooks:CircuitBreakerBreakDurationSeconds"] = "20",
                ["Cratis:Chronicle:Webhooks:RequestTimeoutSeconds"] = "90",
                ["Cratis:Chronicle:Webhooks:TestTimeoutSeconds"] = "15",
                ["Cratis:Chronicle:Sql:LiveQueryPollIntervalSeconds"] = "6",
                ["Cratis:Chronicle:Sql:LiveQueryPush"] = "true",
                ["Cratis:Chronicle:Sql:LiveQueryPushPollIntervalSeconds"] = "45",
                ["Cratis:Chronicle:Sql:LiveQueryMinimumIntervalMilliseconds"] = "500",
                ["Cratis:Chronicle:Storage:PostgreSqlEntra:Enabled"] = "true",
                ["Cratis:Chronicle:Storage:PostgreSqlEntra:ManagedIdentityClientId"] = "managed-identity-client-id",
                ["Cratis:Chronicle:Storage:PostgreSqlPooling:MaxPoolSize"] = "12",
                ["Cratis:Chronicle:Storage:PostgreSqlPooling:ConnectionIdleLifetimeSeconds"] = "25",
                ["Cratis:Chronicle:Storage:PostgreSqlPooling:ConnectionPruningIntervalSeconds"] = "4",
                ["Cratis:Chronicle:Observers:SubscriptionReadyTimeout"] = "8",
                ["Cratis:Chronicle:Observers:MaxConcurrentRegistrations"] = "4",
                ["Cratis:Chronicle:Observers:MaxConcurrentSubscriptions"] = "6",
                ["Cratis:Chronicle:Events:LargeReadWarningEvents"] = "23",
                ["Cratis:Chronicle:Events:LargeReadWarningContentCharacters"] = "345",
                ["Cratis:Chronicle:Events:QueueDepletionWaitTimeoutMilliseconds"] = "750",
                ["Cratis:Chronicle:Events:CausationPropertyRetention"] = "Omit",
                ["Cratis:Chronicle:Health:Port"] = "8080",
                ["Cratis:Chronicle:Health:Tls"] = "false",
                ["Cratis:Chronicle:Health:Exclusive"] = "true",
                ["Cratis:Chronicle:Features:SkipUnchangedProjectionDefinitionWrites"] = "true"
            })
            .Build()
            .GetSection(ChronicleOptions.SectionPath)
            .Bind(_options);
    }

    [Fact] void should_skip_unchanged_projection_definition_writes() => _options.Features.SkipUnchangedProjectionDefinitionWrites.ShouldBeTrue();
    [Fact] void should_bind_the_revise_interval() => _options.ConnectedClients.ReviseIntervalSeconds.ShouldEqual(11);
    [Fact] void should_bind_the_subscription_check_interval() => _options.ConnectedClients.SubscriptionCheckIntervalSeconds.ShouldEqual(120);
    [Fact] void should_bind_the_subscription_settle_window() => _options.ConnectedClients.SubscriptionSettleSeconds.ShouldEqual(45);
    [Fact] void should_bind_the_reservation_ttl() => _options.ConnectedClients.ReservationTtlSeconds.ShouldEqual(42);
    [Fact] void should_bind_the_stale_threshold() => _options.ConnectedClients.StaleThresholdSeconds.ShouldEqual(9);
    [Fact] void should_bind_the_observe_interval() => _options.ConnectedClients.ObserveIntervalSeconds.ShouldEqual(3);
    [Fact] void should_bind_the_keep_alive_interval() => _options.ConnectedClients.KeepAliveIntervalSeconds.ShouldEqual(4);
    [Fact] void should_bind_the_grace() => _options.ConnectedClients.GraceSeconds.ShouldEqual(6);
    [Fact] void should_bind_overload_enabled() => _options.Overload.Enabled.ShouldBeFalse();
    [Fact] void should_bind_the_oldest_pending_call_age() => _options.Overload.MaxOldestPendingCallAgeSeconds.ShouldEqual(8);
    [Fact] void should_bind_the_pending_calls() => _options.Overload.MaxPendingCalls.ShouldEqual(12);
    [Fact] void should_bind_the_running_calls() => _options.Overload.MaxRunningCalls.ShouldEqual(13);
    [Fact] void should_bind_the_recovery() => _options.Overload.RecoverySeconds.ShouldEqual(14);
    [Fact] void should_bind_the_retry_delay() => _options.Webhooks.RetryDelaySeconds.ShouldEqual(7);
    [Fact] void should_bind_the_circuit_breaker_sampling_duration() => _options.Webhooks.CircuitBreakerSamplingDurationSeconds.ShouldEqual(45);
    [Fact] void should_bind_the_circuit_breaker_break_duration() => _options.Webhooks.CircuitBreakerBreakDurationSeconds.ShouldEqual(20);
    [Fact] void should_bind_the_request_timeout() => _options.Webhooks.RequestTimeoutSeconds.ShouldEqual(90);
    [Fact] void should_bind_the_webhook_test_timeout() => _options.Webhooks.TestTimeoutSeconds.ShouldEqual(15);
    [Fact] void should_enable_native_postgresql_entra_authentication() => _options.Storage.PostgreSqlEntra.Enabled.ShouldBeTrue();
    [Fact] void should_bind_the_postgresql_managed_identity_client_id() => _options.Storage.PostgreSqlEntra.ManagedIdentityClientId.ShouldEqual("managed-identity-client-id");
    [Fact] void should_bind_the_postgresql_max_pool_size() => _options.Storage.PostgreSqlPooling.MaxPoolSize.ShouldEqual(12);
    [Fact] void should_bind_the_postgresql_connection_idle_lifetime() => _options.Storage.PostgreSqlPooling.ConnectionIdleLifetimeSeconds.ShouldEqual(25);
    [Fact] void should_bind_the_postgresql_connection_pruning_interval() => _options.Storage.PostgreSqlPooling.ConnectionPruningIntervalSeconds.ShouldEqual(4);
    [Fact] void should_bind_the_live_query_poll_interval() => _options.Sql.LiveQueryPollIntervalSeconds.ShouldEqual(6);
    [Fact] void should_bind_live_query_push() => _options.Sql.LiveQueryPush.ShouldBeTrue();
    [Fact] void should_bind_the_live_query_push_poll_interval() => _options.Sql.LiveQueryPushPollIntervalSeconds.ShouldEqual(45);
    [Fact] void should_bind_the_live_query_minimum_interval() => _options.Sql.LiveQueryMinimumIntervalMilliseconds.ShouldEqual(500);
    [Fact] void should_bind_the_subscription_ready_timeout() => _options.Observers.SubscriptionReadyTimeout.ShouldEqual(8);
    [Fact] void should_bind_the_max_concurrent_registrations() => _options.Observers.MaxConcurrentRegistrations.ShouldEqual(4);
    [Fact] void should_bind_the_max_concurrent_subscriptions() => _options.Observers.MaxConcurrentSubscriptions.ShouldEqual(6);
    [Fact] void should_bind_the_queue_depletion_wait_timeout() => _options.Events.QueueDepletionWaitTimeoutMilliseconds.ShouldEqual(750);
    [Fact] void should_bind_the_causation_property_retention() => _options.Events.CausationPropertyRetention.ShouldEqual(CausationPropertyRetention.Omit);
    [Fact] void should_bind_the_health_port() => _options.Health.Port.ShouldEqual(8080);
    [Fact] void should_bind_health_tls() => _options.Health.Tls.ShouldBeFalse();
    [Fact] void should_bind_health_exclusive() => _options.Health.Exclusive.ShouldBeTrue();
    [Fact] void should_bind_the_large_read_event_threshold() => _options.Events.LargeReadWarningEvents.ShouldEqual(23);
    [Fact] void should_bind_the_large_read_character_threshold() => _options.Events.LargeReadWarningContentCharacters.ShouldEqual(345);
}
