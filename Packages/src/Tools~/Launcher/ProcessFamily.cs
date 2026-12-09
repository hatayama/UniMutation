using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Finds the processes that a process started, directly or through others. .NET can end such a family, but not list it.
    /// </summary>
    internal static class ProcessFamily
    {
        private const uint ListByParent = 6;
        private const uint SnapshotProcesses = 2;
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        /// <summary>
        /// The ids of the process and of all its descendants that are running now.
        /// </summary>
        public static IReadOnlyCollection<int> IdsOf(int rootId)
        {
            if (OperatingSystem.IsMacOS())
            {
                return Collect(rootId, ChildrenOnMac);
            }

            if (OperatingSystem.IsWindows())
            {
                ILookup<int, int> children = ChildrenByParentOnWindows();
                return Collect(rootId, parent => children[parent].Where(child => StartedAfter(child, parent)));
            }

            ILookup<int, int> childrenByParent = ChildrenByParentOnLinux();
            return Collect(rootId, parent => childrenByParent[parent]);
        }

        /// <summary>
        /// The root and everything below it. An id that comes up again is not followed twice.
        /// </summary>
        internal static IReadOnlyCollection<int> Collect(int rootId, Func<int, IEnumerable<int>> childrenOf)
        {
            HashSet<int> found = new HashSet<int> { rootId };
            Queue<int> open = new Queue<int>(found);
            while (open.Count > 0)
            {
                foreach (int child in childrenOf(open.Dequeue()).Where(found.Add))
                {
                    open.Enqueue(child);
                }
            }

            return found;
        }

        private static IEnumerable<int> ChildrenOnMac(int parentId)
        {
            int[] ids = new int[1024];
            int bytes = proc_listpids(ListByParent, (uint)parentId, ids, ids.Length * sizeof(int));
            return ids.Take(Math.Max(0, bytes) / sizeof(int)).Where(id => id > 0);
        }

        private static ILookup<int, int> ChildrenByParentOnLinux()
        {
            List<(int Parent, int Child)> pairs = new List<(int Parent, int Child)>();
            foreach (string folder in Directory.EnumerateDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(folder), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
                {
                    continue;
                }

                string? parent = ProcStatus.ReadOrEmpty(id).Split('\n').FirstOrDefault(line => line.StartsWith("PPid:", StringComparison.Ordinal));
                if (parent != null)
                {
                    pairs.Add((int.Parse(parent.Substring("PPid:".Length).Trim(), NumberStyles.None, CultureInfo.InvariantCulture), id));
                }
            }

            return pairs.ToLookup(pair => pair.Parent, pair => pair.Child);
        }

        private static ILookup<int, int> ChildrenByParentOnWindows()
        {
            List<(int Parent, int Child)> pairs = new List<(int Parent, int Child)>();
            IntPtr snapshot = CreateToolhelp32Snapshot(SnapshotProcesses, 0);
            if (snapshot == InvalidHandle)
            {
                // The root alone still counts then. A failed look at the memory must not end a run of hours.
                return pairs.ToLookup(pair => pair.Parent, pair => pair.Child);
            }

            try
            {
                ProcessEntry entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
                for (bool more = Process32FirstW(snapshot, ref entry); more; more = Process32NextW(snapshot, ref entry))
                {
                    pairs.Add(((int)entry.ParentProcessId, (int)entry.ProcessId));
                }
            }
            finally
            {
                CloseHandle(snapshot);
            }

            return pairs.ToLookup(pair => pair.Parent, pair => pair.Child);
        }

        // Windows keeps the id of a parent that has ended and gives it to new processes, so an older process can seem to be a child.
        private static bool StartedAfter(int childId, int parentId)
        {
            try
            {
                using Process child = Process.GetProcessById(childId);
                using Process parent = Process.GetProcessById(parentId);
                return child.StartTime >= parent.StartTime;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
            {
                // One of them has ended, or it belongs to the system.
                return false;
            }
        }

        [DllImport("/usr/lib/libproc.dylib")]
        private static extern int proc_listpids(uint type, uint typeInfo, [Out] int[] buffer, int bufferSize);

        [DllImport("kernel32.dll")]
        private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        // PROCESSENTRY32W of <tlhelp32.h>.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry
        {
            public uint Size;
            public uint Usage;
            public uint ProcessId;
            public UIntPtr DefaultHeapId;
            public uint ModuleId;
            public uint Threads;
            public uint ParentProcessId;
            public int BasePriority;
            public uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string ExeFile;
        }
    }
}
