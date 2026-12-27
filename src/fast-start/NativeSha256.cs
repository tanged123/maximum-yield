using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// SHA-256 by Windows instead of by Mono's C# version. Some mods check hundreds of megabytes of their
    /// own files at every start, which takes seconds in C# and a fraction of that in Windows.
    /// </summary>
    public sealed class NativeSha256 : SHA256
    {
        private static IntPtr algorithm;
        private IntPtr hash;

        internal static void Install(Harmony harmony)
        {
            Check(BCryptOpenAlgorithmProvider(out algorithm, "SHA256", null, 0));
            // Known answer first: a wrong hash would make mods reject their own files.
            using (var test = new NativeSha256())
            {
                string abc = BitConverter.ToString(test.ComputeHash(new byte[] { 0x61, 0x62, 0x63 })).Replace("-", "");
                if (abc != "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD") throw new CryptographicException("wrong SHA-256");
            }
            harmony.Patch(AccessTools.Method(typeof(SHA256), nameof(Create), Type.EmptyTypes),
                prefix: Patcher.Method(typeof(NativeSha256), nameof(CreatePrefix)));
        }

        private static bool CreatePrefix(ref SHA256 __result)
        {
            try { __result = new NativeSha256(); return false; }
            catch (Exception) { return true; }
        }

        public NativeSha256()
        {
            HashSizeValue = 256;
            Initialize();
        }

        public override void Initialize()
        {
            Release();
            Check(BCryptCreateHash(algorithm, out hash, IntPtr.Zero, 0, IntPtr.Zero, 0, 0));
        }

        protected override unsafe void HashCore(byte[] array, int start, int size)
        {
            if (size == 0) return;
            fixed (byte* data = &array[start]) Check(BCryptHashData(hash, data, size, 0));
        }

        protected override byte[] HashFinal()
        {
            var result = new byte[32];
            Check(BCryptFinishHash(hash, result, result.Length, 0));
            return result;
        }

        /// <summary>Ends as if this had worked out a hash that is known already.</summary>
        internal byte[] Finish(byte[] known)
        {
            HashValue = known;
            Initialize();
            return (byte[])known.Clone();
        }

        protected override void Dispose(bool disposing)
        {
            Release();
            base.Dispose(disposing);
        }

        ~NativeSha256() { Release(); }

        private void Release()
        {
            if (hash == IntPtr.Zero) return;
            BCryptDestroyHash(hash);
            hash = IntPtr.Zero;
        }

        private static void Check(int status)
        {
            if (status != 0) throw new Win32Exception(status, $"BCrypt status 0x{status:X8}");
        }

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int BCryptOpenAlgorithmProvider(out IntPtr algorithm, string id, string implementation, int flags);
        [DllImport("bcrypt.dll")]
        private static extern int BCryptCreateHash(IntPtr algorithm, out IntPtr hash, IntPtr obj, int objSize, IntPtr secret, int secretSize, int flags);
        [DllImport("bcrypt.dll")]
        private static extern unsafe int BCryptHashData(IntPtr hash, byte* data, int size, int flags);
        [DllImport("bcrypt.dll")]
        private static extern int BCryptFinishHash(IntPtr hash, byte[] output, int size, int flags);
        [DllImport("bcrypt.dll")]
        private static extern int BCryptDestroyHash(IntPtr hash);
    }
}
