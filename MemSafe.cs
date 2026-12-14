using System;
using System.Runtime.InteropServices;

namespace GpTuner
{
    /// <summary>
    /// Readability checks based on VirtualQuery. Every raw read in this plugin goes through here,
    /// so a wrong-but-plausible pointer can no longer take the game down with an access violation.
    /// </summary>
    public static unsafe class MemSafe
    {
        private const int InfoSize = 48;          // sizeof(MEMORY_BASIC_INFORMATION) on x64
        private const uint MEM_COMMIT = 0x1000;
        private const uint PAGE_NOACCESS = 0x01;
        private const uint PAGE_GUARD = 0x100;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint VirtualQuery(nint lpAddress, byte[] lpBuffer, nint dwLength);

        /// <summary>True if [address, address+size) is committed and readable.</summary>
        public static bool IsReadable(nint address, int size)
        {
            if (address == 0 || size <= 0)
                return false;

            var buffer = new byte[InfoSize];
            nint end = address + size - 1;

            if (!IsReadablePage(address, buffer))
                return false;

            // Region of the first byte.
            nint baseAddr = (nint)BitConverter.ToInt64(buffer, 0x00);
            long regionSize = BitConverter.ToInt64(buffer, 0x18);
            if (address < baseAddr || address >= baseAddr + regionSize)
                return false;

            // The range spans a region boundary: check the last byte too. Compare against the region
            // end, not address + size, or a range that runs past a committed region is accepted.
            if (end < baseAddr + regionSize)
                return true;

            return IsReadablePage(end, buffer);
        }

        private static bool IsReadablePage(nint address, byte[] buffer)
        {
            Array.Clear(buffer, 0, buffer.Length);
            if (VirtualQuery(address, buffer, InfoSize) == 0)
                return false;

            uint state = BitConverter.ToUInt32(buffer, 0x20);
            uint protect = BitConverter.ToUInt32(buffer, 0x24);

            if (state != MEM_COMMIT)
                return false;
            if ((protect & PAGE_NOACCESS) != 0)
                return false;
            if ((protect & PAGE_GUARD) != 0)
                return false;

            return true;
        }

        public static bool TryRead<T>(nint address, out T value) where T : unmanaged
        {
            if (!IsReadable(address, sizeof(T)))
            {
                value = default;
                return false;
            }

            value = MemoryUtilRead<T>(address);
            return true;
        }

        public static bool TryReadBytes(nint address, int size, out byte[] bytes)
        {
            if (!IsReadable(address, size))
            {
                bytes = Array.Empty<byte>();
                return false;
            }

            bytes = new byte[size];
            Marshal.Copy(address, bytes, 0, size);
            return true;
        }

        private static T MemoryUtilRead<T>(nint address) where T : unmanaged
        {
            return *(T*)address;
        }
    }
}
