using System.Runtime.InteropServices;

namespace VexoraExplorer.Services;

/// <summary>
/// Fängt Windows+E systemweit ab und öffnet stattdessen Vexora Explorer mit „Dieser PC“.
/// Nötig, weil neuere Windows-11-Builds (ab 26H2 / Build 26300) Windows+E direkt an den
/// Windows Explorer schicken und den opennewwindow-Registry-Eintrag dabei übergehen.
/// Der Hook läuft auf dem Thread, der ihn installiert (UI-Thread mit Nachrichtenschleife).
/// </summary>
public sealed class WinEHotkey : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const int VK_E = 0x45;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;

    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    private readonly HookProc _proc;
    private readonly Action _onWinE;
    private readonly object _claimGate = new();
    private IntPtr _hook;
    private FileStream? _claimStream;
    private bool _swallowWinKeyUp;
    private long _lastTriggerTicks;

    public WinEHotkey(Action onWinE)
    {
        _onWinE = onWinE;
        _proc = HookCallback;
    }

    public bool IsActive => _hook != IntPtr.Zero;
    public int LastError { get; private set; }

    public bool Start()
    {
        if (_hook != IntPtr.Zero) return true;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
        {
            LastError = Marshal.GetLastWin32Error();
            return false;
        }
        return true;
    }

    private static bool IsWinKeyDown()
        => (GetAsyncKeyState(VK_LWIN) & 0x8000) != 0 || (GetAsyncKeyState(VK_RWIN) & 0x8000) != 0;

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
            var message = wParam.ToInt32();
            var isDown = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
            var isUp = message == WM_KEYUP || message == WM_SYSKEYUP;

            if (isDown && info.VkCode == VK_E && IsWinKeyDown())
            {
                _swallowWinKeyUp = true;
                var now = Environment.TickCount64;
                if (now - Interlocked.Read(ref _lastTriggerTicks) > 600 && TryClaimLaunch())
                {
                    Interlocked.Exchange(ref _lastTriggerTicks, now);
                    _onWinE();
                }
                return (IntPtr)1;
            }

            if (isUp && (info.VkCode == VK_LWIN || info.VkCode == VK_RWIN) && _swallowWinKeyUp)
            {
                // Das Loslassen der Windows-Taste ebenfalls schlucken, damit das Startmenü nicht aufgeht.
                _swallowWinKeyUp = false;
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    /// <summary>
    /// Verhindert, dass mehrere laufende Vexora-Instanzen (Fenster + Hintergrundstart) gleichzeitig
    /// ein Fenster öffnen: Nur der erste Aufruf innerhalb von ca. 0,9 Sekunden gewinnt.
    /// </summary>
    private bool TryClaimLaunch()
    {
        lock (_claimGate)
        {
            if (_claimStream is not null) return false;
            try
            {
                var path = Path.Combine(Path.GetTempPath(), "VexoraExplorer-win-e.lock");
                var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
                _claimStream = stream;
                _ = Task.Run(async () =>
                {
                    try { await Task.Delay(900).ConfigureAwait(false); } catch (Exception) { }
                    try { stream.Dispose(); } catch (Exception) { }
                    lock (_claimGate)
                    {
                        if (ReferenceEquals(_claimStream, stream)) _claimStream = null;
                    }
                });
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                return false;
            }
        }
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
        lock (_claimGate)
        {
            try { _claimStream?.Dispose(); } catch (Exception) { }
            _claimStream = null;
        }
    }
}
