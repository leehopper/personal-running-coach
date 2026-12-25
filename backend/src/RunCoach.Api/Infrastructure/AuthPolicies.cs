namespace RunCoach.Api.Infrastructure;

/// <summary>
/// Names of authorization policies registered in <c>Program.cs</c>. Referenced
/// by <c>[Authorize(Policy =...)]</c> on controllers so the string never has
/// to be retyped, a typo here surfaces as a compile error instead of a
/// silent 403.
/// </summary>
public static class AuthPolicies
{
    /// <summary>
    /// Accepts the application cookie or a signed bearer token.
    /// </summary>
    public const string CookieOrBearer = "CookieOrBearer";
}
