using System;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Migrations;

/// <summary>Добавляет одноразовые коды и сохраняет идемпотентный результат device bootstrap.</summary>
[DbContext(typeof(IdentityDbContext))]
[Migration("20261129120000_AddDeviceRegistrationCodes")]
public partial class AddDeviceRegistrationCodes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DeviceRegistrationCodes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                CodeHash = table.Column<byte[]>(type: "bytea", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeviceId = table.Column<Guid>(type: "uuid", nullable: true),
                RequestFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                CertificatePem = table.Column<string>(type: "text", nullable: true),
                CertificateNotAfter = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ProvisionedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DeviceRegistrationCodes", code => code.Id);
                table.ForeignKey(
                    name: "FK_DeviceRegistrationCodes_Devices_DeviceId",
                    column: code => code.DeviceId,
                    principalTable: "Devices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_DeviceRegistrationCodes_Users_UserId",
                    column: code => code.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DeviceRegistrationCodes_CodeHash",
            table: "DeviceRegistrationCodes",
            column: "CodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DeviceRegistrationCodes_DeviceId",
            table: "DeviceRegistrationCodes",
            column: "DeviceId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DeviceRegistrationCodes_UserId_ExpiresAt",
            table: "DeviceRegistrationCodes",
            columns: new[] { "UserId", "ExpiresAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "DeviceRegistrationCodes");
    }
}