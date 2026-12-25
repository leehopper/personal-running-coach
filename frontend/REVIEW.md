# Web review

- Test loading, empty, error and retry states. Keep the same request ID when retrying the same write.
- Check cache invalidation after a log, unit change, plan regeneration and sign-out. Keep data isolated across sessions.
- Verify keyboard access, focus, names and live announcements. Run `npm run check-contrast` for color changes.
- Test kilometers and miles, a browser outside UTC and a long scripted safety response.
- Check the generated types against the API. Keep mock responses consistent with the wire format.
