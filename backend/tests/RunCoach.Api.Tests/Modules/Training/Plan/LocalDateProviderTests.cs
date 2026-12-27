using System.Globalization;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using RunCoach.Api.Modules.Settings;
using RunCoach.Api.Modules.Training.Plan;

namespace RunCoach.Api.Tests.Modules.Training.Plan;

public sealed class LocalDateProviderTests
{
    private const string AppZone = "America/New_York";

    private static readonly Guid RunnerId = Guid.NewGuid();

    [Theory]

    // One minute before and at midnight, in zones on both sides of UTC and with a half-hour offset.
    [InlineData("Pacific/Auckland", "2026-06-12T11:59:00Z", "2026-06-12")]
    [InlineData("Pacific/Auckland", "2026-06-12T12:00:00Z", "2026-06-13")]
    [InlineData("Asia/Kolkata", "2026-06-12T18:29:00Z", "2026-06-12")]
    [InlineData("Asia/Kolkata", "2026-06-12T18:30:00Z", "2026-06-13")]
    [InlineData("America/Los_Angeles", "2026-06-13T06:59:00Z", "2026-06-12")]
    [InlineData("America/Los_Angeles", "2026-06-13T07:00:00Z", "2026-06-13")]

    // Clocks go forward on 2027-03-14: midnight moves from 05:00 to 04:00 UTC.
    [InlineData("America/New_York", "2027-03-14T04:59:00Z", "2027-03-13")]
    [InlineData("America/New_York", "2027-03-14T05:00:00Z", "2027-03-14")]
    [InlineData("America/New_York", "2027-03-15T03:59:00Z", "2027-03-14")]
    [InlineData("America/New_York", "2027-03-15T04:00:00Z", "2027-03-15")]

    // Clocks go back on 2026-11-01: midnight moves from 04:00 to 05:00 UTC.
    [InlineData("America/New_York", "2026-11-01T04:00:00Z", "2026-11-01")]
    [InlineData("America/New_York", "2026-11-02T04:59:00Z", "2026-11-01")]
    [InlineData("America/New_York", "2026-11-02T05:00:00Z", "2026-11-02")]

    // Southern hemisphere, clocks go forward on 2026-09-27: midnight moves from 12:00 to 11:00 UTC.
    [InlineData("Pacific/Auckland", "2026-09-26T12:00:00Z", "2026-09-27")]
    [InlineData("Pacific/Auckland", "2026-09-27T10:59:00Z", "2026-09-27")]
    [InlineData("Pacific/Auckland", "2026-09-27T11:00:00Z", "2026-09-28")]
    public async Task GetTodayAsync_UsesTheRunnersZone(string timeZone, string utcNow, string expected)
    {
        // Arrange
        var sut = CreateSut(utcNow, timeZone);

        // Act
        var actual = await sut.GetTodayAsync(RunnerId, TestContext.Current.CancellationToken);

        // Assert
        actual.Should().Be(DateOnly.ParseExact(expected, "yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Mars/Olympus_Mons")]
    public async Task GetTodayAsync_NoUsableZone_FallsBackToTheAppZone(string? timeZone)
    {
        // Arrange. 23:30 on the 12th in the app zone is already the 13th in UTC.
        var sut = CreateSut("2026-06-13T03:30:00Z", timeZone);

        // Act
        var actual = await sut.GetTodayAsync(RunnerId, TestContext.Current.CancellationToken);

        // Assert
        actual.Should().Be(new DateOnly(2026, 6, 12));
    }

    private static LocalDateProvider CreateSut(string utcNow, string? timeZone)
    {
        var userSettings = Substitute.For<IUserSettingsService>();
        userSettings.GetTimeZoneAsync(RunnerId, Arg.Any<CancellationToken>()).Returns(timeZone);

        return new LocalDateProvider(
            new FakeTimeProvider(DateTimeOffset.Parse(utcNow, CultureInfo.InvariantCulture)),
            Options.Create(new AppClockSettings { TimeZone = AppZone }),
            userSettings,
            NullLogger<LocalDateProvider>.Instance);
    }
}
