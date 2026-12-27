# Working in RunCoach

Read [the architecture](docs/architecture.md) and the [contribution guide](CONTRIBUTING.md). Read [the API guide](backend/AGENTS.md) or [the web guide](frontend/AGENTS.md) before changing files in that folder.

The pinned issue [Start here](https://github.com/leehopper/personal-running-coach/issues/38) lists the work in order and how it moves. The first open item is next. Leave unfinished work in a draft pull request that says what works, what is left and the next step.

- Keep pace, units, load, scheduling rules and safety checks deterministic. Treat model output as a proposal.
- Keep runner text out of system instructions, logs and traces. Use the existing sanitizers.
- Preserve event names, serialized values and tenant boundaries.
- Use generic pace-zone language in the product. See [NOTICE](NOTICE).
- Use Replay for eval tests. Live recording requires an intentional change and a separate API key.

Keep local environment files, credentials and signing keys out of logs, prompts and commits. Use placeholder values in examples.

Keep agent guidance in these `AGENTS.md` files. Claude Code reads them from version 2.1.281. By default it stops if it finds a `CLAUDE.md`, `.claude/CLAUDE.md` or `CLAUDE.local.md` in the working folder or one above.
