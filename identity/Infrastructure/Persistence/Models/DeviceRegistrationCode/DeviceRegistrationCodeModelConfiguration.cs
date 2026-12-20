using Identity.Infrastructure.Persistence.Models.Device;
using Identity.Infrastructure.Persistence.Models.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Models.DeviceRegistrationCode;

/// <summary>Настраивает одноразовые коды регистрации устройств.</summary>
public sealed class DeviceRegistrationCodeModelConfiguration : IEntityTypeConfiguration<DeviceRegistrationCodeModel>
{
    /// <summary>Задаёт уникальность hash, индексы срока действия и связи владельца/устройства.</summary>
    /// <param name="builder">Построитель конфигурации модели.</param>
    public void Configure(EntityTypeBuilder<DeviceRegistrationCodeModel> builder)
    {
        builder.ToTable("DeviceRegistrationCodes");
        builder.HasKey(code => code.Id);
        builder.Property(code => code.CodeHash).HasColumnType("bytea").IsRequired();
        builder.Property(code => code.RequestFingerprint).HasMaxLength(64);
        builder.HasIndex(code => code.CodeHash).IsUnique();
        builder.HasIndex(code => new { code.UserId, code.ExpiresAt });
        builder.HasIndex(code => code.DeviceId).IsUnique();
        builder.HasOne<UserModel>()
            .WithMany()
            .HasForeignKey(code => code.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<DeviceModel>()
            .WithMany()
            .HasForeignKey(code => code.DeviceId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}