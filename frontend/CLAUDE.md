# Web conventions

Use TypeScript and the existing feature modules. Put shared server state in RTK Query. Derive form schemas from the generated validators where the wire format matches. Keep handwritten aliases in the API barrel.

Use the shared query wrapper for cookies and antiforgery. Keep the stream parser separate. Format distances and paces through the unit helpers. Use the semantic theme tokens and test both themes.

Run the [frontend checks](../CONTRIBUTING.md#running-the-frontend) from this directory. The build runs code generation first.
