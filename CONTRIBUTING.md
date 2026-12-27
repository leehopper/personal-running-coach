# Contributing

Thanks for your interest. Open an issue before a large change, so we can agree on the approach first. Please follow the [code of conduct](CODE_OF_CONDUCT.md), and report vulnerabilities [privately](SECURITY.md).

Start with the [quick start](README.md#quick-start). Run the API and Vite on the host. Compose supplies PostgreSQL. Keep local settings and keys out of source control.

## Local HTTPS is required

The browser sends secure host cookies over HTTPS. Keep the API on port 5001 and Vite on 5173. Vite forwards `/api` to the API. For a trusted Vite certificate, install mkcert and run these commands in `frontend/`.

```sh
mkdir -p .cert
mkcert -install
mkcert -cert-file .cert/cert.pem -key-file .cert/key.pem localhost 127.0.0.1 ::1
```

## Running the frontend

Run `npm ci` in `frontend/`. Use `npm run dev` for the local server. Run `npm run build`, `npx vitest run`, `npx eslint .` and `npx prettier --check .` before submitting changes. With the API running, install Chromium with `npx playwright install chromium` and run `npm run e2e`. Without an Anthropic key, start the API with `Anthropic__ApiKey=placeholder`: the browser tests stub every AI reply. CI runs them the same way.

## API changes

From the root, run `dotnet tool restore` and `dotnet build backend/RunCoach.slnx -c Release`. Release builds emit [the OpenAPI schema](backend/openapi/swagger.json). Run `npm run codegen` in `frontend/` and include the regenerated client and schema with the contract change. CI checks both for drift.

Run `dotnet test --solution backend/RunCoach.slnx` with Docker available. Changes to prompts, schemas, models or assembled messages can invalidate the [eval fixtures](docs/architecture.md#eval-cache). Review changed answers and their metadata before committing them.

## Pull requests

Use Conventional Commits. One example is `fix(plan): preserve the Sunday workout after a retry`.

Describe the runner-visible change, the reason and the checks you ran. Include screenshots for visual changes. Keep changes to stored events backward compatible. See the [review checklist](REVIEW.md).

Never include keys, real training data or health details, in issues and pull requests too.

Contributions are licensed under [Apache 2.0](LICENSE). Changes to the [coaching prompts](backend/src/RunCoach.Api/Prompts/README.md) are licensed under [CC BY-NC-SA 4.0](backend/src/RunCoach.Api/Prompts/LICENSE), and by sending one you also let the maintainer license it to others on separate terms.

To use local hooks, run `npm ci` then `npx lefthook install` at the root. The OpenTelemetry configuration check also needs Python 3 and PyYAML. Use a separate virtual environment for Python dependencies.

## Eval fixtures

Sam's 13 scenarios are adapted: the profile was revised after the answers were recorded, and matching mentions in the answers were updated. The model did not generate fresh answers for the revised profile.

Tests replay cached answers by default, even when a key is present. Only `EVAL_CACHE_MODE=Record` makes live calls. Run `bash backend/tests/scripts/check-prompt-hashes.sh` from the repository root. The manifest checks YAML bytes. Changes to the runner or model settings can also cause cache misses.

Live recording requires an Anthropic key. It sends data to Anthropic and can incur charges. Only record intentional model input changes. Inspect the results before committing them.
