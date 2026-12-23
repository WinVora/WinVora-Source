using System.IO;
using System.Security.Cryptography.X509Certificates;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class FileSignatureTests
{
    [TestMethod]
    public void SignerOfASignedFileIsRead()
    {
        // Die .NET-Laufzeit ist eingebettet von Microsoft signiert.
        using X509Certificate2? signer = FileSignature.TryGetSigner(typeof(object).Assembly.Location);
        Assert.IsNotNull(signer);
        StringAssert.Contains(signer.Subject, "Microsoft Corporation");
    }

    [TestMethod]
    public void UnsignedAndMissingFilesHaveNoSigner()
    {
        string ownFile = typeof(FileSignatureTests).Assembly.Location;
        Assert.IsNull(FileSignature.TryGetSigner(ownFile));
        Assert.IsNull(FileSignature.TryGetSigner(Path.Combine(Path.GetTempPath(), "WinVora-gibt-es-nicht.exe")));
    }
}
