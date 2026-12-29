#if UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// U3.3.16 (OI-25): how long the main thread was held by a lock inside the Windows graphics kernel. On the owner's PC, while its
    /// session is unlocked, the driver of the NVIDIA card holds that lock for 70 to 270 ms about every ten seconds, and every program
    /// that hands work to the card waits, also one without Unity. Such a wait says nothing about the app, so a test may keep it apart.
    /// Without a graphics card (-nographics, as the export runs the tests) Unity hands over nothing, but its main thread can wait the same
    /// way while it asks Windows for messages: 549 ms in NtUserPeekMessage, once in nine minutes (U3.3.18).
    /// It is recognised by name and never by its length: a second thread asks Windows what the main thread waits for (a kernel resource)
    /// and in which system call (one of NtGdiDdDDI…, or NtUserPeekMessage). Time counts only between two looks at one and the same wait. A
    /// stop for any other reason, a collection too, is not counted, and nothing is when Windows does not answer.
    /// </summary>
    internal sealed class GraphicsLock : IDisposable
    {
        private const int SystemThreadInformation = 40, LastSystemCall = 21;
        private const uint Waiting = 5, KernelResource = 27;

        [StructLayout(LayoutKind.Sequential)]
        private struct ThreadInfo
        {
            public long Kernel, User, Created;
            public uint WaitTime;
            public IntPtr Start, Process, Thread;
            public int Priority, BasePriority;
            public uint Switches, State, Reason;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CallInfo
        {
            public IntPtr Argument;
            public ushort Number;
            public long WaitTime;
        }

        [DllImport("ntdll")] private static extern int NtQueryInformationThread(IntPtr thread, int what, ref ThreadInfo info, int size, IntPtr read);
        [DllImport("ntdll")] private static extern int NtQueryInformationThread(IntPtr thread, int what, ref CallInfo info, int size, IntPtr read);
        [DllImport("kernel32")] private static extern IntPtr OpenThread(uint access, bool inherit, uint id);
        [DllImport("kernel32")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWaitableTimerExW(IntPtr security, string name, uint flags, uint access);
        [DllImport("kernel32")] private static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr done, IntPtr argument, bool resume);
        [DllImport("kernel32")] private static extern uint WaitForSingleObject(IntPtr handle, uint ms);

        private readonly Dictionary<int,string> _calls = Calls();
        private readonly IntPtr _main = OpenThread(0x48,false,GetCurrentThreadId());
        // The usual timer of Windows is too coarse: 15.6 ms.
        private readonly IntPtr _timer = CreateWaitableTimerExW(IntPtr.Zero,null,2,0x1F0003);
        private readonly Thread _looks;
        private volatile bool _closed;
        private volatile string _call = "";
        private long _held;

        /// <summary>Opened by the main thread, which is the one it watches.</summary>
        public GraphicsLock()
        {
            _looks = new Thread(Look) { IsBackground = true, Name = "Graphics lock", Priority = ThreadPriority.AboveNormal };
            _looks.Start();
        }

        /// <summary>Milliseconds so far that the main thread was held by the lock.</summary>
        public double Milliseconds => Interlocked.Read(ref _held)*1000.0/Stopwatch.Frequency;
        /// <summary>The system call of the last such wait.</summary>
        public string Call => _call;
        /// <summary>Windows answers, and the names of its graphics calls are known.</summary>
        public bool Works
        {
            get
            {
                var info = new ThreadInfo();
                return _calls.Count > 0 && _timer != IntPtr.Zero && NtQueryInformationThread(_main,SystemThreadInformation,ref info,Marshal.SizeOf<ThreadInfo>(),IntPtr.Zero) == 0;
            }
        }

        private void Look()
        {
            if (!Works) return;
            int infoSize = Marshal.SizeOf<ThreadInfo>(), callSize = Marshal.SizeOf<CallInfo>();
            var info = new ThreadInfo();
            var call = new CallInfo();
            bool held = false;
            uint switches = 0;
            long seen = 0;
            while (!_closed)
            {
                long before = Stopwatch.GetTimestamp();
                bool waits = NtQueryInformationThread(_main,SystemThreadInformation,ref info,infoSize,IntPtr.Zero) == 0 && info.State == Waiting && info.Reason == KernelResource;
                // The thread has not run since the last look, so it was in that wait all the time.
                if (waits && held && info.Switches == switches) Interlocked.Add(ref _held,before-seen);
                else if (waits && NtQueryInformationThread(_main,LastSystemCall,ref call,callSize,IntPtr.Zero) == 0 && _calls.TryGetValue(call.Number,out string name)) _call = name;
                else waits = false;
                (held,switches,seen) = (waits,info.Switches,waits && held && info.Switches == switches ? before : Stopwatch.GetTimestamp());
                long due = -10000;
                SetWaitableTimer(_timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false);
                WaitForSingleObject(_timer,20);
            }
        }

        // The numbers of these calls differ between versions of Windows, so they are read from the calls themselves.
        private static Dictionary<int,string> Calls()
        {
            var calls = new Dictionary<int,string>();
            var library = GetModuleHandleW("win32u.dll");
            if (library == IntPtr.Zero) return calls;
            int exports = Marshal.ReadInt32(library,Marshal.ReadInt32(library,60)+24+112);
            int count = Marshal.ReadInt32(library,exports+24), functions = Marshal.ReadInt32(library,exports+28), names = Marshal.ReadInt32(library,exports+32), order = Marshal.ReadInt32(library,exports+36);
            for (int i = 0; i < count; i++)
            {
                string name = Marshal.PtrToStringAnsi(library+Marshal.ReadInt32(library,names+4*i));
                if (!name.StartsWith("NtGdiDdDDI",StringComparison.Ordinal) && name != "NtUserPeekMessage") continue;
                int code = Marshal.ReadInt32(library,functions+4*(ushort)Marshal.ReadInt16(library,order+2*i));
                // mov r10,rcx; mov eax,number
                if (Marshal.ReadInt32(library,code) == unchecked((int)0xB8D18B4C)) calls[Marshal.ReadInt32(library,code+4)] = name;
            }
            return calls;
        }

        public void Dispose()
        {
            _closed = true;
            _looks.Join();
            CloseHandle(_main);
            CloseHandle(_timer);
        }
    }
}
#endif
