using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

internal static class Device
{
    const string Root = @"SYSTEM\CurrentControlSet\";
    const string Usb = @"USB\VID_CAFE&PID_4019";
    const string Printer = @"USBPRINT\PAPER_IS_DEADPID-2350\";

    static string Value(string key, string name)
    {
        using (var k = Registry.LocalMachine.OpenSubKey(Root + key))
            return k == null ? null : k.GetValue(name) as string;
    }

    static string Port(string id)
    {
        return Value(@"Enum\" + id + @"\Device Parameters", "PortName");
    }

    internal static string Match(IEnumerable<string> ids, string monitor, string usbPort,
                                 Func<string,string> port)
    {
        string parent = null, serial = null, printer = null, printInterface = null;
        foreach (string raw in ids)
        {
            string id = raw.ToUpperInvariant();
            if (id.StartsWith(Usb + @"\", StringComparison.Ordinal))
            {
                if (parent != null) return null;
                parent = id;
            }
            else if (id.StartsWith(Usb + @"&MI_00\", StringComparison.Ordinal))
            {
                if (serial != null) return null;
                serial = id;
            }
            else if (id.StartsWith(Usb + @"&MI_02\", StringComparison.Ordinal))
            {
                if (printInterface != null) return null;
                printInterface = id;
            }
            else if (id.StartsWith(Printer, StringComparison.Ordinal))
            {
                if (printer != null) return null;
                printer = id;
            }
        }
        if (parent == null || printer == null || serial == null || printInterface == null ||
            !String.Equals(printInterface, monitor, StringComparison.OrdinalIgnoreCase) ||
            !Regex.IsMatch(usbPort ?? "", @"^USB[0-9]+\z") || port(printer) != usbPort)
            return null;
        string com = port(serial);
        return Regex.IsMatch(com ?? "", @"^COM[0-9]+\z") ? com : null;
    }

    internal static string Detect()
    {
        string usbPort;
        if (!EmptyQueue(out usbPort)) return null;
        var ids = new List<string>();
        using (var search = new ManagementObjectSearcher(
            @"SELECT DeviceID, PNPClass, Status FROM Win32_PnPEntity WHERE Present=True AND " +
            @"(DeviceID LIKE 'USB\\VID_CAFE&PID_4019%' OR DeviceID LIKE 'USBPRINT\\PAPER_IS_DEADPID-2350\\%')"))
        using (var rows = search.Get())
        foreach (ManagementObject row in rows)
        using (row)
        {
            string id = (string)row["DeviceID"];
            if (!String.Equals((string)row["Status"], "OK", StringComparison.OrdinalIgnoreCase))
                continue;
            if (id.StartsWith(Usb + @"&MI_00\", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals((string)row["PNPClass"], "Ports", StringComparison.OrdinalIgnoreCase))
                return null;
            ids.Add(id);
        }
        return Match(ids, Value(@"Control\Print\Monitors\USB Monitor\Ports\" + usbPort,
                                "Device Id"), usbPort, Port);
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode)]
    static extern bool OpenPrinter(string name, out IntPtr handle, IntPtr defaults);
    [DllImport("winspool.drv", CharSet = CharSet.Unicode)]
    static extern bool GetPrinter(IntPtr handle, uint level, IntPtr data, uint size, out uint needed);
    [DllImport("winspool.drv")]
    static extern bool ClosePrinter(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    struct PrinterInfo2
    {
        public IntPtr Server, Name, Share, PortName, Driver, Comment, Location, DevMode,
            Separator, Processor, DataType, Parameters, Security;
        public uint Attributes, Priority, DefaultPriority, StartTime, UntilTime, Status, Jobs, AveragePPM;
    }

    static bool EmptyQueue(out string port)
    {
        port = null;
        IntPtr handle;
        if (!OpenPrinter("PID-2350", out handle, IntPtr.Zero)) return false;
        IntPtr data = IntPtr.Zero;
        try
        {
            uint size;
            GetPrinter(handle, 2, IntPtr.Zero, 0, out size);
            if (size < Marshal.SizeOf(typeof(PrinterInfo2))) return false;
            data = Marshal.AllocHGlobal(checked((int)size));
            if (!GetPrinter(handle, 2, data, size, out size)) return false;
            var info = (PrinterInfo2)Marshal.PtrToStructure(data, typeof(PrinterInfo2));
            const uint shared = 8, network = 16, local = 64;
            port = Marshal.PtrToStringUni(info.PortName);
            return info.Jobs == 0 && (info.Attributes & (shared | network | local)) == local &&
                Marshal.PtrToStringUni(info.Driver) == "MS Publisher Color Printer" &&
                Regex.IsMatch(port ?? "", @"^USB[0-9]+\z");
        }
        finally
        {
            Marshal.FreeHGlobal(data);
            ClosePrinter(handle);
        }
    }
}
