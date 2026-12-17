using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Fiscalapi.Credentials.Core;
using Xunit;

namespace Fiscalapi.Credentials.Tests;

public sealed class CredentialTests
{
    private const int ParallelSignatures = 10_000;

    public static TheoryData<string> Algorithms() => new("SHA256", "SHA1");

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void SignData_ReturnsThePublishedSignatures(string algorithm)
    {
        using var credential = CsdFixtures.Credential();
        if (algorithm == "SHA1")
            credential.ConfigureAlgorithmForXmlDownloader();
        var expected = CsdFixtures.PublishedSignatureHashes(algorithm);

        var actual = Enumerable.Range(0, CsdFixtures.PublishedSignatureCount)
            .Select(i => CsdFixtures.Sha256Hex(credential.SignData(CsdFixtures.SignedInput(i))))
            .ToList();

        Assert.Equal(CsdFixtures.PublishedSignatureCount, expected.Count);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void SignData_ReturnsThePublishedSignatures_FromManyThreadsSharingTheCredential()
    {
        using var credential = CsdFixtures.Credential();
        var expected = CsdFixtures.PublishedSignatureHashes("SHA256");
        var mismatches = 0;

        Parallel.For(0, ParallelSignatures, i =>
        {
            var index = i % CsdFixtures.PublishedSignatureCount;
            if (CsdFixtures.Sha256Hex(credential.SignData(CsdFixtures.SignedInput(index))) != expected[index])
                Interlocked.Increment(ref mismatches);
        });

        Assert.Equal(0, mismatches);
    }

    [Fact]
    public void Pems_AreThePublishedOnes()
    {
        using var credential = CsdFixtures.Credential();

        Assert.Equal(CsdFixtures.PublishedPemPrivateKeyHash, CsdFixtures.Sha256Hex(credential.PemPrivateKey));
        Assert.Equal(CsdFixtures.PublishedPemCertificateHash, CsdFixtures.Sha256Hex(credential.PemCertificate));
    }

    [Fact]
    public void Constructor_DoesNotConvertTheKeyToPem_UntilPemPrivateKeyIsRead()
    {
        var privateKey = new PemCountingPrivateKey(new PrivateKey(CsdFixtures.PrivateKeyBase64, CsdFixtures.Password));
        using var credential = new Credential(new Certificate(CsdFixtures.CertificateBase64), privateKey);
        credential.SignData(CsdFixtures.SignedInput(0));
        Assert.Equal(0, privateKey.PemReads);

        var first = credential.PemPrivateKey;
        var second = credential.PemPrivateKey;

        Assert.Same(first, second);
        Assert.Equal(1, privateKey.PemReads);
    }

    [Fact]
    public void Constructor_WithAKeyThatIsNotTheCertificatePair_ThrowsThePublishedException()
    {
        var unpairedKey = new PrivateKey(CsdFixtures.UnpairedPrivateKeyBase64(), CsdFixtures.Password);

        var exception = Assert.Throws<CryptographicException>(() => new Credential(new Certificate(CsdFixtures.CertificateBase64), unpairedKey));

        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    [Fact]
    public void PrivateKey_WithAWrongPassword_ThrowsInItsConstructor()
    {
        var exception = Assert.Throws<CryptographicException>(() => new PrivateKey(CsdFixtures.PrivateKeyBase64, "wrong-password"));

        Assert.IsType<CryptographicException>(exception.InnerException);
    }

    [Fact]
    public void CreatePFX_HoldsTheCertificateAndAKeyThatSignsTheSame()
    {
        using var credential = CsdFixtures.Credential();

        using var pfx = X509CertificateLoader.LoadPkcs12(credential.CreatePFX(), CsdFixtures.Password, X509KeyStorageFlags.EphemeralKeySet);
        using var pfxKey = pfx.GetRSAPrivateKey()!;
        var input = CsdFixtures.SignedInput(0);
        var signature = pfxKey.SignData(System.Text.Encoding.UTF8.GetBytes(input), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        Assert.Equal(Convert.FromBase64String(CsdFixtures.CertificateBase64), pfx.RawData);
        Assert.Equal(CsdFixtures.PublishedSignatureHashes("SHA256")[0], CsdFixtures.Sha256Hex(signature));
    }

    [Fact]
    public void Dispose_ReleasesThePrivateKeyPassedToTheConstructor_AndCanBeCalledTwice()
    {
        var privateKey = new PrivateKey(CsdFixtures.PrivateKeyBase64, CsdFixtures.Password);
        var credential = new Credential(new Certificate(CsdFixtures.CertificateBase64), privateKey);
        var input = CsdFixtures.SignedInput(0);
        credential.CreatePFX();

        credential.Dispose();
        credential.Dispose();

        Assert.Throws<ObjectDisposedException>(() => privateKey.SignData(input, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Fact]
    public void Dispose_KeyMembersThrowAfterwards_EvenWhenTheKeyIsNotDisposable()
    {
        var privateKey = new PemCountingPrivateKey(new PrivateKey(CsdFixtures.PrivateKeyBase64, CsdFixtures.Password));
        var credential = new Credential(new Certificate(CsdFixtures.CertificateBase64), privateKey);
        var input = CsdFixtures.SignedInput(0);
        var signature = credential.SignData(input);
        _ = credential.PemPrivateKey;
        credential.CreatePFX();

        credential.Dispose();

        Assert.Throws<ObjectDisposedException>(() => credential.SignData(input));
        Assert.Throws<ObjectDisposedException>(() => credential.VerifyData(System.Text.Encoding.UTF8.GetBytes(input), signature));
        Assert.Throws<ObjectDisposedException>(() => credential.CreatePFX());
        Assert.Throws<ObjectDisposedException>(() => credential.PemPrivateKey);
    }

    [Fact]
    public void PrivateKeyDispose_ReleasesItsRsa()
    {
        var privateKey = new PrivateKey(CsdFixtures.PrivateKeyBase64, CsdFixtures.Password);

        privateKey.Dispose();

        Assert.Throws<ObjectDisposedException>(() => privateKey.RsaPrivateKey.ExportParameters(false));
    }

    /// <summary>Delega en una llave real y cuenta cuántas veces se pide su PEM.</summary>
    private sealed class PemCountingPrivateKey(IPrivateKey inner) : IPrivateKey
    {
        private int pemReads;

        public int PemReads => pemReads;

        public string Base64 => inner.Base64;

        public string PasswordPhrase => inner.PasswordPhrase;

        public RSA RsaPrivateKey => inner.RsaPrivateKey;

        public byte[] PrivateKeyBytes => inner.PrivateKeyBytes;

        public byte[] PasswordPhraseBytes => inner.PasswordPhraseBytes;

        public string GetPemRepresentation()
        {
            Interlocked.Increment(ref pemReads);
            return inner.GetPemRepresentation();
        }

        public byte[] SignData(string toSign, HashAlgorithmName algorithm, RSASignaturePadding padding) => inner.SignData(toSign, algorithm, padding);

        public bool VerifyData(byte[] dataToVerify, byte[] signedData, HashAlgorithmName algorithm, RSASignaturePadding padding) =>
            inner.VerifyData(dataToVerify, signedData, algorithm, padding);
    }
}
