<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/python.md -->
# Python: publish a contract

The Python client cannot declare outbox, inbox or webhook publication, and event store subscriptions, seeding and jobs are not available. Publish from a supported client or the Chronicle CLI. A Python service can receive a published contract as an ordinary HTTP request handler: validate the payload against the published shape and treat a replay as normal, deduplicating by the event's sequence number or your own key.
