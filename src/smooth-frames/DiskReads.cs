using System.Runtime.InteropServices;

namespace SmoothFrames
{
    /// <summary>
    /// How many pieces of memory Windows had to fetch back from the disk since it started, for all programs together. When the
    /// PC is short of memory, a recording that wasn't used for a while lies on the disk, and the sound has to wait for it.
    /// </summary>
    internal static class DiskReads
    {
        private const int PerformanceInformation = 2, PageReadCount = 80; // the class, and where the count lies in its answer
        private static readonly byte[] Answer = new byte[1024];
        private static bool broken;

        [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int kind, byte[] answer, int size, out int used);

        /// <summary>The count, which starts again at 0 after four billion, or null where Windows doesn't tell.</summary>
        public static uint? Pages()
        {
            if (broken) return null;
            try
            {
                if (NtQuerySystemInformation(PerformanceInformation, Answer, Answer.Length, out int used) == 0 && used > PageReadCount + 4)
                    return System.BitConverter.ToUInt32(Answer, PageReadCount);
            }
            catch (System.Exception) { }
            broken = true;
            return null;
        }
    }
}
