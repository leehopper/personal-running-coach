using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunCoach.Api.Infrastructure;
using RunCoach.Api.Modules.Coaching.Onboarding.Models;
using RunCoach.Api.Modules.Identity.Contracts;
using RunCoach.Api.Modules.Settings;
using RunCoach.Api.Tests.Infrastructure;

namespace RunCoach.Api.Tests.Modules.Settings;

/// <summary>
/// Tests reading and updating the authenticated runner's display units and time zone.
/// </summary>
[Collection("Integration")]
[Trait("Category", "Integration")]
public class SettingsControllerIntegrationTests(RunCoachAppFactory factory)
    : DbBackedIntegrationTestBase(factory)
{
    private const string StrongPassword = "Str0ngTestPassw0rd!";
    private const string AntiforgeryCookieName = AuthCookieNames.Antiforgery;
    private const string AntiforgeryRequestCookieName = AuthCookieNames.AntiforgeryRequest;
    private const string AntiforgeryHeaderName = AuthCookieNames.AntiforgeryHeader;
    private const string UnitsPath = "/api/v1/settings/units";
    private const string TimeZonePath = "/api/v1/settings/time-zone";

    private static readonly Uri BaseUri = new("https://localhost");

    [Fact]
    public async Task GetUnits_RowLessUser_ReturnsDefaultKilometers()
    {
        // Arrange. A freshly registered user who has never set a preference.
        var ct = TestContext.Current.CancellationToken;
        var (client, _, _) = await RegisterLoginAndPrimeAsync();

        // Act
        var response = await client.GetAsync(UnitsPath, ct);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: "a row-less user reads a default, never a 404");
        var body = await response.Content.ReadFromJsonAsync<UnitPreferenceDto>(cancellationToken: ct);
        body.Should().NotBeNull();
        body.PreferredUnits.Should().Be(PreferredUnits.Kilometers);
    }

    [Fact]
    public async Task PutThenGet_RoundTripsPreference_LastWriteWins()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (client, _, token) = await RegisterLoginAndPrimeAsync();

        // Act. Set Miles, then read it back, then flip to Kilometers and read again.
        var putMiles = await PutUnitsAsync(client, token, PreferredUnits.Miles, ct);
        var afterMiles = await client.GetAsync(UnitsPath, ct);
        var putKm = await PutUnitsAsync(client, token, PreferredUnits.Kilometers, ct);
        var afterKm = await client.GetAsync(UnitsPath, ct);

        // Assert
        putMiles.StatusCode.Should().Be(HttpStatusCode.OK);
        (await afterMiles.Content.ReadFromJsonAsync<UnitPreferenceDto>(cancellationToken: ct))!
            .PreferredUnits.Should().Be(PreferredUnits.Miles);

        putKm.StatusCode.Should().Be(HttpStatusCode.OK);
        (await afterKm.Content.ReadFromJsonAsync<UnitPreferenceDto>(cancellationToken: ct))!
            .PreferredUnits.Should().Be(
                PreferredUnits.Kilometers, because: "the second write wins — the row is last-write-wins");
    }

    [Fact]
    public async Task Units_ArePerUserScoped()
    {
        // Arrange. User A sets Miles; user B has never set a preference.
        var ct = TestContext.Current.CancellationToken;
        var (clientA, _, tokenA) = await RegisterLoginAndPrimeAsync();
        var (clientB, _, _) = await RegisterLoginAndPrimeAsync();
        (await PutUnitsAsync(clientA, tokenA, PreferredUnits.Miles, ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Act
        var bUnits = await clientB.GetAsync(UnitsPath, ct);
        var aUnits = await clientA.GetAsync(UnitsPath, ct);

        // Assert
        (await bUnits.Content.ReadFromJsonAsync<UnitPreferenceDto>(cancellationToken: ct))!
            .PreferredUnits.Should().Be(PreferredUnits.Kilometers, because: "user B never set a preference");
        (await aUnits.Content.ReadFromJsonAsync<UnitPreferenceDto>(cancellationToken: ct))!
            .PreferredUnits.Should().Be(PreferredUnits.Miles, because: "user A's preference is unaffected by B");
    }

    [Fact]
    public async Task PutUnits_WithoutAntiforgeryToken_Rejected_NoRowPersisted()
    {
        // Arrange. Authenticated, but no antiforgery token attached.
        var ct = TestContext.Current.CancellationToken;
        var (client, container) = CreateCookieClient(Factory);
        var email = GenerateEmail();
        var userId = await RegisterAsync(client, container, email, StrongPassword);
        await LoginAsync(client, container, email, StrongPassword);

        // Act
        using var request = new HttpRequestMessage(HttpMethod.Put, UnitsPath)
        {
            Content = JsonContent.Create(new UnitPreferenceDto(PreferredUnits.Miles)),
        };
        var response = await client.SendAsync(request, ct);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var row = await GetSettingsRowAsync(userId, ct);
        row.Should().BeNull(because: "a request rejected for a missing antiforgery token must not persist a settings row");
    }

    [Fact]
    public async Task GetUnits_Unauthenticated_Returns401()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateCookieClient(Factory);

        // Act
        var response = await client.GetAsync(UnitsPath, ct);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PutUnits_UndefinedEnumValue_Returns400_NoRowPersisted()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (client, container) = CreateCookieClient(Factory);
        var email = GenerateEmail();
        var userId = await RegisterAsync(client, container, email, StrongPassword);
        await LoginAsync(client, container, email, StrongPassword);
        var token = await PrimeAntiforgeryAsync(client, container);

        // Act. A numerically valid but undefined PreferredUnits value.
        using var request = BuildRequest(HttpMethod.Put, UnitsPath, token);
        request.Content = new StringContent("{\"preferredUnits\":5}", Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request, ct);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var row = await GetSettingsRowAsync(userId, ct);
        row.Should().BeNull(because: "an undefined enum value is rejected at the boundary and never persisted");
    }

    [Fact]
    public async Task PutTimeZone_IsPerUserScoped_AndKeepsUnits()
    {
        // Arrange. User A has chosen miles before the device reports a zone; user B never reports one.
        var ct = TestContext.Current.CancellationToken;
        var (clientA, userA, tokenA) = await RegisterLoginAndPrimeAsync();
        var (clientB, userB, tokenB) = await RegisterLoginAndPrimeAsync();
        (await PutUnitsAsync(clientA, tokenA, PreferredUnits.Miles, ct)).EnsureSuccessStatusCode();
        (await PutUnitsAsync(clientB, tokenB, PreferredUnits.Miles, ct)).EnsureSuccessStatusCode();

        // Act. The runner travels, so the second report replaces the first.
        var first = await PutTimeZoneAsync(clientA, tokenA, "Asia/Kolkata", ct);
        var second = await PutTimeZoneAsync(clientA, tokenA, "Pacific/Auckland", ct);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var rowA = await GetSettingsRowAsync(userA, ct);
        rowA!.TimeZone.Should().Be("Pacific/Auckland");
        rowA.PreferredUnits.Should().Be(PreferredUnits.Miles, because: "a time-zone write must not reset the units");
        (await GetSettingsRowAsync(userB, ct))!.TimeZone.Should().BeNull();
    }

    [Fact]
    public async Task PutTimeZone_RowLessUser_CreatesRowWithDefaultUnits()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (client, userId, token) = await RegisterLoginAndPrimeAsync();

        // Act
        var response = await PutTimeZoneAsync(client, token, "UTC", ct);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var row = await GetSettingsRowAsync(userId, ct);
        row!.TimeZone.Should().Be("UTC");
        row.PreferredUnits.Should().Be(PreferredUnits.Kilometers);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("Eastern Standard Time")]
    [InlineData("../../etc/passwd")]
    public async Task PutTimeZone_UnknownId_Returns400_NoRowPersisted(string timeZone)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (client, userId, token) = await RegisterLoginAndPrimeAsync();

        // Act
        var response = await PutTimeZoneAsync(client, token, timeZone, ct);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await GetSettingsRowAsync(userId, ct)).Should().BeNull();
    }

    [Fact]
    public async Task PutTimeZone_WithoutAntiforgeryToken_Rejected_NoRowPersisted()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (client, userId, _) = await RegisterLoginAndPrimeAsync();

        // Act
        var response = await client.PutAsync(TimeZonePath, JsonContent.Create(new TimeZoneDto("UTC")), ct);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await GetSettingsRowAsync(userId, ct)).Should().BeNull();
    }

    private static async Task<HttpResponseMessage> PutTimeZoneAsync(
        HttpClient client, string antiforgeryToken, string timeZone, CancellationToken ct)
    {
        using var request = BuildRequest(HttpMethod.Put, TimeZonePath, antiforgeryToken);
        request.Content = JsonContent.Create(new TimeZoneDto(timeZone));
        return await client.SendAsync(request, ct);
    }

    private static async Task<HttpResponseMessage> PutUnitsAsync(
        HttpClient client, string antiforgeryToken, PreferredUnits units, CancellationToken ct)
    {
        using var request = BuildRequest(HttpMethod.Put, UnitsPath, antiforgeryToken);
        request.Content = JsonContent.Create(new UnitPreferenceDto(units));
        return await client.SendAsync(request, ct);
    }

    private static (HttpClient Client, CookieContainer Container) CreateCookieClient(RunCoachAppFactory factory)
    {
        var container = new CookieContainer();
        var client = factory.CreateDefaultClient(new CookieContainerHandler(container));
        client.BaseAddress = BaseUri;
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return (client, container);
    }

    private static HttpRequestMessage BuildRequest(HttpMethod method, string path, string antiforgeryToken)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add(AntiforgeryHeaderName, antiforgeryToken);
        return request;
    }

    private static async Task<string> PrimeAntiforgeryAsync(HttpClient client, CookieContainer container)
    {
        using var response = await client.GetAsync("/api/v1/auth/xsrf", TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var requestCookie = GetCookie(container, AntiforgeryRequestCookieName);
        requestCookie.Should().NotBeNull("/xsrf must issue the SPA-readable request token cookie");
        GetCookie(container, AntiforgeryCookieName).Should().NotBeNull(
            "the framework antiforgery cookie must also be set");
        return requestCookie.Value;
    }

    private static async Task<Guid> RegisterAsync(
        HttpClient client, CookieContainer container, string email, string password)
    {
        var token = await PrimeAntiforgeryAsync(client, container);
        using var request = BuildRequest(HttpMethod.Post, "/api/v1/auth/register", token);
        request.Content = JsonContent.Create(new RegisterRequestDto(email, password));
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(
            HttpStatusCode.Created, because: $"register helper must succeed — got {(int)response.StatusCode}");
        var body = await response.Content.ReadFromJsonAsync<AuthResponseDto>(
            cancellationToken: TestContext.Current.CancellationToken);
        body.Should().NotBeNull();
        return body.UserId;
    }

    private static async Task LoginAsync(
        HttpClient client, CookieContainer container, string email, string password)
    {
        var token = await PrimeAntiforgeryAsync(client, container);
        using var request = BuildRequest(HttpMethod.Post, "/api/v1/auth/login", token);
        request.Content = JsonContent.Create(new LoginRequestDto(email, password));
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(
            HttpStatusCode.OK, because: $"login helper must succeed — got {(int)response.StatusCode}");
    }

    private static Cookie? GetCookie(CookieContainer container, string name)
    {
        foreach (Cookie c in container.GetCookies(BaseUri))
        {
            if (string.Equals(c.Name, name, StringComparison.Ordinal))
            {
                return c;
            }
        }

        return null;
    }

    private static string GenerateEmail() => $"settings-{Guid.NewGuid():N}@example.test";

    private async Task<(HttpClient Client, Guid UserId, string Token)> RegisterLoginAndPrimeAsync()
    {
        var (client, container) = CreateCookieClient(Factory);
        var email = GenerateEmail();
        var userId = await RegisterAsync(client, container, email, StrongPassword);
        await LoginAsync(client, container, email, StrongPassword);
        var token = await PrimeAntiforgeryAsync(client, container);
        return (client, userId, token);
    }

    private async Task<UserSettings?> GetSettingsRowAsync(Guid userId, CancellationToken ct)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RunCoachDbContext>();
        return await db.UserSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
    }
}
