<!-- cratis-ai-managed: skills/cratis-arc-declare-operation/references/python.md -->
# Python: declare an operation

Arc for Python has no command-operation runner. A provider action performed in the handler is not enrolled for compensation if later processing fails. If the action must precede the commit and support reversal, route both the action and the commit through the owning service on a host with operation support. If the business accepts changing the timing, react to a committed fact instead (`cratis-chronicle-react-to-fact`). A failed or missing HTTP response does not establish whether to reverse the action.
