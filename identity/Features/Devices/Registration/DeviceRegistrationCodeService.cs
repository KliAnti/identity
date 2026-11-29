using System.Data;
using System.Security.Cryptography;
using System.Text;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Models.DeviceRegistrationCode;
using Microsoft.EntityFrameworkCore;

namespace Identity.Features.Devices.Registration;

/// <summary>Сохраняет только SHA-256 hash случайного registration code.</summary>
/// <param name="dbContext">Контекст Identity persistence.</param>
public sealed class DeviceRegistrationCodeService(IdentityDbContext dbContext) : IDeviceRegistrationCodeService
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    /// <inheritdoc />
    public async Task<DeviceRegistrationCode> CreateAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("A valid user identifier is required.", nameof(userId));

        var secret = RandomNumberGenerator.GetBytes(32);
        var code = Convert.ToBase64String(secret)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var codeHash = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        var expiresAt = now.Add(CodeLifetime);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        await dbContext.DeviceRegistrationCodes
            .Where(candidate => candidate.UserId == userId && candidate.ConsumedAt == null)
            .ExecuteDeleteAsync(cancellationToken);

        dbContext.DeviceRegistrationCodes.Add(new DeviceRegistrationCodeModel
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CodeHash = codeHash,
            CreatedAt = now,
            ExpiresAt = expiresAt
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }

        return new DeviceRegistrationCode(code, expiresAt);
    }
}