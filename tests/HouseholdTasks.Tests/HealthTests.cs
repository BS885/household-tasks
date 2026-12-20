using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HouseholdTasks.Tests;

public class HealthTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_returns_200_and_ok_text()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("תקין", await response.Content.ReadAsStringAsync());
    }
}
