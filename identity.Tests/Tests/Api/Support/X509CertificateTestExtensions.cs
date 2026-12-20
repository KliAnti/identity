using System.Formats.Asn1;
using System.Security.Cryptography.X509Certificates;

namespace Identity.Tests.Tests.Api.Support;

/// <summary>Методы поддержки X509-сертификатов для integration-тестов.</summary>
internal static class X509CertificateTestExtensions
{
    /// <summary>Извлекает строковые URI SAN из ASN.1 расширения.</summary>
    internal static string[] ReadUriSans(this X509SubjectAlternativeNameExtension extension)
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
}
