// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration.for_ConfigurationForObserverProvider;

public class when_resolving_subscriber_timeout_overrides : given.a_provider_with_retry_overrides
{
    const string TimeoutOnlyKey = "webhook#my-store#Default#event-log";

    void Establish()
    {
        _options.ObserverSubscriberTimeouts[FullKey] = 90;
        _options.ObserverSubscriberTimeouts[TimeoutOnlyKey] = 10;
    }

    [Theory]
    [InlineData(TimeoutOnlyKey, 10, false)]
    [InlineData(FullKey, 90, true)]
    public async Task should_change_only_the_configured_settings(string key, int seconds, bool overridesRetry)
    {
        var result = await _provider.GetFor(key);
        result.SubscriberTimeout.ShouldEqual(seconds);
        result.MaxRetryAttempts.ShouldEqual(overridesRetry ? 2 : _global.MaxRetryAttempts);
        result.BackoffDelay.ShouldEqual(overridesRetry ? 5 : _global.BackoffDelay);
        result.ExponentialBackoffDelayFactor.ShouldEqual(overridesRetry ? 3 : _global.ExponentialBackoffDelayFactor);
        result.MaximumBackoffDelay.ShouldEqual(overridesRetry ? 120 : _global.MaximumBackoffDelay);

        string[] changedProperties =
        [
            nameof(Observers.SubscriberTimeout), nameof(Observers.MaxRetryAttempts), nameof(Observers.BackoffDelay),
            nameof(Observers.ExponentialBackoffDelayFactor), nameof(Observers.MaximumBackoffDelay)
        ];
        foreach (var property in typeof(Observers).GetProperties().Where(_ => !changedProperties.Contains(_.Name)))
        {
            property.GetValue(result).ShouldEqual(property.GetValue(_global));
        }
    }

    [Theory]
    [InlineData("webhook")]
    [InlineData("Webhook#my-store#Default#event-log")]
    [InlineData("webhook#another-store#Default#event-log")]
    [InlineData("webhook#my-store#another-namespace#event-log")]
    [InlineData("webhook#my-store#Default#another-sequence")]
    public async Task should_inherit_the_unmodified_global_settings_without_an_exact_key(string key)
    {
        await _provider.GetFor(TimeoutOnlyKey);
        await _provider.GetFor(FullKey);
        var inherited = await _provider.GetFor(key);
        inherited.ShouldBeSame(_global);
        inherited.SubscriberTimeout.ShouldEqual(11);
    }
}
