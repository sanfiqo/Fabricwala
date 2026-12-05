using System.Net.Http.Json;
using System.Text.Json;

namespace Sanfiqo.Identity;

/// <summary>Sends the app-owned challenge using an approved MSG91 SMS template.</summary>
internal sealed class Msg91OtpDelivery(HttpClient client, string authKey, string templateId, string otpVariable)
    : IOtpDelivery, IOtpSender, IDisposable
{
    public void Dispose() => client.Dispose();

    public async Task SendAsync(Guid challengeId, string mobileE164, string code, DateTimeOffset expiresAt,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (expiresAt <= DateTimeOffset.UtcNow)
            throw new OtpDeliveryUnavailableException();

        var recipient = new Dictionary<string, string>
        {
            ["mobiles"] = mobileE164.TrimStart('+'),
            [otpVariable] = code
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://control.msg91.com/api/v5/flow")
        {
            Content = JsonContent.Create(new { template_id = templateId, recipients = new[] { recipient } })
        };
        request.Headers.Add("authkey", authKey);
        request.Headers.Accept.ParseAdd("application/json");

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new OtpDeliveryUnavailableException();

            using var result = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken);
            if (result is null || result.RootElement.ValueKind != JsonValueKind.Object
                || !result.RootElement.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || !string.Equals(type.GetString(), "success", StringComparison.OrdinalIgnoreCase))
                throw new OtpDeliveryUnavailableException();
        }
        catch (HttpRequestException)
        {
            throw new OtpDeliveryUnavailableException();
        }
        catch (JsonException)
        {
            throw new OtpDeliveryUnavailableException();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OtpDeliveryUnavailableException();
        }
    }
}
