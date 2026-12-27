# Security policy

## Report a vulnerability

Report it privately through [GitHub's advisory form](https://github.com/leehopper/personal-running-coach/security/advisories/new). Please don't open a public issue. Include the commit, the part of the app involved and the smallest steps that show the problem. Use made-up runner data, and remove keys and tokens from anything you attach.

Fixes go to `main`. There are no releases to patch.

## In scope

- One runner reading or changing another runner's data
- A bypass of sign-in, the session cookie or the antiforgery check
- A key, password or runner's text that reaches a log, a trace or an error response
- Runner text that gets the model to change a plan past the checks in code
- A workflow in this repository that untrusted input can control

## Known limits

RunCoach is built to run on your own machine. Don't put it on the public internet as it stands.

- Anyone who can reach the app can register.
- Failed sign-ins don't lock an account, and there is no password reset.
- Nothing caps what model calls can cost. Set a spending limit on your API key.
- The passwords in `docker-compose.yml` are for local use only.
- The [safety gate](docs/architecture.md#after-a-workout) matches keywords and can miss a symptom. It doesn't check runs that aren't on the plan. Report missed wording as a normal bug.
