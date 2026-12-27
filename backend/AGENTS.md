# API conventions

Use the module that owns the data. Keep controllers focused on HTTP and authorization. Use a Wolverine handler for writes that span projections. Pass cancellation tokens to I/O.

Keep pace, intensity, conversions and thresholds in Training. The coaching adapter owns SDK calls, retries and structured output. Validate model proposals before appending events. Test both acceptance and rejection.

Run the solution build and Replay checks in [CONTRIBUTING.md](../CONTRIBUTING.md). For schema changes, generate the EF migration with the right context. Inspect the SQL and the snapshot together.

Keep existing migrations intact. Generate a new migration to undo a change. Let EF update the snapshot and apply the migration to a local database before submitting.
