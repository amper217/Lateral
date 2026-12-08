// Lateral: lo que está gastando la PC, para la barra superior. CPU, RAM, GPU, VRAM, la velocidad de la red
// y el espacio libre del disco de Windows. Todo con lo que Windows ya mide (lo mismo que el Administrador de
// tareas), sin permisos de administrador y sin tocar los juegos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

static class Recursos
{
    public class Lectura
    {
        public double Cpu = -1, Gpu = -1, Bajada = -1, Subida = -1;
        public ulong RamUsada, RamTotal, VramUsada, VramTotal, DiscoLibre, DiscoTotal;
        public string Disco = "C:";
    }

    static readonly object candado = new object();

    // Lee solo lo que se pidió. La CPU, la GPU y la red se miden por diferencia con la lectura anterior:
    // la primera vez dan -1.
    public static Lectura Leer(bool cpu, bool ram, bool gpu, bool vram, bool red, bool disco)
    {
        var l = new Lectura();
        lock (candado)
        {
            if (cpu) l.Cpu = Cpu();
            if (ram) Ram(l);
            if (gpu || vram) Gpu(l, gpu, vram);
            else CerrarGpu();
            if (red) Red(l);
            if (disco) Disco(l);
        }
        return l;
    }

    // ---------------------------------------------------------------- CPU
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    static long cIdle, cKernel, cUser;

    static double Cpu()
    {
        long i, k, u;
        if (!GetSystemTimes(out i, out k, out u)) return -1;
        bool primera = cKernel == 0;
        long di = i - cIdle, total = (k - cKernel) + (u - cUser);   // el tiempo del kernel ya incluye el ocioso
        cIdle = i; cKernel = k; cUser = u;
        if (primera || total <= 0) return -1;
        return Math.Max(0, Math.Min(100, (total - di) * 100.0 / total));
    }

    // ---------------------------------------------------------------- RAM
    [StructLayout(LayoutKind.Sequential)]
    class MEMORIA { public uint dwLength = 64, dwMemoryLoad; public ulong total, libre, totalPag, librePag, totalVirt, libreVirt, libreExt; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMORIA m);

    static void Ram(Lectura l)
    {
        var m = new MEMORIA();
        if (!GlobalMemoryStatusEx(m)) return;
        l.RamTotal = m.total;
        l.RamUsada = m.total - m.libre;
    }

    // ---------------------------------------------------------------- GPU y VRAM (contadores de Windows)
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string fuente, IntPtr dato, out IntPtr consulta);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr consulta, string ruta, IntPtr dato, out IntPtr contador);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr consulta);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr contador, uint formato, ref uint bytes, out uint cuantos, IntPtr buf);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr consulta);
    const uint PDH_FMT_DOUBLE = 0x200, PDH_FMT_NOCAP100 = 0x8000;
    const int PDH_MORE_DATA = unchecked((int)0x800007D2);

    static IntPtr consulta, cMotor, cVram;
    static int lecturasGpu;
    static ulong vramTotal, ultimaVram;
    static double ultimaGpu = -1;
    static bool vramBuscada;

    // Se pone en true la primera vez que se cargan los contadores de la GPU (cargan unas DLL de Windows que
    // luego ya no hacen falta en memoria): la barra aprovecha para soltar esa memoria.
    public static bool GpuRecienCargada;
    static bool gpuCargadaAntes;

    static void CerrarGpu()
    {
        if (consulta != IntPtr.Zero) PdhCloseQuery(consulta);
        consulta = cMotor = cVram = IntPtr.Zero;
    }

    static void Gpu(Lectura l, bool gpu, bool vram)
    {
        // Rehace la consulta cada tanto (cada ~4 minutos) para que entren los procesos nuevos que usan la GPU.
        if (consulta != IntPtr.Zero && ++lecturasGpu % 240 == 0) CerrarGpu();
        if (consulta == IntPtr.Zero)
        {
            // Cargarlos es pesado (sobre todo la primera vez): con prioridad baja para no quitarle procesador a nadie.
            var hilo = System.Threading.Thread.CurrentThread;
            var antes = hilo.Priority;
            try
            {
                hilo.Priority = System.Threading.ThreadPriority.BelowNormal;
                if (PdhOpenQuery(null, IntPtr.Zero, out consulta) != 0) { consulta = IntPtr.Zero; return; }
                if (PdhAddEnglishCounter(consulta, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out cMotor) != 0) cMotor = IntPtr.Zero;
                if (PdhAddEnglishCounter(consulta, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out cVram) != 0) cVram = IntPtr.Zero;
                PdhCollectQueryData(consulta);
            }
            finally { hilo.Priority = antes; }
            if (!gpuCargadaAntes) { gpuCargadaAntes = true; GpuRecienCargada = true; }
            if (cVram != IntPtr.Zero) LeerVram(l);   // la memoria no necesita dos lecturas
            l.Gpu = ultimaGpu;
            return;
        }
        // Son ~800 contadores (uno por motor de cada proceso): se leen cada 2 segundos y en medio se repite el último.
        if (lecturasGpu % 2 == 1)
        {
            l.Gpu = gpu ? ultimaGpu : -1;
            if (vram) { l.VramUsada = ultimaVram; l.VramTotal = vramTotal; }
            return;
        }
        if (PdhCollectQueryData(consulta) != 0) return;
        if (gpu && cMotor != IntPtr.Zero)
        {
            // Como el Administrador de tareas: suma por tarjeta y por tipo de motor (3D, video, copia…) y toma el mayor.
            var suma = new Dictionary<string, double>();
            foreach (var v in Valores(cMotor))
            {
                string n = v.Key;
                int a = n.IndexOf("luid_", StringComparison.Ordinal), b = n.IndexOf("_phys", StringComparison.Ordinal), e = n.IndexOf("engtype_", StringComparison.Ordinal);
                string clave = (a >= 0 && b > a ? n.Substring(a, b - a) : "") + "|" + (e >= 0 ? n.Substring(e + 8) : n);
                double s; suma.TryGetValue(clave, out s);
                suma[clave] = s + v.Value;
            }
            l.Gpu = ultimaGpu = suma.Count == 0 ? 0 : Math.Max(0, Math.Min(100, suma.Values.Max()));
        }
        if (vram) LeerVram(l);
    }

    static void LeerVram(Lectura l)
    {
        if (cVram == IntPtr.Zero) return;
        var vs = Valores(cVram);
        if (vs.Count > 0) l.VramUsada = ultimaVram = (ulong)Math.Max(0, vs.Max(x => x.Value));
        if (!vramBuscada) { vramBuscada = true; vramTotal = VramDelRegistro(); }
        l.VramTotal = vramTotal;
    }

    static List<KeyValuePair<string, double>> Valores(IntPtr contador)
    {
        var r = new List<KeyValuePair<string, double>>();
        uint bytes = 0, cuantos;
        int hr = PdhGetFormattedCounterArray(contador, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref bytes, out cuantos, IntPtr.Zero);
        if (hr != PDH_MORE_DATA || bytes == 0) return r;
        IntPtr buf = Marshal.AllocHGlobal((int)bytes);
        try
        {
            if (PdhGetFormattedCounterArray(contador, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref bytes, out cuantos, buf) != 0) return r;
            // Cada elemento: puntero al nombre, y luego el valor (estado de 4 bytes, relleno, double) alineado a 8.
            for (int i = 0; i < cuantos; i++)
            {
                IntPtr el = new IntPtr(buf.ToInt64() + i * 24);
                int estado = Marshal.ReadInt32(el, 8);
                if (estado != 0 && estado != 1) continue;
                string nombre = Marshal.PtrToStringUni(Marshal.ReadIntPtr(el, 0)) ?? "";
                double v = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(el, 16));
                if (!double.IsNaN(v) && !double.IsInfinity(v)) r.Add(new KeyValuePair<string, double>(nombre, v));
            }
        }
        finally { Marshal.FreeHGlobal(buf); }
        return r;
    }

    // La memoria de video total la anota el controlador de la tarjeta en el registro.
    static ulong VramDelRegistro()
    {
        ulong mayor = 0;
        try
        {
            using (var cls = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
            {
                if (cls == null) return 0;
                foreach (var nom in cls.GetSubKeyNames())
                {
                    if (nom.Length != 4 || !nom.All(char.IsDigit)) continue;
                    try
                    {
                        using (var k = cls.OpenSubKey(nom))
                        {
                            if (k == null) continue;
                            ulong t = 0;
                            object q = k.GetValue("HardwareInformation.qwMemorySize");
                            if (q is long) t = (ulong)(long)q;
                            else
                            {
                                object m = k.GetValue("HardwareInformation.MemorySize");
                                if (m is int) t = (uint)(int)m;
                                else if (m is byte[] && ((byte[])m).Length >= 4) t = BitConverter.ToUInt32((byte[])m, 0);
                            }
                            if (t > mayor) mayor = t;
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }
        return mayor;
    }

    // ---------------------------------------------------------------- red
    static long rBajados = -1, rSubidos = -1;
    static readonly Stopwatch rReloj = new Stopwatch();
    static List<NetworkInterface> redes;
    static int lecturasRed;

    // La lista de adaptadores cuesta armarla: se guarda y se rehace cada minuto o cuando cambia la red.
    public static void OlvidarRedes() { lock (candado) redes = null; }

    static List<NetworkInterface> Redes()
    {
        if (redes != null && ++lecturasRed % 60 != 0) return redes;
        var r = new List<NetworkInterface>();
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up) continue;
            if (n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
            // Los adaptadores virtuales (WSL, Hyper-V, VirtualBox) repiten el mismo tráfico: no se cuentan.
            string d = (n.Description ?? "") + " " + (n.Name ?? "");
            if (d.IndexOf("Hyper-V", StringComparison.OrdinalIgnoreCase) >= 0 || d.IndexOf("vEthernet", StringComparison.OrdinalIgnoreCase) >= 0
                || d.IndexOf("VirtualBox", StringComparison.OrdinalIgnoreCase) >= 0 || d.IndexOf("VMware", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            r.Add(n);
        }
        bool cambio = redes == null || redes.Count != r.Count;
        redes = r;
        if (cambio) rBajados = -1;   // otro juego de adaptadores: la próxima diferencia no vale
        return r;
    }

    static void Red(Lectura l)
    {
        long baj = 0, sub = 0;
        try
        {
            foreach (var n in Redes())
            {
                var s = n.GetIPStatistics();
                baj += s.BytesReceived; sub += s.BytesSent;
            }
        }
        catch { redes = null; return; }
        double seg = rReloj.Elapsed.TotalSeconds;
        bool primera = rBajados < 0 || !rReloj.IsRunning;
        if (!primera && seg > 0.2)
        {
            l.Bajada = Math.Max(0, (baj - rBajados) / seg);
            l.Subida = Math.Max(0, (sub - rSubidos) / seg);
        }
        rBajados = baj; rSubidos = sub;
        rReloj.Restart();
    }

    // ---------------------------------------------------------------- disco
    // El espacio libre no cambia de un segundo a otro: se le pregunta al disco cada 30 s.
    static ulong dLibre, dTotal;
    static string dNombre;
    static readonly System.Diagnostics.Stopwatch dReloj = new System.Diagnostics.Stopwatch();
    static void Disco(Lectura l)
    {
        try
        {
            if (dNombre == null || dReloj.ElapsedMilliseconds > 30000)
            {
                string raiz = Path.GetPathRoot(Environment.SystemDirectory);
                var d = new DriveInfo(raiz);
                dLibre = (ulong)d.AvailableFreeSpace;
                dTotal = (ulong)d.TotalSize;
                dNombre = raiz.TrimEnd('\\');
                dReloj.Restart();
            }
            l.DiscoLibre = dLibre; l.DiscoTotal = dTotal; l.Disco = dNombre;
        }
        catch { }
    }

    // ---------------------------------------------------------------- cómo se escriben
    const double GB = 1024.0 * 1024 * 1024;

    public static string Porcentaje(double p) { return p < 0 ? "–" : Math.Round(p).ToString(CultureInfo.InvariantCulture) + "%"; }

    // "9.8/16 GB": lo usado con un decimal y el total redondeado.
    public static string Memoria(ulong usada, ulong total)
    {
        if (total == 0 && usada == 0) return "–";
        string u = (usada / GB).ToString("0.0", CultureInfo.InvariantCulture);
        return total == 0 ? u + " GB" : u + "/" + Math.Round(total / GB).ToString(CultureInfo.InvariantCulture) + " GB";
    }

    public static string Velocidad(double bytesPorSeg)
    {
        if (bytesPorSeg < 0) return "–";
        double kb = bytesPorSeg / 1024;
        if (kb < 1000) return Math.Round(kb).ToString(CultureInfo.InvariantCulture) + " KB/s";
        double mb = kb / 1024;
        return mb.ToString(mb < 100 ? "0.0" : "0", CultureInfo.InvariantCulture) + " MB/s";
    }

    public static string Libre(ulong bytes)
    {
        double g = bytes / GB;
        if (g >= 1000) return (g / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " TB";
        return Math.Round(g).ToString(CultureInfo.InvariantCulture) + " GB";
    }
}
