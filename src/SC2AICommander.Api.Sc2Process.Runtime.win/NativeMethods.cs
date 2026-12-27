using System.Buffers.Binary;
using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SC2AICommander.Api;

/// <summary>One listening TCP address and the process that owns it.</summary>
internal readonly record struct TcpListenerRow(IPAddress Address, int Port, int ProcessId);

/// <summary>The Windows functions the runtime calls, behind safe methods.</summary>
internal static partial class NativeMethods
{
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JobObjectLimitKillOnJobClose = 0x2000;
    private const uint AddressFamilyIPv4 = 2;
    private const uint AddressFamilyIPv6 = 23;
    private const int TcpTableOwnerPidListener = 3;
    private const uint NoError = 0;
    private const uint ErrorInsufficientBuffer = 122;

    /// <summary>Creates a job object that ends its processes when the last handle to it closes.</summary>
    public static SafeFileHandle CreateKillOnCloseJob()
    {
        // Null security attributes keep the handle from being inherited. A child that held it would keep the job open.
        var job = CreateJobObject(IntPtr.Zero, name: null);
        if (job.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        var limits = new ExtendedLimitInformation
        {
            BasicLimitInformation = new BasicLimitInformation { LimitFlags = JobObjectLimitKillOnJobClose },
        };
        if (!SetInformationJobObject(
                job, JobObjectExtendedLimitInformation, in limits, (uint)Marshal.SizeOf<ExtendedLimitInformation>()))
        {
            var error = Marshal.GetLastPInvokeError();
            job.Dispose();
            throw new Win32Exception(error);
        }

        return job;
    }

    /// <summary>Puts the process in the job. On failure <paramref name="error"/> is the Windows error code.</summary>
    public static bool TryAssignToJob(SafeFileHandle job, SafeProcessHandle process, out int error)
    {
        var assigned = AssignProcessToJobObject(job, process);
        error = assigned ? 0 : Marshal.GetLastPInvokeError();
        return assigned;
    }

    /// <summary>All IPv4 and IPv6 TCP listeners of the machine.</summary>
    public static IReadOnlyList<TcpListenerRow> ReadTcpListeners()
    {
        var rows = new List<TcpListenerRow>();

        // MIB_TCPROW_OWNER_PID: state, local address, local port, remote address, remote port, process id.
        var table = ReadListenerTable(AddressFamilyIPv4);
        for (var i = 0; i < ReadInt32(table, 0); i++)
        {
            var row = table.AsSpan(4 + (i * 24), 24);
            rows.Add(new TcpListenerRow(
                new IPAddress(row.Slice(4, 4)), ReadPort(row.Slice(8, 4)), ReadInt32(row, 20)));
        }

        // MIB_TCP6ROW_OWNER_PID: local address, scope, port, remote address, scope, port, state, process id.
        table = ReadListenerTable(AddressFamilyIPv6);
        for (var i = 0; i < ReadInt32(table, 0); i++)
        {
            var row = table.AsSpan(4 + (i * 56), 56);
            rows.Add(new TcpListenerRow(
                new IPAddress(row[..16], (uint)ReadInt32(row, 16)), ReadPort(row.Slice(20, 4)), ReadInt32(row, 52)));
        }

        return rows;
    }

    private static int ReadInt32(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(bytes[offset..]);

    // The port is in the first two bytes, in network byte order.
    private static int ReadPort(ReadOnlySpan<byte> field) => BinaryPrimitives.ReadUInt16BigEndian(field);

    private static byte[] ReadListenerTable(uint addressFamily)
    {
        var size = 0u;
        var buffer = Array.Empty<byte>();
        while (true)
        {
            // The table can grow between the call that reports the size and the next one.
            var result = GetExtendedTcpTable(
                buffer, ref size, order: false, addressFamily, TcpTableOwnerPidListener, reserved: 0);
            if (result == NoError && buffer.Length > 0)
            {
                return buffer;
            }

            if (result is not (NoError or ErrorInsufficientBuffer))
            {
                throw new Win32Exception((int)result);
            }

            buffer = new byte[Math.Max(size, 4)];
            size = (uint)buffer.Length;
        }
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true,
        StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateJobObject(IntPtr jobAttributes, string? name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(
        SafeFileHandle job, int informationClass, in ExtendedLimitInformation information, uint length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

    [LibraryImport("iphlpapi.dll")]
    private static partial uint GetExtendedTcpTable(
        [Out] byte[] table, ref uint size, [MarshalAs(UnmanagedType.Bool)] bool order, uint addressFamily,
        int tableClass, uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize;
        public nuint MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimitInformation
    {
        public BasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }
}
