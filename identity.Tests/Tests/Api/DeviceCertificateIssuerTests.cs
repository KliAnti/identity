using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using FluentAssertions;
using Identity.Features.Devices.Certificates;
using Identity.Tests.Tests.Api.Support;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Identity.Tests.Tests.Api;

/// <summary>Проверяет профиль и подпись сертификата, выпущенного device CA.</summary>
public sealed class DeviceCertificateIssuerTests : IDisposable
{
    private const string CaPassword = "Test-ca-password-42!";

    private readonly string _directory;
    private readonly string _pfxPath;
    private readonly string _passwordPath;

    /// <summary>Создаёт уникальную временную папку для PFX и password файла test CA.</summary>
    public DeviceCertificateIssuerTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"device-ca-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _pfxPath = Path.Combine(_directory, "device-ca.pfx");
        _passwordPath = Path.Combine(_directory, "device-ca-password.txt");
    }

    /// <inheritdoc />
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    /// <summary>Выпускает clientAuth-сертификат с проверенным UUID устройства и открытым ключом; подтверждает цепочку к CA.</summary>
    [Fact]
    public void Issue_WhenCsrIsValid_ReturnsCaSignedClientCertificateWithoutPrivateKey()
    {
        using var fixture = CreateIssuerFixture();
        var now = fixture.Now;
        var authority = fixture.Authority;
        var deviceId = Guid.NewGuid();

        using var deviceKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var csrPem = CreateDeviceCsr(deviceKey, deviceId);

        var issued = fixture.Issuer.Issue(csrPem, now);
        using var leaf = X509Certificate2.CreateFromPem(issued.CertificatePem);

        leaf.HasPrivateKey.Should().BeFalse();
        issued.DeviceId.Should().Be(deviceId);
        issued.NotAfter.Should().BeCloseTo(now.AddDays(90), TimeSpan.FromSeconds(2));
        leaf.Extensions.OfType<X509EnhancedKeyUsageExtension>()
            .Single()
            .EnhancedKeyUsages
            .Cast<Oid>()
            .Select(oid => oid.Value)
            .Should()
            .Contain("1.3.6.1.5.5.7.3.2");
        leaf.Extensions.OfType<X509SubjectAlternativeNameExtension>()
            .Single()
            .ReadUriSans()
            .Should()
            .ContainSingle(uri => uri == $"urn:va:device:{deviceId:D}");

        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(authority);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.Build(leaf).Should().BeTrue();
    }

    /// <summary>Возвращает один и тот же fingerprint при повторном вызове с тем же CSR.</summary>
    [Fact]
    public void GetRequestFingerprint_WhenCalledTwice_ReturnsSameValue()
    {
        using var fixture = CreateIssuerFixture();
        var now = fixture.Now;

        using var deviceKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var csrPem = CreateDeviceCsr(deviceKey, Guid.NewGuid());

        var fp1 = fixture.Issuer.GetRequestFingerprint(csrPem);
        var fp2 = fixture.Issuer.GetRequestFingerprint(csrPem);

        fp1.Should().Be(fp2);
        fp1.Should().HaveLength(64); // SHA-256 hex
    }

    /// <summary>Fingerprint различается при разных устройствах или ключах.</summary>
    [Fact]
    public void GetRequestFingerprint_WhenDeviceOrKeyDiffers_ReturnsDifferentValue()
    {
        using var fixture = CreateIssuerFixture();

        using var key1 = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var key2 = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var device = Guid.NewGuid();
        var csr1 = CreateDeviceCsr(key1, device);
        var csr2SameKey = CreateDeviceCsr(key1, Guid.NewGuid());
        var csr3DiffKey = CreateDeviceCsr(key2, device);

        var fp1 = fixture.Issuer.GetRequestFingerprint(csr1);
        var fp2 = fixture.Issuer.GetRequestFingerprint(csr2SameKey);
        var fp3 = fixture.Issuer.GetRequestFingerprint(csr3DiffKey);

        fp2.Should().NotBe(fp1);
        fp3.Should().NotBe(fp1);
    }

    /// <summary>Выпускает сертификат с RSA 2048-bit ключом.</summary>
    [Fact]
    public void Issue_WhenCsrHasRsaKey_IssuesCertificate()
    {
        using var fixture = CreateIssuerFixture();
        var now = fixture.Now;

        using var rsaKey = RSA.Create(2048);
        var request = new CertificateRequest("CN=ignored", rsaKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddUri(new Uri($"urn:va:device:{Guid.NewGuid():D}"));
        request.CertificateExtensions.Add(san.Build());
        var csrPem = request.CreateSigningRequestPem();

        var act = () => fixture.Issuer.Issue(csrPem, now);
        act.Should().NotThrow();
    }

    /// <summary>Отклоняет RSA ключ меньше 2048 бит.</summary>
    [Fact]
    public void Issue_WhenCsrHasTooShortRsaKey_Throws()
    {
        using var fixture = CreateIssuerFixture();
        var now = fixture.Now;

        using var rsaKey = RSA.Create(1024);
        var request = new CertificateRequest("CN=ignored", rsaKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddUri(new Uri($"urn:va:device:{Guid.NewGuid():D}"));
        request.CertificateExtensions.Add(san.Build());
        var csrPem = request.CreateSigningRequestPem();

        var act = () => fixture.Issuer.Issue(csrPem, now);
        act.Should().Throw<InvalidOperationException>().WithMessage("*RSA key size*");
    }

    /// <summary>Отклоняет ECDSA с кривой P-384 (разрешена только P-256).</summary>
    [Fact]
    public void Issue_WhenCsrHasUnsupportedEcCurve_Throws()
    {
        using var fixture = CreateIssuerFixture();
        var now = fixture.Now;

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        var csrPem = CreateDeviceCsr(key, Guid.NewGuid());

        var act = () => fixture.Issuer.Issue(csrPem, now);
        act.Should().Throw<InvalidOperationException>().WithMessage("*elliptic curve*");
    }

    /// <summary>Отклоняет CSR без URI SAN.</summary>
    [Fact]
    public void Issue_WhenCsrHasNoDeviceUri_Throws()
    {
        using var fixture = CreateIssuerFixture();
        var now = fixture.Now;

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=no-san", key, HashAlgorithmName.SHA256);
        var csrPem = request.CreateSigningRequestPem();

        var act = () => fixture.Issuer.Issue(csrPem, now);
        act.Should().Throw<InvalidOperationException>().WithMessage("*device UUID URI SAN*");
    }

    /// <summary>Отклоняет CSR с невалидным UUID в SAN.</summary>
    [Fact]
    public void Issue_WhenCsrHasInvalidUuidInSan_Throws()
    {
        using var fixture = CreateIssuerFixture();
        var now = fixture.Now;

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=bad-san", key, HashAlgorithmName.SHA256);
        var san = new SubjectAlternativeNameBuilder();
        san.AddUri(new Uri("urn:va:device:not-a-guid"));
        request.CertificateExtensions.Add(san.Build());
        var csrPem = request.CreateSigningRequestPem();

        var act = () => fixture.Issuer.Issue(csrPem, now);
        act.Should().Throw<InvalidOperationException>().WithMessage("*device UUID URI SAN*");
    }

    /// <summary>Выдаёт сертификат со сроком не позднее истечения CA.</summary>
    [Fact]
    public void Issue_WhenCaExpiresBeforeDefaultLifetime_CapsNotAfterAtCaExpiry()
    {
        using var fixture = CreateIssuerFixture(caLifetime: TimeSpan.FromDays(10));
        var now = fixture.Now;

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var csrPem = CreateDeviceCsr(key, Guid.NewGuid());

        var issued = fixture.Issuer.Issue(csrPem, now);

        issued.NotAfter.Should().BeCloseTo(now.AddDays(10), TimeSpan.FromSeconds(5));
    }

    /// <summary>Отказывается загружать CA без расширений BasicConstraints CA=true.</summary>
    [Fact]
    public void Constructor_WhenCaIsMissingBasicConstraints_Throws()
    {
        var now = DateTimeOffset.UtcNow;
        using var key = RSA.Create(3072);
        var request = new CertificateRequest("CN=Bad CA", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        // Нет BasicConstraints — не CA
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        using var badCa = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(2));
        WritePfx(badCa);

        var act = () => CreateIssuer();
        act.Should().Throw<InvalidOperationException>().WithMessage("*CA extensions*");
    }

    // ── вспомогательные методы ───────────────────────────────────────────────

    private static X509Certificate2 CreateTestCa(DateTimeOffset now, TimeSpan? caLifetime = null)
    {
        using var caKey = RSA.Create(3072);
        var caRequest = new CertificateRequest(
            "CN=VA Device Test CA",
            caKey,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        caRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        caRequest.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign,
            true));
        caRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(caRequest.PublicKey, false));
        return caRequest.CreateSelfSigned(now.AddDays(-1), now.Add(caLifetime ?? TimeSpan.FromDays(730)));
    }

    private void WritePfx(X509Certificate2 ca)
    {
        File.WriteAllBytes(_pfxPath, ca.Export(X509ContentType.Pkcs12, CaPassword));
        File.WriteAllText(_passwordPath, CaPassword);
    }

    private DeviceCertificateIssuer CreateIssuer()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DeviceCertificates:Authority:PfxPath"] = _pfxPath,
                ["DeviceCertificates:Authority:PasswordFile"] = _passwordPath
            })
            .Build();
        return new DeviceCertificateIssuer(configuration);
    }

    private static string CreateDeviceCsr(ECDsa key, Guid deviceId)
    {
        var request = new CertificateRequest("CN=ignored-device-subject", key, HashAlgorithmName.SHA256);
        var san = new SubjectAlternativeNameBuilder();
        san.AddUri(new Uri($"urn:va:device:{deviceId:D}"));
        request.CertificateExtensions.Add(san.Build());
        return request.CreateSigningRequestPem();
    }

    private IssuerFixture CreateIssuerFixture(TimeSpan? caLifetime = null)
    {
        var now = DateTimeOffset.UtcNow;
        var authority = CreateTestCa(now, caLifetime);
        WritePfx(authority);
        return new IssuerFixture(now, authority, CreateIssuer());
    }

    private sealed class IssuerFixture(
        DateTimeOffset now,
        X509Certificate2 authority,
        DeviceCertificateIssuer issuer) : IDisposable
    {
        public DateTimeOffset Now { get; } = now;
        public X509Certificate2 Authority { get; } = authority;
        public DeviceCertificateIssuer Issuer { get; } = issuer;

        public void Dispose()
        {
            Issuer.Dispose();
            Authority.Dispose();
        }
    }
}
