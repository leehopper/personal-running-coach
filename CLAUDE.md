# Working in RunCoach

Read [the architecture](docs/architecture.md) and the [contribution guide](CONTRIBUTING.md). Use the module guides for backend and frontend conventions.

- Keep pace, units, load, scheduling rules and safety checks deterministic. Treat model output as a proposal.
- Keep runner text out of system instructions, logs and traces. Use the existing sanitizers.
- Preserve event names, serialized values and tenant boundaries.
- Use generic pace-zone language in the product. See [NOTICE](NOTICE).
- Use Replay for eval tests. Live recording requires an intentional change and a separate API key.

Keep local environment files, credentials and signing keys out of logs, prompts and commits. Use placeholder values in examples.
