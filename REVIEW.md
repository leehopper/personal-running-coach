# Review checklist

- Can another runner see or change this data? Check both persistence paths, the request identity and the cache key.
- Can a double submit, disconnect or retry duplicate a log, reply or plan change?
- Do safety checks still run before a free-text model call? Can an invalid or incomplete response change the plan?
- Does the change preserve old events, units, training dates and the generated client?
- Do the tests exercise the runner's entry point and the error path?

See [API review](backend/REVIEW.md) and [web review](frontend/REVIEW.md).
