using System;
using System.Runtime.InteropServices;

namespace FastStart
{
    /// <summary>What Windows says about memory. "Commit" is what runs out when the PC is out of memory.</summary>
    internal static class Memory
    {
        private const long MB = 1L << 20;

        public static long HeldMB()
        {
            try
            {
                var process = new ProcessCounters { Size = Marshal.SizeOf(typeof(ProcessCounters)) };
                return K32GetProcessMemoryInfo(GetCurrentProcess(), ref process, process.Size) ? (long)process.PrivateUsage / MB : -1;
            }
            catch (Exception) { return -1; }
        }

        public static string Summary()
        {
            try
            {
                var process = new ProcessCounters { Size = Marshal.SizeOf(typeof(ProcessCounters)) };
                K32GetProcessMemoryInfo(GetCurrentProcess(), ref process, process.Size);
                var pc = new MemoryStatus { Length = Marshal.SizeOf(typeof(MemoryStatus)) };
                GlobalMemoryStatusEx(ref pc);
                return $"game: commit {(long)process.PrivateUsage / MB}, in RAM {(long)process.WorkingSet / MB}, C# objects {GC.GetTotalMemory(false) / MB}; "
                    + $"PC: commit {(pc.TotalPageFile - pc.AvailPageFile) / MB} of {pc.TotalPageFile / MB}, RAM free {pc.AvailPhys / MB} of {pc.TotalPhys / MB}";
            }
            catch (Exception e) { return e.Message; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessCounters
        {
            public int Size, PageFaults;
            public UIntPtr PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool, PeakNonPagedPool, NonPagedPool, PagefileUsage, PeakPagefileUsage, PrivateUsage;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public int Length, Load;
            public long TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] private static extern bool K32GetProcessMemoryInfo(IntPtr process, ref ProcessCounters counters, int size);
        [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    }
}
