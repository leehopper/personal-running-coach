# RunCoach

[![CI](https://github.com/leehopper/personal-running-coach/actions/workflows/ci.yml/badge.svg)](https://github.com/leehopper/personal-running-coach/actions/workflows/ci.yml)
[![License: Apache 2.0](https://img.shields.io/badge/License-Apache_2.0-blue.svg)](LICENSE)

RunCoach is an AI running coach. It builds a training plan around your goal and can revise the coming days as you log runs. It is a personal project and a training aid, not medical advice.

![The Today screen in light and dark, with sample data: a strides workout, this week's days and the next run](docs/images/today.png)

The browser app, Split, shows your plan and workout history. You can log a scheduled or extra run, regenerate a plan, switch between kilometers and miles, and ask the coach about changes. In chat you can review a draft workout before saving it.

Claude proposes the workouts, including their distances and paces, and writes coach replies. C# checks each proposal before it reaches the plan: the phases and race date, the run days and workout types, and the weekly distance of a revised week. It also keeps a rolling score for missed or under-target runs, and can move a missed key session without contacting Claude.

The app uses ASP.NET Core on .NET 10, PostgreSQL, React 19 and Vite. [How it works](docs/architecture.md)

## Status

RunCoach is in development and runs on your own machine. You can't train with it for more than a week yet.

- **Only the first week has daily workouts.** A new plan covers the whole training period and outlines four weeks, but the daily workouts stop at the end of the current Sunday-to-Saturday week. After that there is no workout to show and nothing for a logged run to change.
- **The app needs a model key to be useful.** Without one you can register, but you can't build a plan, and the main screens wait for a plan. If you already have one, saving a run shows an error although the run is stored, and the coach timeline doesn't load.
- **The model still sets the paces.** The code has a pace-zone calculator, but plans don't use it yet.
- **A saved run can't be edited or deleted,** and runs can't be imported from a watch or another app.
- **It isn't ready to host.** Read the [known limits](SECURITY.md#known-limits) first.

The tests use recorded or stand-in model answers. The current version hasn't been checked from start to finish against a live model. [Start here](https://github.com/leehopper/personal-running-coach/issues/1) lists what is planned.

## Quick start

Install the .NET 10 SDK, Node 22.12+ with npm, and Docker with Compose. Run these commands from the repository root in a POSIX shell. Compose checks the certificate password even when you start just PostgreSQL.

```sh
cp .env.example .env
docker compose up -d --wait postgres
dotnet dev-certs https --trust
dotnet restore backend/RunCoach.slnx
(cd frontend && npm ci)
```

In the same terminal, start the API. The host process needs its own connection string. Development applies migrations at startup.

```sh
export ConnectionStrings__runcoach='Host=localhost;Port=5432;Database=runcoach;Username=runcoach;Password=runcoach_dev'
dotnet run --project backend/src/RunCoach.Api --launch-profile https
```

In a second terminal, run `cd frontend && npm run dev`. Open <https://localhost:5173> and accept the local certificate if prompted. Check API liveness at <https://localhost:5001/health>.

**Model access.** Registration, login, saving and viewing runs, and loading the coach timeline work without a model key. A review that needs the model reports that it failed, and the run stays saved. For the rest, set `Anthropic__ApiKey` in the API terminal before startup. Building a plan, chatting with the coach and reviewing a logged run can send coaching context to Anthropic and incur charges.

**Browser sessions.** The app signs in with an HttpOnly cookie. It gets an antiforgery token from `GET /api/v1/auth/xsrf` and sends it as `X-XSRF-TOKEN` on writes. Login issues a cookie. The browser stores no JWT. The API also registers an optional bearer scheme.

## Tests

Backend integration tests start PostgreSQL through Testcontainers. Keep Docker running. Replay is the default. It uses the checked-in model answers and never calls the API, even when a key is present. Sam's 13 scenarios are adapted: the profile was revised after the answers were recorded, and matching mentions in the answers were updated. The model did not generate fresh answers for the revised profile. See [the eval cache](docs/architecture.md#eval-cache) for what a miss means.

```sh
dotnet test --solution backend/RunCoach.slnx
(cd frontend && npm run build && npx vitest run && npx eslint . && npx prettier --check .)
```

See [Contributing](CONTRIBUTING.md) for local HTTPS, API generation and review checks.

## Contributing and security

Bug reports and pull requests are welcome. Read [Contributing](CONTRIBUTING.md) and the [code of conduct](CODE_OF_CONDUCT.md) first. Report a vulnerability [privately](SECURITY.md), not in an issue.

## Reuse

The code uses [Apache 2.0](LICENSE). The [coaching prompt YAML](backend/src/RunCoach.Api/Prompts/README.md) uses [CC BY-NC-SA 4.0](backend/src/RunCoach.Api/Prompts/LICENSE). Commercial deployments need their own prompts or separate permission. See [NOTICE](NOTICE) for the pace equations, attribution and trademark disclaimer.
