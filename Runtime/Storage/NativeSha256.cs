#if UNITY_EDITOR_OSX || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Orbiters.Toolkit
{
    // The editor's Mono defaults to a managed implementation, even for streams hundreds of MB long.
    // One context per caller. Pin each input only for the native call, including non-zero offsets.
    internal sealed class NativeSha256 : HashAlgorithm
    {
        private bool disposed;

        internal NativeSha256()
        {
            HashSizeValue = 256;
#if UNITY_EDITOR_WIN
            Check(BCryptOpenAlgorithmProvider(out algorithm, "SHA256", null, 0));
            try { Initialize(); }
            catch { Dispose(); throw; }
#else
            Initialize();
#endif
        }

        public override void Initialize()
        {
            if (disposed) throw new ObjectDisposedException(nameof(NativeSha256));
#if UNITY_EDITOR_OSX
            Check(CC_SHA256_Init(ref context));
#else
            DestroyHash();
            Check(BCryptCreateHash(algorithm, out hash, IntPtr.Zero, 0, IntPtr.Zero, 0, 0));
#endif
            State = 0;
        }

        protected override unsafe void HashCore(byte[] array, int offset, int count)
        {
            if (count == 0) return;
            fixed (byte* input = &array[offset])
            {
#if UNITY_EDITOR_OSX
                Check(CC_SHA256_Update(ref context, (IntPtr)input, (uint)count));
#else
                Check(BCryptHashData(hash, (IntPtr)input, count, 0));
#endif
            }
        }

        protected override byte[] HashFinal()
        {
            var bytes = new byte[32];
#if UNITY_EDITOR_OSX
            Check(CC_SHA256_Final(bytes, ref context));
#else
            Check(BCryptFinishHash(hash, bytes, bytes.Length, 0));
#endif
            return bytes;
        }

        protected override void Dispose(bool disposing)
        {
            disposed = true;
#if UNITY_EDITOR_OSX
            context = default;
#else
            DestroyHash();
            if (algorithm != IntPtr.Zero) BCryptCloseAlgorithmProvider(algorithm, 0);
            algorithm = IntPtr.Zero;
#endif
            base.Dispose(disposing);
        }

#if UNITY_EDITOR_OSX
        // CommonDigest.h, CC_SHA256_CTX: 2 count, 8 hash and 16 work words (CC_LONG is uint32_t).
        [StructLayout(LayoutKind.Sequential, Size = 26 * sizeof(uint))]
        private struct Context { private uint count; }
        private Context context;
        private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";

        private static void Check(int status)
        {
            if (status != 1) throw new CryptographicException("CommonCrypto SHA-256 failed.");
        }

        [DllImport(SystemLibrary)] private static extern int CC_SHA256_Init(ref Context context);
        [DllImport(SystemLibrary)] private static extern int CC_SHA256_Update(ref Context context, IntPtr input, uint length);
        [DllImport(SystemLibrary)] private static extern int CC_SHA256_Final([Out] byte[] digest, ref Context context);
#else
        private IntPtr algorithm, hash;

        private void DestroyHash()
        {
            if (hash != IntPtr.Zero) BCryptDestroyHash(hash);
            hash = IntPtr.Zero;
        }

        private static void Check(int status)
        {
            if (status != 0) throw new CryptographicException("Windows SHA-256 status 0x" + status.ToString("X8"));
        }

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] private static extern int BCryptOpenAlgorithmProvider(out IntPtr algorithm, string id, string implementation, int flags);
        [DllImport("bcrypt.dll")] private static extern int BCryptCloseAlgorithmProvider(IntPtr algorithm, int flags);
        [DllImport("bcrypt.dll")] private static extern int BCryptCreateHash(IntPtr algorithm, out IntPtr hash, IntPtr objectBuffer, int objectBytes, IntPtr secret, int secretBytes, int flags);
        [DllImport("bcrypt.dll")] private static extern int BCryptHashData(IntPtr hash, IntPtr input, int bytes, int flags);
        [DllImport("bcrypt.dll")] private static extern int BCryptFinishHash(IntPtr hash, [Out] byte[] output, int bytes, int flags);
        [DllImport("bcrypt.dll")] private static extern int BCryptDestroyHash(IntPtr hash);
#endif
    }
}
#endif
