using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LifeOS.Identity.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LifeOS.Identity.Infrastructure;

internal interface IDirectEmailSender
{
    Task SendDirectAsync(MailMessage message, CancellationToken cancellationToken = default);
}

internal sealed class BrevoEmailSender(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<BrevoEmailSender> logger) : IDirectEmailSender
{
    public async Task SendDirectAsync(MailMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[LifeOS Email] Processing {Subject} for {RecipientDomain}",
            message.Subject, GetDomain(message.To));

        var apiKey = configuration["Brevo:ApiKey"];
        var hasBrevoKey = !string.IsNullOrWhiteSpace(apiKey) && apiKey != "YOUR_BREVO_API_KEY";

        if (environment.IsDevelopment() &&
            !string.IsNullOrWhiteSpace(message.DebugCode) &&
            (!hasBrevoKey || configuration.GetValue<bool>("LifeOS:LogOtpInDevelopment")))
        {
            logger.LogWarning("[LifeOS Dev OTP] Code for {Recipient}: {Code}", message.To, message.DebugCode);
        }

        if (!hasBrevoKey)
        {
            logger.LogWarning("[LifeOS Email] Brevo:ApiKey is not configured; email delivery skipped.");
            return;
        }

        var senderName = configuration["Brevo:SenderName"] ?? "LifeOS";
        var senderEmail = configuration["Brevo:SenderEmail"] ?? "no-reply@localhost";

        var payload = JsonSerializer.Serialize(new
        {
            sender = new { name = senderName, email = senderEmail },
            to = new[] { new { email = message.To } },
            subject = message.Subject,
            htmlContent = message.HtmlBody
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("api-key", apiKey);
        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        var client = httpClientFactory.CreateClient("Brevo");
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogError("[LifeOS Email] Brevo rejected email with status {StatusCode}: {Error}",
                (int)response.StatusCode, body);
            throw new HttpRequestException($"Email provider rejected request with status {(int)response.StatusCode}.");
        }

        logger.LogInformation("[LifeOS Email] Sent {Subject} to {RecipientDomain} via Brevo.",
            message.Subject, GetDomain(message.To));
    }

    private static string GetDomain(string email)
    {
        var at = email.IndexOf('@');
        return at >= 0 ? email[(at + 1)..] : "unknown";
    }
}
