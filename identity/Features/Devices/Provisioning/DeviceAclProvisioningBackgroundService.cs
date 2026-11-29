using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Features.Devices.Provisioning;

/// <summary>Повторяет provisioning RabbitMQ ACL для уже зарегистрированных устройств.</summary>
/// <param name="serviceScopeFactory">Создаёт независимые scoped persistence и broker services.</param>
/// <param name="timeProvider">Источник времени UTC.</param>
/// <param name="logger">Логгер временных ошибок provisioning.</param>
public sealed class DeviceAclProvisioningBackgroundService(
    IServiceScopeFactory serviceScopeFactory,
    TimeProvider timeProvider,
    ILogger<DeviceAclProvisioningBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private const int BatchSize = 50;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval, timeProvider);
        do
        {
            await ProvisionPendingAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProvisionPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var aclProvisioner = scope.ServiceProvider.GetRequiredService<IDeviceAclProvisioner>();
        var pending = await dbContext.DeviceRegistrationCodes
            .Where(code => code.ConsumedAt != null && code.ProvisionedAt == null && code.DeviceId != null)
            .OrderBy(code => code.ConsumedAt)
            .Select(code => new { code.Id, DeviceId = code.DeviceId!.Value })
            .Take(BatchSize)
            .ToArrayAsync(cancellationToken);

        foreach (var registration in pending)
        {
            try
            {
                await aclProvisioner.EnsureProvisionedAsync(registration.DeviceId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                await dbContext.DeviceRegistrationCodes
                    .Where(code => code.Id == registration.Id && code.ProvisionedAt == null)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(code => code.ProvisionedAt, now), cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "RabbitMQ ACL provisioning remains pending for device {DeviceId}.",
                    registration.DeviceId);
            }
        }
    }
}