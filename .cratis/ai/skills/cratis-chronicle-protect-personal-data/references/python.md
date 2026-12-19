<!-- cratis-ai-managed: skills/cratis-chronicle-protect-personal-data/references/python.md -->
# Python: protect personal data

The Python client has no compliance or encryption support: it cannot mark a member as personal, encrypt it or erase it. Do not put personal data in an event or a key (an `append_once` idempotency key is retained) that this client writes. Record such facts from a supported client or the owning service, which applies the compliance rules, and keep personal data out of logs, `repr` and exception text in the Python process.
