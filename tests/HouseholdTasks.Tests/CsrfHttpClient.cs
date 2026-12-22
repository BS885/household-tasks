using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace HouseholdTasks.Tests;

// Test clients that attach the anti-CSRF token by themselves, so the tests that change data
// do not need to know about it. The tests that check the protection use SkipCsrf, or send
// their own X-CSRF-TOKEN header.
public static class CsrfHttpClient
{
    // Same as factory.CreateClient(), with a cookie jar, plus the CSRF handler.
    // The order matters: the CSRF handler is OUTSIDE the cookie handler, so its own request for the
    // token and the original request share one cookie jar. The antiforgery cookie from the first one
    // is then sent with the second one without any copying.
    public static HttpClient CreateCsrfClient(
        this WebApplicationFactory<Program> factory, bool allowAutoRedirect = false)
    {
        var handlers = new List<DelegatingHandler>();
        if (allowAutoRedirect)
        {
            handlers.Add(new RedirectHandler(7));
        }

        handlers.Add(new CsrfHandler());
        handlers.Add(new CookieContainerHandler());
        return factory.CreateDefaultClient(handlers.ToArray());
    }
}

public sealed class CsrfHandler : DelegatingHandler
{
    public const string HeaderName = "X-CSRF-TOKEN";

    // Set on one request to send it without a token (for the tests of the protection itself).
    public static readonly HttpRequestOptionsKey<bool> SkipCsrf = new("SkipCsrf");

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (NeedsToken(request))
        {
            // A new token for every request, on purpose: the token belongs to the current identity,
            // and a token taken before signing in is not valid after it.
            var tokenRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri!, "/api/auth/csrf"));
            using var tokenResponse = await base.SendAsync(tokenRequest, cancellationToken);
            if (!tokenResponse.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"The test client could not get a CSRF token: {(int)tokenResponse.StatusCode} from /api/auth/csrf.");
            }

            using var body = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(cancellationToken));
            request.Headers.TryAddWithoutValidation(HeaderName, body.RootElement.GetProperty("token").GetString());
        }

        return await base.SendAsync(request, cancellationToken);
    }

    // Everything except the four methods that never change data (as in the server's own filter).
    // A request that already has its own token header, or asks to skip, is sent as it is.
    private static bool NeedsToken(HttpRequestMessage request)
    {
        if (request.Options.TryGetValue(SkipCsrf, out var skip) && skip)
        {
            return false;
        }

        return IsUnsafe(request.Method) && !request.Headers.Contains(HeaderName);
    }

    private static bool IsUnsafe(HttpMethod method) =>
        method != HttpMethod.Get && method != HttpMethod.Head
        && method != HttpMethod.Options && method != HttpMethod.Trace;
}
