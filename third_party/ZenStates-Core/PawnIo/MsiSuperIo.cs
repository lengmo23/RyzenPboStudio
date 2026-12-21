using System;
using System.Diagnostics;
using System.Threading;

namespace ZenStates.Core
{
    /// <summary>
    /// CPU VDDIO measured by the NCT6687 Super I/O on MSI AM5 boards, through the PawnIO LpcIO module.
    /// Registers and channel mapping as in upstream ZenStates-Core / LibreHardwareMonitor (NCT6687D-R).
    /// No monitoring or fan register is written.
    /// </summary>
    public static class MsiSuperIo
    {
        private const byte ChipId = 0xD5;
        private const byte ChipRevision = 0x92;
        private const byte HardwareMonitorLdn = 0x0B;

        // EC space access: offsets from the runtime base address
        private const int PageOffset = 4;
        private const int IndexOffset = 5;
        private const int DataOffset = 6;
        private const byte PageSelect = 0xFF;

        // VIN3, 12 bits across two registers, behind a 1:1 divider
        private const int CpuVddioRegister = 0x126;

        private static readonly object Gate = new object();
        private static PawnIo _module;
        private static int _base;
        private static bool _detected;

        /// <summary>CPU VDDIO in mV, or null when the chip is absent, busy or reports an implausible value.</summary>
        public static int? ReadCpuVddioMv()
        {
            lock (Gate)
            {
                if (_detected && _base == 0)
                    return null;
                if (!Mutexes.WaitIsaBus(500))
                    return null;
                try
                {
                    if (!_detected)
                    {
                        Detect();
                        _detected = true;
                    }
                    if (_base == 0 || !ReadEc(CpuVddioRegister, out int high) || !ReadEc(CpuVddioRegister + 1, out int low))
                        return null;
                    int mv = (high * 16 + (low >> 4)) * 2;
                    return mv >= 1000 && mv <= 1700 ? mv : (int?)null;
                }
                finally
                {
                    Mutexes.ReleaseIsaBus();
                }
            }
        }

        private static void Detect()
        {
            _module = PawnIo.LoadModuleFromResource(typeof(MsiSuperIo).Assembly, "ZenStates.Core.Resources.PawnIo.LpcIO.bin");
            for (int slot = 0; slot < 2 && _module.IsLoaded; slot++)
            {
                int port = slot == 0 ? 0x2E : 0x4E;
                if (!Call("ioctl_select_slot", slot))
                    continue;
                // Enter configuration mode
                Call("ioctl_pio_outb", port, 0x87);
                Call("ioctl_pio_outb", port, 0x87);
                try
                {
                    if (!Read("ioctl_superio_inb", 0x20, out int id) || id != ChipId ||
                        !Read("ioctl_superio_inb", 0x21, out int revision) || revision != ChipRevision)
                        continue;
                    // The module only allows runtime ports it has found itself
                    if (!Call("ioctl_find_bars") || !Call("ioctl_superio_outb", 0x07, HardwareMonitorLdn) ||
                        !Read("ioctl_superio_inw", 0x60, out int address))
                        continue;
                    Thread.Sleep(1);
                    if (Read("ioctl_superio_inw", 0x60, out int verify) && address == verify &&
                        address >= 0x100 && (address & 0xF007) == 0)
                    {
                        _base = address;
                        return;
                    }
                }
                finally
                {
                    Call("ioctl_pio_outb", port, 0xAA);   // leave configuration mode
                }
            }
            _module.Close();
        }

        private static bool ReadEc(int register, out int value)
        {
            value = 0;
            // The page register reads 0xFF while no other program is using the EC space
            var wait = Stopwatch.StartNew();
            while (true)
            {
                if (!Read("ioctl_pio_inb", _base + PageOffset, out int page))
                    return false;
                if (page == PageSelect)
                    break;
                if (wait.ElapsedMilliseconds >= 500)
                {
                    Call("ioctl_pio_outb", _base + PageOffset, PageSelect);
                    break;
                }
                Thread.Sleep(1);
            }
            bool ok = Call("ioctl_pio_outb", _base + PageOffset, register >> 8) &&
                      Call("ioctl_pio_outb", _base + IndexOffset, register & 0xFF) &&
                      Read("ioctl_pio_inb", _base + DataOffset, out value);
            Call("ioctl_pio_outb", _base + PageOffset, PageSelect);
            return ok;
        }

        private static bool Call(string name, params long[] input) =>
            _module.ExecuteHr(name, input, (uint)input.Length, new long[0], 0, out _) == 0;

        private static bool Read(string name, int input, out int value)
        {
            var output = new long[1];
            bool ok = _module.ExecuteHr(name, new long[] { input }, 1, output, 1, out uint size) == 0 && size > 0;
            value = (int)(output[0] & 0xFFFF);
            return ok;
        }
    }
}
