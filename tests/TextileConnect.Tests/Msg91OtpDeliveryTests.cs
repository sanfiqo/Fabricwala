using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sanfiqo.Identity;

namespace TextileConnect.Tests;

public sealed class Msg91OtpDeliveryTests
{
    [Theory]
    [InlineData(null, "OTP")]
    [InlineData("CODE", "CODE")]
    public async Task Sends_the_local_code_with_the_template_and_recipient_in_the_body(
        string? variable, string expectedVariable)
    {
        var handler = new StubHandler(async (request, ct) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(new Uri("https://control.msg91.com/api/v5/flow"), request.RequestUri);
            Assert.Equal("test-provider-key", Assert.Single(request.Headers.GetValues("authkey")));
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("test-template", payload.RootElement.GetProperty("template_id").GetString());
            var recipient = Assert.Single(payload.RootElement.GetProperty("recipients").EnumerateArray());
            Assert.Equal("919000000001", recipient.GetProperty("mobiles").GetString());
            Assert.Equal("012345", recipient.GetProperty(expectedVariable).GetString());
            return Reply(HttpStatusCode.OK, """{"type":"success","message":"request-id"}""");
        });

        using var provider = Register(handler, variable);
        using var scope = provider.CreateScope();
        var delivery = scope.ServiceProvider.GetRequiredService<IOtpDelivery>();
        Assert.Same(delivery, scope.ServiceProvider.GetRequiredService<IOtpSender>());
        Assert.Null(scope.ServiceProvider.GetService<ILocalOtpInspection>());
        await Send(delivery);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway, """{"type":"success"}""")]
    [InlineData(HttpStatusCode.OK, """{"type":"error","message":"provider-private"}""")]
    [InlineData(HttpStatusCode.OK, """{"message":"not-confirmed"}""")]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.Redirect, "")]
    public async Task Delivery_requires_confirmed_success_and_hides_the_provider_response(HttpStatusCode status, string body)
    {
        using var provider = Register(new StubHandler((_, _) => Task.FromResult(Reply(status, body))));
        using var scope = provider.CreateScope();
        var error = await Assert.ThrowsAsync<OtpDeliveryUnavailableException>(
            () => Send(scope.ServiceProvider.GetRequiredService<IOtpDelivery>()));
        Assert.Equal("Verification delivery is unavailable.", error.Message);
        Assert.Null(error.InnerException);
    }

    [Theory]
    [InlineData("AuthKey", "")]
    [InlineData("TemplateId", "")]
    [InlineData("OtpVariable", "mobiles")]
    public void Invalid_provider_configuration_fails_at_registration(string setting, string value)
    {
        var configuration = Config(null);
        configuration["Otp:Msg91:" + setting] = value;
        var error = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddOtpChallengeFoundation(configuration, "Production"));
        Assert.Contains("Otp:Msg91:" + setting, error.Message);
    }

    private static Task Send(IOtpDelivery delivery) =>
        delivery.SendAsync(Guid.NewGuid(), "+919000000001", "012345", DateTimeOffset.UtcNow.AddMinutes(5), CancellationToken.None);

    private static HttpResponseMessage Reply(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
    };

    private static IConfiguration Config(string? variable) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["Otp:Delivery:Provider"] = "Msg91", ["Otp:Msg91:AuthKey"] = "test-provider-key",
            ["Otp:Msg91:TemplateId"] = "test-template", ["Otp:Msg91:OtpVariable"] = variable
        }).Build();

    private static ServiceProvider Register(HttpMessageHandler handler, string? variable = null)
    {
        var services = new ServiceCollection();
        services.AddOtpChallengeFoundation(Config(variable), "Production");
        services.AddSingleton<IHttpClientFactory>(new StubFactory(handler));
        return services.BuildServiceProvider();
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => send(request, cancellationToken);
    }
}
