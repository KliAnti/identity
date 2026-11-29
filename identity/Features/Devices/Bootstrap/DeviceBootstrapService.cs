using System.Data;
using System.Security.Cryptography;
using System.Text;
using Identity.Features.Devices.Certificates;
using Identity.Features.Devices.Provisioning;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Models.Device;
using Identity.Infrastructure.Persistence.Models.DeviceRegistrationCode;
using Microsoft.EntityFrameworkCore;

namespace Identity.Features.Devices.Bootstrap;

/// <summary>Атомарно погашает code и сохраняет device/certificate до внешнего provisioning.</summary>
/// <param name="dbContext">Контекст Identity persistence.</param>
/// <param name="certificateIssuer">Отдельный issuer device certificates.</param>
/// <param name="aclProvisioner">Provisioner RabbitMQ ACL.</param>
/// <param name="timeProvider">Источник времени UTC.</param>
public sealed class DeviceBootstrapService(
    IdentityDbContext dbContext,
    IDeviceCertificateIssuer certificateIssuer,
    IDeviceAclProvisioner aclProvisioner,
    TimeProvider timeProvider) : IDeviceBootstrapService
{
    /// <inheritdoc />
    public async Task<DeviceBootstrapResult> BootstrapAsync(
        string code,
        string csrPem,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code)
            || code.Length != 43
            || code.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_'))
            || string.IsNullOrWhiteSpace(csrPem)
            || csrPem.Length > 16_384)
            throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration);

        var submittedHash = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        var now = timeProvider.GetUtcNow();
        DeviceRegistrationCodeModel registration;
        await using (var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken))
        {
            registration = await dbContext.DeviceRegistrationCodes
                .SingleOrDefaultAsync(candidate => candidate.CodeHash == submittedHash, cancellationToken)
                ?? throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration);

            if (registration.ExpiresAt <= now)
                throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration);

            if (registration.ConsumedAt is null)
            {
                var newlyIssued = IssueCertificate(csrPem, now);
                var existingDevice = await dbContext.Devices
                    .AnyAsync(candidate => candidate.Id == newlyIssued.DeviceId, cancellationToken);
                if (existingDevice)
                    throw new DeviceBootstrapException(DeviceBootstrapFailure.DeviceAlreadyRegistered);

                var claimed = await dbContext.DeviceRegistrationCodes
                    .Where(candidate => candidate.Id == registration.Id
                        && candidate.ConsumedAt == null
                        && candidate.ExpiresAt > now)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(candidate => candidate.ConsumedAt, now), cancellationToken);
                if (claimed != 1)
                    throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration);

                dbContext.Devices.Add(new DeviceModel
                {
                    Id = newlyIssued.DeviceId,
                    UserId = registration.UserId,
                    CreatedAt = now
                });

                registration.ConsumedAt = now;
                registration.DeviceId = newlyIssued.DeviceId;
                registration.RequestFingerprint = newlyIssued.RequestFingerprint;
                registration.CertificatePem = newlyIssued.CertificatePem;
                registration.CertificateNotAfter = newlyIssued.NotAfter;
            }
            else
            {
                var fingerprint = GetRequestFingerprint(csrPem);
                if (registration.RequestFingerprint != fingerprint
                    || registration.DeviceId is null
                    || registration.CertificatePem is null
                    || registration.CertificateNotAfter is null)
                    throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        try
        {
            await aclProvisioner.EnsureProvisionedAsync(registration.DeviceId!.Value, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            throw new DeviceBootstrapException(DeviceBootstrapFailure.BrokerUnavailable, exception);
        }

        if (registration.ProvisionedAt is null)
        {
            registration.ProvisionedAt = timeProvider.GetUtcNow();
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new DeviceBootstrapResult(
            registration.DeviceId!.Value,
            registration.CertificatePem!,
            certificateIssuer.AuthorityCertificatePem,
            registration.CertificateNotAfter!.Value);
    }

    private string GetRequestFingerprint(string csrPem)
    {
        try
        {
            return certificateIssuer.GetRequestFingerprint(csrPem);
        }
        catch (InvalidOperationException exception)
        {
            throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration, exception);
        }
        catch (CryptographicException exception)
        {
            throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration, exception);
        }
        catch (ArgumentException exception)
        {
            throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration, exception);
        }
    }

    private IssuedDeviceCertificate IssueCertificate(string csrPem, DateTimeOffset now)
    {
        try
        {
            return certificateIssuer.Issue(csrPem, now);
        }
        catch (InvalidOperationException exception)
        {
            throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration, exception);
        }
        catch (CryptographicException exception)
        {
            throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration, exception);
        }
        catch (ArgumentException exception)
        {
            throw new DeviceBootstrapException(DeviceBootstrapFailure.InvalidRegistration, exception);
        }
    }
}