# Pin both images by digest. For local development, run the API on the host.
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build

# Avoid ARM vector instructions that can trap under virtualization.
ENV DOTNET_EnableArm64Sve=0 \
    DOTNET_EnableArm64Sve2=0 \
    DOTNET_EnableArm64SveAes=0 \
    DOTNET_EnableArm64SveSha3=0 \
    DOTNET_EnableArm64SveSm4=0 \
    DOTNET_EnableEmbeddedMasking=0

WORKDIR /src

COPY Directory.Build.props Directory.Packages.props RunCoach.slnx ./
COPY src/RunCoach.Api/RunCoach.Api.csproj src/RunCoach.Api/
COPY tests/RunCoach.Api.Tests/RunCoach.Api.Tests.csproj tests/RunCoach.Api.Tests/
RUN dotnet restore RunCoach.slnx

COPY . .
# The OpenAPI step needs the repo root's tool manifest, which is outside this
# build context, and the image doesn't use its output.
RUN dotnet publish src/RunCoach.Api/RunCoach.Api.csproj -c Release -o /app/publish --no-restore -p:EmitOpenApi=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:7307feb1b08419ff3d001b9f0280fbc090f5ec31f8de3caddac5b460e9e284a9 AS runtime

WORKDIR /app
COPY --from=build /app/publish .

# Default runtime posture is plain HTTP on :5000, a minimal baseline that
# builds run in any CI or non-Compose context. For local Docker Compose dev
# `docker-compose.yml` overrides these defaults to terminate HTTPS on :5001
# using a dev cert mounted from the host, which is what `__Host-` cookies
# and antiforgery require.
EXPOSE 5000
ENV ASPNETCORE_URLS=http://+:5000
HEALTHCHECK --interval=10s --timeout=5s --retries=3 CMD curl -f http://localhost:5000/health || exit 1
USER $APP_UID
ENTRYPOINT ["dotnet", "RunCoach.Api.dll"]
