using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace SC2AICommander.Api;

/// <summary>
/// The one job object of the program. Every launched SC2 is in it, so they all end when the program ends.
/// </summary>
internal static class Sc2JobObject
{
    // Never closed: closing the handle ends every SC2 in the job.
    private static readonly Lazy<SafeFileHandle> Job = new(NativeMethods.CreateKillOnCloseJob);

    public static void Assign(Process process)
    {
        if (!NativeMethods.TryAssignToJob(Job.Value, process.SafeHandle, out var error) && !process.HasExited)
        {
            throw new Win32Exception(error);
        }
    }
}
