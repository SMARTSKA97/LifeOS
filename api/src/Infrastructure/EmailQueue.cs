using System.Threading.Channels;
using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LifeOS.Identity.Infrastructure;

/// <summary>
/// Bounded in-process mail queue matching Finplanner's pattern so auth requests do not block on Brevo/SMTP.
/// </summary>
internal sealed class InMemoryEmailQueue
{
    private readonly Channel<MailMessage> _channel =
        Channel.CreateBounded<MailMessage>(new BoundedChannelOptions(500)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true
        });

    public ChannelReader<MailMessage> Reader => _channel.Reader;

    public bool TryEnqueue(MailMessage message) => _channel.Writer.TryWrite(message);
}

internal sealed class QueuedEmailSender(
    InMemoryEmailQueue queue,
    IDirectEmailSender directSender,
    ILogger<QueuedEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(MailMessage message, CancellationToken cancellationToken = default)
    {
        if (queue.TryEnqueue(message))
        {
            logger.LogInformation("[LifeOS Email] Queued {Subject} for background delivery.", message.Subject);
            return;
        }

        logger.LogWarning("[LifeOS Email] Queue full; sending {Subject} directly.", message.Subject);
        try
        {
            await directSender.SendDirectAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[LifeOS Email] Direct fallback send failed for {Subject}.", message.Subject);
        }
    }
}

internal sealed class EmailQueueWorker(
    InMemoryEmailQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<EmailQueueWorker> logger) : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("[LifeOS Email] EmailQueueWorker started.");

        try
        {
            await foreach (var mail in queue.Reader.ReadAllAsync(stoppingToken))
            {
                for (var attempt = 0; attempt <= RetryDelays.Length; attempt++)
                {
                    try
                    {
                        await using var scope = scopeFactory.CreateAsyncScope();
                        var directSender = scope.ServiceProvider.GetRequiredService<IDirectEmailSender>();
                        await directSender.SendDirectAsync(mail, stoppingToken);
                        break;
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        if (attempt == RetryDelays.Length)
                        {
                            logger.LogError(ex, "[LifeOS Email] Giving up sending {Subject} after {Attempts} attempts.",
                                mail.Subject, attempt + 1);
                            break;
                        }

                        logger.LogWarning(ex, "[LifeOS Email] Send failed (attempt {Attempt}); retrying.", attempt + 1);
                        await Task.Delay(RetryDelays[attempt], stoppingToken);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
    }
}
