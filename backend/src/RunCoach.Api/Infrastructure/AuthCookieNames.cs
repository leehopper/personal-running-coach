namespace RunCoach.Api.Infrastructure;

/// <summary>
/// Defines the cookie and header names shared by authentication, antiforgery and the browser
/// client.
/// </summary>
public static class AuthCookieNames
{
    /// <summary>
    /// The Identity application session cookie. Written on successful
    /// login, cleared (expired) on logout, carries the encrypted
    /// authentication ticket. <c>HttpOnly=true</c>. Antiforgery tokens
    /// are re-issued via <c>IssueAntiforgeryTokens()</c> on logout to
    /// prevent stale tokens from failing the next unsafe request.
    /// </summary>
    public const string Session = "__Host-RunCoach";

    /// <summary>
    /// The framework-managed antiforgery cookie. Holds the server-bound
    /// antiforgery secret. <c>HttpOnly=true</c>.
    /// </summary>
    public const string Antiforgery = "__Host-Xsrf";

    /// <summary>
    /// The SPA-readable companion cookie in the antiforgery double-submit
    /// pair. <c>HttpOnly=false</c> by design, the SPA reads
    /// this value and copies it into <see cref="AntiforgeryHeader"/> on
    /// unsafe requests.
    /// </summary>
    public const string AntiforgeryRequest = "__Host-Xsrf-Request";

    /// <summary>
    /// The HTTP header name the SPA uses to echo the
    /// <see cref="AntiforgeryRequest"/> cookie value. The antiforgery
    /// middleware matches the incoming header against the server-held
    /// token in <see cref="Antiforgery"/>.
    /// </summary>
    public const string AntiforgeryHeader = "X-XSRF-TOKEN";
}
