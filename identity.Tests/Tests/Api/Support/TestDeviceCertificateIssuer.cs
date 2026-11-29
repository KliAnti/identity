using Identity.Features.Devices.Certificates;

namespace Identity.Tests.Tests.Api.Support;

/// <summary>Device certificate issuer fake for Identity integration tests.</summary>
internal sealed class TestDeviceCertificateIssuer : IDeviceCertificateIssuer
{
    /// <summary>Gets the deterministic public CA certificate returned by the fake.</summary>
    public string AuthorityCertificatePem => "test-ca-certificate";

    /// <summary>Validates test CSR text and returns its deterministic public-key fingerprint.</summary>
    /// <param name="csrPem">Test value encoded as a device UUID.</param>
    public string GetRequestFingerprint(string csrPem) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Guid.Parse(csrPem).ToByteArray()));

    /// <summary>Returns a deterministic certificate response for the test device.</summary>
    /// <param name="csrPem">Test value encoded as a device UUID.</param>
    /// <param name="now">Current UTC time.</param>
    public IssuedDeviceCertificate Issue(string csrPem, DateTimeOffset now)
    {
        var deviceId = Guid.Parse(csrPem);
        return new IssuedDeviceCertificate(
            deviceId,
            GetRequestFingerprint(csrPem),
            $"test-device-certificate:{deviceId:D}",
            AuthorityCertificatePem,
            now.AddDays(90));
    }
}