// Windows avisa cuando cambia el volumen o la salida de audio (se conecta un audífono, se elige otra bocina):
// así Cenit no tiene que preguntarlo cada segundo. Los avisos llegan en hilos de Windows: aquí solo se pasan al
// hilo de la interfaz, y varios seguidos cuentan como uno.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

static class AvisosDeAudio
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerador { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flujo, int estado, out IntPtr lista);
        [PreserveSig] int GetDefaultAudioEndpoint(int flujo, int papel, out IMMDevice disp);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice disp);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient c);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient c);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public int pid; }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int estado);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(int flujo, int papel, [MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PROPERTYKEY k);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr datos);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback n);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback n);
    }

    class Oyente : IMMNotificationClient, IAudioEndpointVolumeCallback
    {
        public int OnDeviceStateChanged(string id, int estado) { AvisarSalida(); return 0; }
        public int OnDeviceAdded(string id) { AvisarSalida(); return 0; }
        public int OnDeviceRemoved(string id) { AvisarSalida(); return 0; }
        public int OnDefaultDeviceChanged(int flujo, int papel, string id) { if (flujo == 0 /* eRender */) AvisarSalida(); return 0; }
        public int OnPropertyValueChanged(string id, PROPERTYKEY k) { return 0; }

        // AUDIO_VOLUME_NOTIFICATION_DATA: un GUID (16 bytes), si está silenciado (4) y el volumen de 0 a 1 (4).
        public int OnNotify(IntPtr datos)
        {
            try
            {
                if (datos == IntPtr.Zero) return 0;
                var crudo = new byte[4];
                Marshal.Copy(new IntPtr(datos.ToInt64() + 20), crudo, 0, 4);
                lock (candado) { ultimoMudo = Marshal.ReadInt32(datos, 16) != 0; ultimoNivel = BitConverter.ToSingle(crudo, 0); }
                if (Interlocked.Exchange(ref pendVolumen, 1) != 0) return 0;
                disp.BeginInvoke((Action)(() =>
                {
                    pendVolumen = 0;
                    float nivel; bool mudo;
                    lock (candado) { nivel = ultimoNivel; mudo = ultimoMudo; }
                    var c = Volumen;
                    if (c != null) c(nivel, mudo);
                }));
            }
            catch { }
            return 0;
        }
    }

    public static event Action<float, bool> Volumen;   // el volumen (0 a 1) y si está silenciado
    public static event Action Salida;                 // cambió la salida predeterminada o la lista de salidas

    static readonly object candado = new object();
    static IMMDeviceEnumerator enumerador;
    static IAudioEndpointVolume volumen;
    static Oyente oyente;
    static Dispatcher disp;
    static int pendVolumen, pendSalida;
    static float ultimoNivel;
    static bool ultimoMudo;

    public static bool Activos { get { return enumerador != null; } }

    // El enumerador de audio de Windows es uno solo por proceso, y .NET no deja tenerlo tomado dos veces con dos
    // clases distintas. Por eso Volumen y Salidas lo piden aquí: mientras los avisos lo tienen tomado usan ese mismo
    // (y no lo sueltan); si no, se crea uno y "soltar" dice que hay que liberarlo al terminar.
    public static object TomarEnumerador(out bool soltar)
    {
        if (enumerador != null) { soltar = false; return enumerador; }
        soltar = true;
        return new Enumerador();
    }

    // Se llama en el hilo de la interfaz. Devuelve false si Windows no dejó registrar los avisos.
    public static bool Empezar()
    {
        if (enumerador != null) return true;
        try
        {
            disp = Dispatcher.CurrentDispatcher;
            if (oyente == null) oyente = new Oyente();
            var e = (IMMDeviceEnumerator)new Enumerador();
            int hr = e.RegisterEndpointNotificationCallback(oyente);
            if (hr != 0) { Marshal.ReleaseComObject(e); Barra.Log("avisos de audio: no se pudieron registrar (" + hr.ToString("X") + ")"); return false; }
            enumerador = e;
            SeguirVolumen();
            return true;
        }
        catch (Exception ex) { Barra.Log("avisos de audio: no disponibles (" + ex.Message + ")"); enumerador = null; return false; }
    }

    public static void Terminar()
    {
        SoltarVolumen();
        if (enumerador == null) return;
        try { enumerador.UnregisterEndpointNotificationCallback(oyente); Marshal.ReleaseComObject(enumerador); } catch { }
        enumerador = null;
    }

    // Se engancha al volumen de la salida predeterminada de ahora (hay que repetirlo cuando cambia la salida).
    static void SeguirVolumen()
    {
        SoltarVolumen();
        if (enumerador == null) return;
        try
        {
            IMMDevice d;
            if (enumerador.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out d) != 0 || d == null) return;
            try
            {
                var iid = typeof(IAudioEndpointVolume).GUID;
                object o;
                if (d.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out o) != 0) return;
                var v = o as IAudioEndpointVolume;
                if (v == null) return;
                if (v.RegisterControlChangeNotify(oyente) == 0) volumen = v;
                else Marshal.ReleaseComObject(v);
            }
            finally { Marshal.ReleaseComObject(d); }
        }
        catch (Exception ex) { Barra.Log("avisos de audio: no se pudo seguir el volumen (" + ex.Message + ")"); }
    }

    static void SoltarVolumen()
    {
        if (volumen == null) return;
        try { volumen.UnregisterControlChangeNotify(oyente); Marshal.ReleaseComObject(volumen); } catch { }
        volumen = null;
    }

    // Conectar un audífono manda varios avisos seguidos: se espera un momento y se atienden como uno.
    static void AvisarSalida()
    {
        try
        {
            if (Interlocked.Exchange(ref pendSalida, 1) != 0) return;
            disp.BeginInvoke((Action)(() => Barra.Despues(350, () =>
            {
                pendSalida = 0;
                if (enumerador == null) return;
                SeguirVolumen();
                var c = Salida;
                if (c != null) c();
            })));
        }
        catch { }
    }
}
