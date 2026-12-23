using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace WinVora
{
    // Liest das Zertifikat, mit dem eine Datei signiert wurde. Prüft nur, ob eine
    // eingebettete Signatur vorhanden ist, nicht ob Windows ihr vertraut.
    internal static class FileSignature
    {
        private const uint QueryFile = 1;
        private const uint ContentEmbeddedSignature = 1 << 10;
        private const uint FormatBinary = 1 << 1;
        private const uint SignerCertInfo = 7;
        private const uint FindSubjectCertificate = 11 << 16;
        private const uint X509AndPkcs7Encoding = 0x00010001;

        internal static X509Certificate2? TryGetSigner(string path)
        {
            IntPtr store = IntPtr.Zero, message = IntPtr.Zero, info = IntPtr.Zero, context = IntPtr.Zero;
            try
            {
                if (!CryptQueryObject(QueryFile, path, ContentEmbeddedSignature, FormatBinary, 0,
                        IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out store, out message, IntPtr.Zero)) return null;

                uint size = 0;
                if (!CryptMsgGetParam(message, SignerCertInfo, 0, IntPtr.Zero, ref size) || size == 0) return null;
                info = Marshal.AllocHGlobal((int)size);
                if (!CryptMsgGetParam(message, SignerCertInfo, 0, info, ref size)) return null;

                context = CertFindCertificateInStore(store, X509AndPkcs7Encoding, 0, FindSubjectCertificate, info, IntPtr.Zero);
                return context == IntPtr.Zero ? null : new X509Certificate2(context);
            }
            finally
            {
                if (context != IntPtr.Zero) CertFreeCertificateContext(context);
                if (info != IntPtr.Zero) Marshal.FreeHGlobal(info);
                if (message != IntPtr.Zero) CryptMsgClose(message);
                if (store != IntPtr.Zero) CertCloseStore(store, 0);
            }
        }

        [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptQueryObject(uint objectType, string path, uint contentTypes, uint formatTypes,
            uint flags, IntPtr encoding, IntPtr contentType, IntPtr formatType, out IntPtr store, out IntPtr message, IntPtr context);

        [DllImport("crypt32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptMsgGetParam(IntPtr message, uint type, uint index, IntPtr data, ref uint size);

        [DllImport("crypt32.dll", SetLastError = true)]
        private static extern IntPtr CertFindCertificateInStore(IntPtr store, uint encoding, uint flags, uint findType,
            IntPtr parameter, IntPtr previous);

        [DllImport("crypt32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CertFreeCertificateContext(IntPtr context);

        [DllImport("crypt32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptMsgClose(IntPtr message);

        [DllImport("crypt32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CertCloseStore(IntPtr store, uint flags);
    }
}
