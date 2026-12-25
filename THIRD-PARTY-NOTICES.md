# Third-Party Notices

This list covers direct dependencies of the API, backend tests, frontend and repository tools. Transitive dependencies are outside its scope. Versions come from the local NuGet restore and npm lock files. Licenses come from installed package metadata and license files.

The project uses [Apache-2.0](LICENSE). The [coaching prompts](backend/src/RunCoach.Api/Prompts/LICENSE) use CC-BY-NC-SA-4.0. See [NOTICE](NOTICE) for attribution.

See [font licenses](THIRD-PARTY-LICENSES.md) for the bundled fonts.

## Backend and tests

| Component | Version | License |
| --- | --- | --- |
| Anthropic | 12.45.0 | MIT |
| Aspire.Npgsql | 13.5.3 | MIT |
| coverlet.MTP | 10.0.1 | MIT |
| FluentAssertions | 8.10.0 | Xceed Community License Agreement for Fluent Assertions (non-commercial use) |
| Marten | 9.31.2 | MIT |
| Marten.EntityFrameworkCore | 9.31.2 | MIT |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.16 | MIT |
| Microsoft.AspNetCore.DataProtection.EntityFrameworkCore | 10.0.16 | MIT |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.16 | MIT |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | MIT |
| Microsoft.EntityFrameworkCore.Design | 10.0.16 | MIT |
| Microsoft.Extensions.AI.Evaluation | 10.9.0 | MIT |
| Microsoft.Extensions.AI.Evaluation.Quality | 10.9.0 | MIT |
| Microsoft.Extensions.AI.Evaluation.Reporting | 10.9.0 | MIT |
| Microsoft.Extensions.Configuration.EnvironmentVariables | 10.0.16 | MIT |
| Microsoft.Extensions.Configuration.Json | 10.0.16 | MIT |
| Microsoft.Extensions.Configuration.UserSecrets | 10.0.16 | MIT |
| Microsoft.Extensions.TimeProvider.Testing | 10.9.0 | MIT |
| Microsoft.Testing.Extensions.TrxReport | 2.2.2 | MIT |
| Microsoft.Testing.Platform.MSBuild | 2.2.2 | MIT |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.3 | PostgreSQL |
| NSubstitute | 6.2.0 | BSD-3-Clause |
| OpenTelemetry | 1.18.0 | Apache-2.0 |
| OpenTelemetry.Api | 1.18.0 | Apache-2.0 |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | 1.18.0 | Apache-2.0 |
| OpenTelemetry.Extensions.Hosting | 1.18.0 | Apache-2.0 |
| OpenTelemetry.Instrumentation.AspNetCore | 1.18.0 | Apache-2.0 |
| OpenTelemetry.Instrumentation.Http | 1.18.0 | Apache-2.0 |
| Respawn | 7.0.0 | Apache-2.0 |
| Swashbuckle.AspNetCore | 10.2.3 | MIT |
| Testcontainers.PostgreSql | 4.14.0 | MIT |
| WolverineFx | 6.17.0 | MIT |
| WolverineFx.EntityFrameworkCore | 6.17.0 | MIT |
| WolverineFx.Marten | 6.17.0 | MIT |
| WolverineFx.RuntimeCompilation | 6.17.0 | MIT |
| xunit.v3.assert | 4.0.0 | Apache-2.0 |
| xunit.v3.core.mtp-v2 | 3.2.2 | Apache-2.0 |
| YamlDotNet | 18.1.2 | MIT |

## Frontend

| Component | Version | License |
| --- | --- | --- |
| @fontsource/barlow | 5.3.0 | OFL-1.1 |
| @fontsource/barlow-condensed | 5.3.0 | OFL-1.1 |
| @fontsource/ibm-plex-mono | 5.3.0 | OFL-1.1 |
| @hookform/resolvers | 5.9.1 | MIT |
| @opentelemetry/api | 1.9.1 | Apache-2.0 |
| @opentelemetry/core | 2.11.0 | Apache-2.0 |
| @opentelemetry/exporter-trace-otlp-http | 0.222.0 | Apache-2.0 |
| @opentelemetry/instrumentation | 0.222.0 | Apache-2.0 |
| @opentelemetry/instrumentation-fetch | 0.222.0 | Apache-2.0 |
| @opentelemetry/resources | 2.11.0 | Apache-2.0 |
| @opentelemetry/sdk-trace-base | 2.11.0 | Apache-2.0 |
| @opentelemetry/sdk-trace-web | 2.11.0 | Apache-2.0 |
| @opentelemetry/semantic-conventions | 1.43.0 | Apache-2.0 |
| @reduxjs/toolkit | 2.12.0 | MIT |
| @tailwindcss/vite | 4.3.3 | MIT |
| class-variance-authority | 0.7.1 | Apache-2.0 |
| clsx | 2.1.1 | MIT |
| lucide-react | 1.39.0 | ISC |
| radix-ui | 1.6.7 | MIT |
| react | 19.2.8 | MIT |
| react-dom | 19.2.8 | MIT |
| react-error-boundary | 6.1.4 | MIT |
| react-hook-form | 7.87.0 | MIT |
| react-redux | 9.3.0 | MIT |
| react-router-dom | 7.18.8 | MIT |
| sonner | 2.0.8 | MIT |
| tailwind-merge | 3.6.0 | MIT |
| tailwindcss | 4.3.3 | MIT |
| tw-animate-css | 1.4.0 | MIT |
| zod | 4.6.7 | MIT |

## Frontend development

| Component | Version | License |
| --- | --- | --- |
| @eslint/js | 9.39.5 | MIT |
| @orval/zod | 8.55.0 | MIT |
| @playwright/test | 1.62.1 | Apache-2.0 |
| @rtk-query/codegen-openapi | 2.2.0 | MIT |
| @testing-library/jest-dom | 7.0.1 | MIT |
| @testing-library/react | 16.3.3 | MIT |
| @testing-library/user-event | 14.6.6 | MIT |
| @types/node | 26.4.1 | MIT |
| @types/react | 19.2.18 | MIT |
| @types/react-dom | 19.2.5 | MIT |
| @vitejs/plugin-basic-ssl | 2.3.0 | MIT |
| @vitejs/plugin-react | 6.1.1 | MIT |
| @vitest/coverage-v8 | 4.1.11 | MIT |
| esbuild-runner | 2.2.2 | Apache License 2.0 |
| eslint | 9.39.5 | MIT |
| eslint-config-prettier | 10.1.8 | MIT |
| eslint-plugin-react-hooks | 7.1.1 | MIT |
| eslint-plugin-react-refresh | 0.5.5 | MIT |
| eslint-plugin-sonarjs | 4.2.3 | LGPL-3.0-only |
| fontaine | 0.8.1 | MIT |
| globals | 17.15.1 | MIT |
| jsdom | 30.0.1 | MIT |
| orval | 8.55.0 | MIT |
| prettier | 3.9.6 | MIT |
| tsx | 4.23.13 | MIT |
| typescript | 5.9.3 | Apache-2.0 |
| typescript-eslint | 8.77.0 | MIT |
| vite | 8.4.5 | MIT |
| vitest | 4.1.11 | MIT |

## Repository tools

| Component | Version | License |
| --- | --- | --- |
| @commitlint/cli | 20.5.0 | MIT |
| @commitlint/config-conventional | 20.5.0 | MIT |
| lefthook | 2.1.4 | MIT |
