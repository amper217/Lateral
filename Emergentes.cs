// Los paneles que salen de la barra (el menú del clic derecho, la carpeta, el portapapeles, el reproductor) se cierran
// con un clic en cualquier lugar de la pantalla. El Popup de WPF solo se entera de los clics en las ventanas de Lateral,
// y la barra no toma el foco (NOACTIVATE): sin esto, un clic en otra app o en el escritorio dejaba el menú abierto.
// Mientras haya alguno abierto se escucha el mouse de todo Windows (WH_MOUSE_LL, sin tragarse ningún clic);
// al cerrarse el último se deja de escuchar.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;

static class Emergentes
{
    delegate IntPtr ProcMouse(int codigo, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int tipo, ProcMouse f, IntPtr mod, uint hilo);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int codigo, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string nombre);
    [StructLayout(LayoutKind.Sequential)] struct PUNTO { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PUNTO p);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PUNTO p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint cual);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    static readonly List<Popup> abiertos = new List<Popup>();
    static IntPtr gancho;
    static ProcMouse proc;   // se guarda: si el recolector se lo lleva, Windows llamaría a la nada
    static readonly uint miPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    public static bool SinGancho;   // las pruebas: deciden con ClicEn, sin escuchar el mouse de verdad
    public static bool Escuchando { get { return gancho != IntPtr.Zero; } }

    // Llamar antes de abrirlo.
    public static void CerrarAlClicFuera(Popup pop)
    {
        pop.Opened += (s, e) => { if (!abiertos.Contains(pop)) abiertos.Add(pop); Escuchar(); };
        pop.Closed += (s, e) => { abiertos.Remove(pop); if (abiertos.Count == 0) Dejar(); };
        if (pop.IsOpen && !abiertos.Contains(pop)) { abiertos.Add(pop); Escuchar(); }
    }

    static void Escuchar()
    {
        if (gancho != IntPtr.Zero || SinGancho) return;
        if (proc == null) proc = AlMouse;
        gancho = SetWindowsHookEx(14 /* WH_MOUSE_LL */, proc, GetModuleHandle(null), 0);
        if (gancho == IntPtr.Zero) Barra.Log("emergentes: no se pudo escuchar el mouse (" + Marshal.GetLastWin32Error() + ")");
    }

    static void Dejar()
    {
        if (gancho == IntPtr.Zero) return;
        UnhookWindowsHookEx(gancho);
        gancho = IntPtr.Zero;
    }

    // Aquí solo se mira dónde cayó y se encarga el cierre: Windows le da poco tiempo a esta función.
    static IntPtr AlMouse(int codigo, IntPtr w, IntPtr l)
    {
        if (codigo >= 0)
        {
            int m = w.ToInt32();
            if (m == 0x0201 || m == 0x0204 || m == 0x0207 || m == 0x020B)   // botón izquierdo, derecho, de en medio o lateral: al bajar
            {
                try
                {
                    PUNTO p;
                    if (GetCursorPos(out p)) ClicEn(GetAncestor(WindowFromPoint(p), 2 /* GA_ROOT */));
                }
                catch { }
            }
        }
        return CallNextHookEx(gancho, codigo, w, l);
    }

    // Un clic cayó en esta ventana. En una de Lateral no se hace nada (ahí WPF ya cierra lo que toca, y un panel
    // encima de otro no cierra al de abajo). En otra app, el escritorio o la barra de tareas: se cierran todos,
    // menos el que pidió quedarse (la carpeta mientras sale el menú de Windows o se arrastra un archivo).
    public static void ClicEn(IntPtr raiz)
    {
        if (abiertos.Count == 0) return;
        uint pid = 0;
        if (raiz != IntPtr.Zero) GetWindowThreadProcessId(raiz, out pid);
        if (pid == miPid) return;
        var cerrar = new List<Popup>();
        foreach (var pop in abiertos) if (!pop.StaysOpen) cerrar.Add(pop);
        if (cerrar.Count == 0) return;
        Dispatcher.CurrentDispatcher.BeginInvoke((Action)(() => { foreach (var pop in cerrar) pop.IsOpen = false; }));
    }
}
