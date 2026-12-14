using System;
using System.Runtime.InteropServices;

namespace GpTuner
{
    public static unsafe class MemWrite
    {
        private const uint PAGE_EXECUTE_READWRITE = 0x40;
        private const uint PAGE_READWRITE = 0x04;

        // dwSize is SIZE_T: keep a single nuint overload, two overloads differing only by
        // nint/nuint are the same CLR signature and must not be declared twice.
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtect(nint lpAddress, nuint dwSize, uint flNewProtect, out uint lpflOldProtect);

        /// <summary>Writes a float to a game address, temporarily unlocking the page.</summary>
        public static bool TryWrite(nint address, float value)
        {
            if (address == 0 || !MemSafe.IsReadable(address, sizeof(float)))
                return false;

            if (!VirtualProtect(address, (nuint)sizeof(float), PAGE_READWRITE, out uint old))
                return false;

            *(float*)address = value;

            VirtualProtect(address, (nuint)sizeof(float), old, out _);
            return true;
        }

        /// <summary>Writes a uint32 to a game address, temporarily unlocking the page.</summary>
        public static bool TryWriteUInt(nint address, uint value)
        {
            if (address == 0 || !MemSafe.IsReadable(address, sizeof(uint)))
                return false;

            if (!VirtualProtect(address, (nuint)sizeof(uint), PAGE_READWRITE, out uint old))
                return false;

            *(uint*)address = value;

            VirtualProtect(address, (nuint)sizeof(uint), old, out _);
            return true;
        }

        /// <summary>Patches bytes in the game module.</summary>
        public static bool PatchBytes(nint address, byte[] bytes)
        {
            if (address == 0 || bytes == null || bytes.Length == 0)
                return false;

            if (!VirtualProtect(address, (nuint)bytes.Length, PAGE_EXECUTE_READWRITE, out uint old))
                return false;

            for (int i = 0; i < bytes.Length; i++)
                *(byte*)(address + i) = bytes[i];

            VirtualProtect(address, (nuint)bytes.Length, old, out _);
            return true;
        }
    }
}
