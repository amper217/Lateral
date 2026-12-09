// El ícono de Lateral en la bandeja de Windows (junto al reloj).
// Clic: abre Ajustes. Clic derecho: el menú de Lateral (Ajustes, mostrar u ocultar, Cenit, buscar actualización,
// reiniciar y cerrar). Cerrar devuelve la barra de tareas de Windows como estaba, igual que salir desde la barra.
// Usa Shell_NotifyIcon directo (sin Windows Forms) y una ventana escondida que recibe sus clics. Si el Explorador
// se reinicia, Windows avisa con "TaskbarCreated" y el ícono se vuelve a poner.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Interop;

static class IconoBandeja
{
    const int MensajeIcono = 0x8000 + 0x4C;   // WM_APP + algo: los clics del ícono llegan con este mensaje
    const int NIM_ADD = 0, NIM_DELETE = 2, NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4;
    const int WM_LBUTTONUP = 0x0202, WM_RBUTTONUP = 0x0205;

    static HwndSource ventana;
    static IntPtr icono;
    static bool puesto;
    static int mensajeBarraCreada;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID, uFlags, uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int accion, ref NOTIFYICONDATA datos);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string archivo, int indice, IntPtr[] grandes, IntPtr[] chicos, uint cuantos);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string nombre);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    static bool enUso;   // solo la Lateral de verdad (no las pruebas ni las vistas) pone el ícono

    public static bool Puesto { get { return puesto; } }

    // Al arrancar Lateral (Main).
    public static void Iniciar(bool mostrar)
    {
        enUso = true;
        Aplicar(mostrar);
    }

    // Lo pone o lo quita según el ajuste (barra 1). Se puede llamar las veces que sea.
    public static void Aplicar(bool mostrar)
    {
        if (!enUso) return;
        if (mostrar) Poner(); else Quitar();
    }

    static void Poner()
    {
        if (puesto) return;
        try
        {
            if (ventana == null)
            {
                // Ventana de nivel superior pero nunca visible (sin WS_VISIBLE): así sí le llega "TaskbarCreated".
                var p = new HwndSourceParameters("LateralBandeja") { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000) /* WS_POPUP */, ExtendedWindowStyle = 0x80 /* WS_EX_TOOLWINDOW */ };
                ventana = new HwndSource(p);
                ventana.AddHook(Mensajes);
                mensajeBarraCreada = RegisterWindowMessage("TaskbarCreated");
            }
            if (icono == IntPtr.Zero)
            {
                var chicos = new IntPtr[1];
                if (ExtractIconEx(Assembly.GetEntryAssembly().Location, 0, null, chicos, 1) > 0) icono = chicos[0];
            }
            var d = Datos();
            d.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
            d.uCallbackMessage = MensajeIcono;
            d.hIcon = icono;
            d.szTip = "Lateral " + Actualizador.Actual.ToString(3);
            puesto = Shell_NotifyIcon(NIM_ADD, ref d);
            if (!puesto) Barra.Log("bandeja: Windows no aceptó el ícono");
        }
        catch (Exception ex) { Barra.Log("error: bandeja: " + ex.Message); }
    }

    public static void Quitar()
    {
        if (!puesto || ventana == null) return;
        var d = Datos();
        Shell_NotifyIcon(NIM_DELETE, ref d);
        puesto = false;
    }

    // Al salir de Lateral: quita el ícono (si no, queda uno fantasma hasta que el mouse pasa encima).
    public static void Terminar()
    {
        Quitar();
        if (icono != IntPtr.Zero) { DestroyIcon(icono); icono = IntPtr.Zero; }
        if (ventana != null) { ventana.Dispose(); ventana = null; }
    }

    static NOTIFYICONDATA Datos()
    {
        var d = new NOTIFYICONDATA { hWnd = ventana.Handle, uID = 1, szTip = "", szInfo = "", szInfoTitle = "" };
        d.cbSize = Marshal.SizeOf(d);
        return d;
    }

    static IntPtr Mensajes(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool manejado)
    {
        if (msg == MensajeIcono)
        {
            int ev = (int)(l.ToInt64() & 0xFFFF);
            var b = Barra.Principal;
            if (b != null && ev == WM_LBUTTONUP) b.AbrirAjustes();
            else if (b != null && ev == WM_RBUTTONUP) Menu(b);
            manejado = true;
            return IntPtr.Zero;
        }
        if (msg == mensajeBarraCreada && mensajeBarraCreada != 0)
        {
            // El Explorador se reinició y borró los íconos: se vuelve a poner.
            bool estaba = puesto;
            puesto = false;
            if (estaba) Poner();
        }
        return IntPtr.Zero;
    }

    static void Menu(Barra b)
    {
        var c = b.Cfg;
        var ops = new List<KeyValuePair<string, Action>>();
        ops.Add(Op(T.X("Ajustes", "Settings"), b.AbrirAjustes));
        ops.Add(Op(T.X("Mostrar u ocultar las barras", "Show or hide the bars"), Barra.AlternarTodas));
        ops.Add(Op(c.Superior ? T.X("Ocultar Cenit", "Hide Cenit") : T.X("Mostrar Cenit", "Show Cenit"), () =>
        {
            c.Superior = !c.Superior;
            b.CambiarAjustes();
            if (Barra.Ajustes != null) Barra.Ajustes.Rehacer();
        }));
        ops.Add(Op(null, null));
        ops.Add(Op(T.X("Buscar actualización", "Check for updates"), () =>
        {
            // El resultado se ve en Ajustes → General, junto al botón del mismo nombre.
            b.AbrirAjustes();
            if (Barra.Ajustes != null) { Barra.Ajustes.IrA("general"); Barra.Ajustes.MostrarActualizacion("buscando"); }
            b.BuscarActualizacionAhora();
        }));
        ops.Add(Op(T.X("Reiniciar Lateral", "Restart Lateral"), () => { Barra.Reabrir = true; Barra.Salir(); }));
        ops.Add(Op(c.OcultarTareas ? T.X("Cerrar Lateral (vuelve la barra de tareas)", "Quit Lateral (brings back the taskbar)") : T.X("Cerrar Lateral", "Quit Lateral"), Barra.Salir));
        b.Menu(ops);
    }

    static KeyValuePair<string, Action> Op(string t, Action a) { return new KeyValuePair<string, Action>(t, a); }
}
