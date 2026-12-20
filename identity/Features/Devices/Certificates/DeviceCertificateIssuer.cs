using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Identity.Features.Devices.Certificates;

/// <summary>Выпускает device certificates через отдельный PKCS#12 CA key.</summary>
public sealed class DeviceCertificateIssuer : IDeviceCertificateIssuer, IDisposable
{
    /// <summary>Префикс URI SAN, который связывает сертификат с UUID устройства.</summary>
    private const string DeviceUriPrefix = "urn:va:device:";

    /// <summary>OID Extended Key Usage для аутентификации клиента TLS (id-kp-clientAuth).</summary>
    private const string ClientAuthenticationOid = "1.3.6.1.5.5.7.3.2";

    /// <summary>OID эллиптической кривой NIST P-256 (prime256v1, secp256r1).</summary>
    private const string Prime256v1Oid = "1.2.840.10045.3.1.7";
    private static readonly TimeSpan CertificateLifetime = TimeSpan.FromDays(90);
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(2);

    private readonly X509Certificate2 _authority;

    /// <inheritdoc />
    public string AuthorityCertificatePem => _authority.ExportCertificatePem();

    /// <summary>Загружает отдельный CA certificate и проверяет его signing extensions.</summary>
    /// <param name="configuration">Конфигурация `DeviceCertificates:Authority`.</param>
    public DeviceCertificateIssuer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var path = configuration["DeviceCertificates:Authority:PfxPath"];
        var passwordFile = configuration["DeviceCertificates:Authority:PasswordFile"];
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(passwordFile))
            throw new InvalidOperationException("Device CA PFX path and password file must be configured.");

        var password = File.ReadAllText(passwordFile).TrimEnd('\r', '\n');
        _authority = X509CertificateLoader.LoadPkcs12FromFile(
            path,
            password,
            X509KeyStorageFlags.EphemeralKeySet);
        ValidateAuthority(_authority);
    }

    /// <inheritdoc />
    public IssuedDeviceCertificate Issue(string csrPem, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(csrPem);
        ValidateAuthorityValidity(_authority, now);

        var (csr, deviceId, requestFingerprint) = LoadValidatedRequest(csrPem);
        var sanitizedRequest = new CertificateRequest(
            new X500DistinguishedName($"CN={deviceId:D}"),
            csr.PublicKey,
            HashAlgorithmName.SHA256);

        var subjectAlternativeNames = new SubjectAlternativeNameBuilder();
        subjectAlternativeNames.AddUri(new Uri($"{DeviceUriPrefix}{deviceId:D}", UriKind.Absolute));
        sanitizedRequest.CertificateExtensions.Add(subjectAlternativeNames.Build());
        sanitizedRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        sanitizedRequest.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature,
            true));

        var enhancedKeyUsages = new OidCollection { new(ClientAuthenticationOid) };
        sanitizedRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(enhancedKeyUsages, true));
        sanitizedRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(
            sanitizedRequest.PublicKey,
            false));

        var notBefore = now.Subtract(ClockSkew);
        var notAfter = now.Add(CertificateLifetime);
        var authorityExpiry = new DateTimeOffset(_authority.NotAfter.ToUniversalTime()).AddSeconds(-1);
        if (authorityExpiry < notAfter)
            notAfter = authorityExpiry;
        if (notAfter <= now)
            throw new InvalidOperationException("The configured device CA expires too soon to issue a certificate.");

        var serialNumber = RandomNumberGenerator.GetBytes(16);
        serialNumber[0] &= 0x7F;
        if (serialNumber.All(value => value == 0))
            serialNumber[^1] = 1;
        using var authorityRsa = _authority.GetRSAPrivateKey();
        using var authorityEcdsa = _authority.GetECDsaPrivateKey();
        var signatureGenerator = authorityRsa is not null
            ? X509SignatureGenerator.CreateForRSA(authorityRsa, RSASignaturePadding.Pkcs1)
            : authorityEcdsa is not null
                ? X509SignatureGenerator.CreateForECDsa(authorityEcdsa)
                : throw new InvalidOperationException("The configured device CA key algorithm is not supported.");
        using var certificate = sanitizedRequest.Create(
            _authority.SubjectName,
            signatureGenerator,
            notBefore,
            notAfter,
            serialNumber);

        return new IssuedDeviceCertificate(
            deviceId,
            requestFingerprint,
            certificate.ExportCertificatePem(),
            _authority.ExportCertificatePem(),
            notAfter);
    }

    /// <inheritdoc />
    public void Dispose() => _authority.Dispose();

    /// <inheritdoc />
    public string GetRequestFingerprint(string csrPem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(csrPem);
        var (_, _, requestFingerprint) = LoadValidatedRequest(csrPem);
        return requestFingerprint;
    }

    private static (CertificateRequest Request, Guid DeviceId, string Fingerprint) LoadValidatedRequest(string csrPem)
    {
        var csr = CertificateRequest.LoadSigningRequestPem(
            csrPem,
            HashAlgorithmName.SHA256,
            CertificateRequestLoadOptions.UnsafeLoadCertificateExtensions);
        var deviceId = ReadDeviceId(csr);
        var publicKeyInfo = csr.PublicKey.ExportSubjectPublicKeyInfo();
        ValidatePublicKey(csr.PublicKey, publicKeyInfo);
        using var fingerprint = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        // Используем UTF-8 байты канонического UUID для детерминированности fingerprint на всех платформах.
        fingerprint.AppendData(System.Text.Encoding.UTF8.GetBytes(deviceId.ToString("D")));
        fingerprint.AppendData(publicKeyInfo);
        return (csr, deviceId, Convert.ToHexString(fingerprint.GetHashAndReset()));
    }

    private static Guid ReadDeviceId(CertificateRequest csr)
    {
        var subjectAlternativeName = csr.CertificateExtensions
            .OfType<X509SubjectAlternativeNameExtension>()
            .SingleOrDefault();
        var identifiers = subjectAlternativeName is null
            ? []
            : ReadUriNames(subjectAlternativeName)
                .Where(name => name.StartsWith(DeviceUriPrefix, StringComparison.Ordinal))
                .ToArray();

        if (identifiers.Length != 1
            || !Guid.TryParseExact(identifiers[0][DeviceUriPrefix.Length..], "D", out var deviceId)
            || identifiers[0] != $"{DeviceUriPrefix}{deviceId:D}")
            throw new InvalidOperationException("The CSR must contain one canonical device UUID URI SAN.");

        return deviceId;
    }

    private static string[] ReadUriNames(X509SubjectAlternativeNameExtension extension)
    {
        var names = new AsnReader(extension.RawData, AsnEncodingRules.DER).ReadSequence();
        var uriNames = new List<string>();
        var uriTag = new Asn1Tag(TagClass.ContextSpecific, 6);

        while (names.HasData)
        {
            var tag = names.PeekTag();
            if (tag.HasSameClassAndValue(uriTag))
                uriNames.Add(names.ReadCharacterString(UniversalTagNumber.IA5String, uriTag));
            else
                names.ReadEncodedValue();
        }

        return uriNames.ToArray();
    }

    private static void ValidatePublicKey(PublicKey publicKey, byte[] subjectPublicKeyInfo)
    {
        var algorithmOid = publicKey.Oid.Value;

        if (algorithmOid == "1.2.840.113549.1.1.1") // rsaEncryption
        {
            try
            {
                using var rsa = RSA.Create();
                rsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out var bytesRead);
                if (bytesRead != subjectPublicKeyInfo.Length || rsa.KeySize < 2048 || rsa.KeySize > 4096)
                    throw new InvalidOperationException("The CSR RSA key size is not allowed.");
            }
            catch (CryptographicException exception)
            {
                throw new InvalidOperationException("The CSR RSA public key is invalid.", exception);
            }

            return;
        }

        if (algorithmOid == "1.2.840.10045.2.1") // id-ecPublicKey
        {
            try
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out var bytesRead);
                var curveOid = ecdsa.ExportParameters(false).Curve.Oid.Value;
                if (bytesRead != subjectPublicKeyInfo.Length || curveOid != Prime256v1Oid)
                    throw new InvalidOperationException("The CSR elliptic curve is not allowed.");
            }
            catch (CryptographicException exception)
            {
                throw new InvalidOperationException("The CSR EC public key is invalid.", exception);
            }

            return;
        }

        throw new InvalidOperationException($"The CSR public key algorithm '{algorithmOid}' is not supported.");
    }

    private static void ValidateAuthority(X509Certificate2 authority)
    {
        var keyUsage = authority.Extensions.OfType<X509KeyUsageExtension>().SingleOrDefault()?.KeyUsages;
        if (!authority.HasPrivateKey
            || authority.Extensions.OfType<X509BasicConstraintsExtension>()
                .SingleOrDefault()?.CertificateAuthority != true
            || keyUsage is null
            || (keyUsage.Value & X509KeyUsageFlags.KeyCertSign) == 0)
            throw new InvalidOperationException("The configured device CA must have a signing key and CA extensions.");

        using var rsa = authority.GetRSAPrivateKey();
        using var ecdsa = authority.GetECDsaPrivateKey();
        if (rsa is null && ecdsa is null)
            throw new InvalidOperationException("The configured device CA key algorithm is not supported.");
    }

    private static void ValidateAuthorityValidity(X509Certificate2 authority, DateTimeOffset now)
    {
        if (now < authority.NotBefore || now >= authority.NotAfter)
            throw new InvalidOperationException("The configured device CA is not currently valid.");
    }
}