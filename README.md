# RunCoach

RunCoach is an AI running coach. It builds a training plan around your goal and revises upcoming workouts as you log runs. It is a personal project and a training aid, not medical advice.

![The Today screen in light and dark, with sample data: a strides workout, this week's days and the next run](docs/images/today.png)

The browser app, Split, shows your plan and workout history. You can log a scheduled or extra run, regenerate a plan, switch between kilometers and miles, and ask the coach about changes. In chat you can review a draft workout before saving it.

C# computes pace zones, weekly distance and a rolling score for missed or under-target runs. Claude proposes workouts and writes coach replies. The API checks model proposals against safety and distance limits. It can move a missed key session without contacting Claude.

The app uses ASP.NET Core on .NET 10, PostgreSQL, React 19 and Vite. [How it works](docs/architecture.md)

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

**Model access.** Registration, login and the health check work without a model key. For plan generation, coach replies and model-assisted changes, set `Anthropic__ApiKey` in the API terminal before startup. These requests send coaching context to Anthropic and can incur charges.

**Browser sessions.** The app signs in with an HttpOnly cookie. It gets an antiforgery token from `GET /api/v1/auth/xsrf` and sends it as `X-XSRF-TOKEN` on writes. Login issues a cookie. The browser stores no JWT. The API also registers an optional bearer scheme.

## Tests

Backend integration tests start PostgreSQL through Testcontainers. Keep Docker running. Replay is the default. It uses the checked-in model answers and never calls the API, even when a key is present. Sam's 13 scenarios are adapted: the profile was revised after the answers were recorded, and matching mentions in the answers were updated. The model did not generate fresh answers for the revised profile. See [the eval cache](docs/architecture.md#eval-cache) for what a miss means.

```sh
dotnet test --solution backend/RunCoach.slnx
(cd frontend && npm run build && npx vitest run && npx eslint . && npx prettier --check .)
```

See [Contributing](CONTRIBUTING.md) for local HTTPS, API generation and review checks.

## Reuse

The code uses [Apache 2.0](LICENSE). The [coaching prompt YAML](backend/src/RunCoach.Api/Prompts/README.md) uses [CC BY-NC-SA 4.0](backend/src/RunCoach.Api/Prompts/LICENSE). Commercial deployments need their own prompts or separate permission. See [NOTICE](NOTICE) for the pace equations, attribution and trademark disclaimer.
