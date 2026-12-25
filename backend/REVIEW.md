# API review

## Marten event-stream identity

Derive stable stream IDs with the existing namespace and purpose. Check tenant scope on every read, append and replay. Keep version mappings for old events and test projection rebuilds. Explicit enum values and event names are stored data.

## Transactions

Use the handler's session. Stage the idempotency marker after the events it represents. Verify that a caught error cannot commit a partial change. A lost race must return the existing result or a retryable error. Exercise database behavior with the integration fixtures.

## HTTP and coaching

Check the cookie and antiforgery contract for each mutation. Keep error payloads stable. Verify that streamed errors end the turn. Check prompt escaping, the safety tier and the complete resulting week before accepting a revision.
