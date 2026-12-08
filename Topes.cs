// Topes: lo más que Lateral puede gastar de la PC, pase lo que pase.
//   En reposo (nadie la toca): modo eficiencia de Windows y un máximo de memoria física.
//   En uso (ratón, teclado, un menú, un arrastre, una imagen guardándose): todo vuelve a lo normal al instante.
//   Siempre: un tope duro de procesador, como red de seguridad.
//   Un vigilante reinicia Lateral si en reposo se queda minutos gastando procesador (algo se quedó girando)
//   o con demasiada memoria (una fuga).
// Los números salen de la PC (Recomendado) o de lo que la persona ponga en Ajustes > General > Consumo.
// Lo que se midió y NO se hace, a propósito:
//   - Tope duro de procesador en reposo: cuando pega, Windows congela TODOS los hilos (pausas de hasta medio
//     segundo) y despertar llegó a tardar 1.8 s. Por eso en reposo el límite lo cuida el vigilante.
//   - Prioridad baja: los programas que Lateral abre la heredan (un juego abierto desde la barra iría lento).
//     El modo eficiencia no se hereda.
// Todo es opcional para Windows: lo que rechace se queda como estaba y Lateral sigue igual.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Input;
using System.Windows.Threading;

static class Topes
{
    // Los números de los topes. 0 en cualquiera = sin ese tope.
    public class Valores
    {
        public bool Eficiencia = true;   // modo eficiencia en reposo
        public int MemoriaMB;            // memoria física en reposo (lo que Windows le deja tener en RAM)
        public int Decimas;              // procesador como máximo, en décimas de núcleo (20 = dos núcleos): tope duro, siempre
        public int VigiaMB;              // memoria propia (privada): por encima, algo se está fugando
        public int VigiaPct;             // % de un núcleo en reposo: por encima, algo se quedó girando
        public double Nucleos { get { return Decimas / 10.0; } }
    }

    // Lo recomendado para una PC, por su memoria y sus núcleos lógicos.
    //   Procesador: dos núcleos, o tres cuartos de la PC si tiene menos (en medios núcleos).
    //   Memoria: en una PC chica una fuga hace daño antes, así que el vigilante salta antes.
    public static Valores Recomendado(long ramMB, int procesadores)
    {
        var v = new Valores { Decimas = (int)Math.Max(5, Math.Floor(Red(procesadores) * 2) * 5), VigiaPct = 50 };
        if (ramMB <= 4608) { v.MemoriaMB = 100; v.VigiaMB = 150; }
        else if (ramMB <= 8704) { v.MemoriaMB = 120; v.VigiaMB = 200; }
        else { v.MemoriaMB = 120; v.VigiaMB = 250; }
        return v;
    }

    // Los que valen: los de la persona («A mano» en Ajustes) o los recomendados para esta PC.
    public static Valores De(Config c, long ramMB, int procesadores)
    {
        var r = Recomendado(ramMB, procesadores);
        if (c == null || !c.TopesAMano) return r;
        return new Valores
        {
            Eficiencia = c.TopeEficiencia,
            MemoriaMB = c.TopeMemoria < 0 ? r.MemoriaMB : c.TopeMemoria,
            Decimas = c.TopeProcesador < 0 ? r.Decimas : c.TopeProcesador,
            VigiaMB = c.VigiaMemoria < 0 ? r.VigiaMB : c.VigiaMemoria,
            VigiaPct = c.VigiaProcesador < 0 ? r.VigiaPct : c.VigiaProcesador
        };
    }

    public const double NucleosDeRed = 2;                // la red recomendada (o 3/4 de la PC si tiene menos)
    public const int EsperaInicial = 30000;              // el arranque no se frena
    public const int EsperaReposo = 5000;                // sin tocarla este rato = reposo
    public const int MinutosDeFuga = 5, MinutosGirando = 3;

    public static bool Puestos { get; private set; }
    public static bool EnReposo { get; private set; }
    public static bool Reiniciar;                        // el vigilante pidió reiniciar
    public static bool Reiniciada;                       // esta Lateral nació de un reinicio del vigilante
    public static string Aceptados { get; private set; } // qué topes aceptó Windows (para el registro y las pruebas)
    public static Valores Ahora { get { return ahora ?? (ahora = Recomendado(RamDeLaPC(), Environment.ProcessorCount)); } }
    static Valores ahora;
    static bool arrancado;                               // ya pasó la espera inicial

    static Dispatcher disp;
    static DispatcherTimer tReposo, tVigia;
    static IntPtr trabajo;
    static bool hayCpu, hayEco, hayMemoria, despertoEnElMinuto, avisado;
    static IntPtr minDeAntes, maxDeAntes;
    static uint banderasDeAntes;
    static int ultima, noAntesDe, ocupados, memSeguidas, cpuSeguidas;
    static long cpuAntes;
    static readonly Stopwatch viva = Stopwatch.StartNew(), minuto = new Stopwatch();

    // ---------------------------------------------------------------- cuentas (con pruebas)
    // Los núcleos de la red de seguridad: dos, o tres cuartos de la PC si tiene menos.
    public static double Red(int procesadores) { return Math.Min(NucleosDeRed, Math.Max(1, procesadores) * 0.75); }

    // CpuRate de Windows: centésimas de % de TODOS los procesadores.
    public static int Tasa(double nucleos, int procesadores)
    {
        if (procesadores < 1) procesadores = 1;
        return Math.Max(1, Math.Min(10000, (int)Math.Round(nucleos * 10000 / procesadores)));
    }

    // El vigilante: varios minutos seguidos por encima, en reposo, y sin reiniciar en bucle
    // (media hora viva como poco; seis horas si ya venía de un reinicio).
    public static bool TocaReiniciar(int seguidos, int necesarios, double minutosViva, bool enReposo, bool reiniciada)
    {
        return seguidos >= necesarios && enReposo && minutosViva >= (reiniciada ? 360 : 30);
    }

    // ---------------------------------------------------------------- poner y quitar
    // Al terminar la espera inicial: se ponen con los ajustes de la barra principal.
    public static void Arrancar()
    {
        arrancado = true;
        var p = Barra.Principal;
        if (p != null) Aplicar(p.Cfg);
    }

    // Al arrancar y cada vez que cambian en Ajustes: se ponen, se quitan o cambian de número, en el momento.
    public static void Aplicar(Config c)
    {
        if (!arrancado || c == null) return;
        if (!c.ConTopes) { Terminar(); return; }
        ahora = De(c, RamDeLaPC(), Environment.ProcessorCount);
        if (!Puestos) { Empezar(); return; }
        hayEco = true;                     // por si antes estaba apagado: que Windows vuelva a decir si lo acepta
        if (hayCpu) PonerRed();
        Poner(EnReposo);
        Anotar(false);     // sin escribir en el registro: un deslizador cambia muchas veces seguidas
    }

    public static void Empezar()
    {
        if (Puestos) return;
        Puestos = true;
        disp = Dispatcher.CurrentDispatcher;
        try { hayCpu = CrearTrabajo() && PonerRed(); } catch { hayCpu = false; }
        try { hayMemoria = GetProcessWorkingSetSizeEx(GetCurrentProcess(), out minDeAntes, out maxDeAntes, out banderasDeAntes); } catch { hayMemoria = false; }
        hayEco = true;
        InputManager.Current.PreProcessInput += AlEntrar;
        tReposo = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        tReposo.Tick += (s, e) => RevisarReposo();
        tVigia = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        tVigia.Tick += (s, e) => Vigilar();
        cpuAntes = Win.CpuDelProceso(); minuto.Restart();
        tVigia.Start();
        ultima = Environment.TickCount;
        Poner(true);
        Poner(false);          // una vuelta completa: así se sabe ya qué aceptó Windows
        tReposo.Start();
        Anotar(true);
    }

    static void Anotar(bool enElRegistro)
    {
        var v = Ahora;
        Aceptados = "procesador " + SiNo(hayCpu) + ", eficiencia " + SiNo(hayEco) + ", memoria " + SiNo(hayMemoria);
        if (enElRegistro) Barra.Log("topes: " + Aceptados + " (" + (v.Decimas > 0 ? v.Nucleos + " núcleos" : "sin tope de procesador") + ", " + (v.Eficiencia ? "con" : "sin") + " eficiencia, "
            + (v.MemoriaMB > 0 ? v.MemoriaMB + " MB en reposo" : "sin tope de memoria") + "; vigilante: " + (v.VigiaMB > 0 ? v.VigiaMB + " MB" : "sin memoria")
            + ", " + (v.VigiaPct > 0 ? v.VigiaPct + " % de un núcleo" : "sin procesador") + ")");
    }

    static string SiNo(bool b) { return b ? "sí" : "no"; }

    // Al salir todo queda como Windows lo dio.
    public static void Terminar()
    {
        if (!Puestos) return;
        Puestos = false;
        try { InputManager.Current.PreProcessInput -= AlEntrar; } catch { }
        if (tReposo != null) tReposo.Stop();
        if (tVigia != null) tVigia.Stop();
        Poner(false);
        if (hayEco) { var p = new Potencia { Version = 1 }; try { SetProcessInformation(GetCurrentProcess(), 4, ref p, Marshal.SizeOf(typeof(Potencia))); } catch { } }
        if (hayCpu) { var c = new CpuDelTrabajo(); try { SetInformationJobObject(trabajo, 15, ref c, Marshal.SizeOf(typeof(CpuDelTrabajo))); } catch { } }
    }

    // ---------------------------------------------------------------- en uso / en reposo
    static void AlEntrar(object s, PreProcessInputEventArgs e) { Despertar(); }

    // Alguien la está usando: todo a lo normal, ya. Barato si ya estaba despierta.
    public static void Despertar() { Despertar(0); }

    // 'ms': además, no volver al reposo antes de ese rato (trabajo de Windows dentro de Lateral que no pasa por WPF:
    // pegar o borrar archivos desde el menú del Explorador, por ejemplo).
    public static void Despertar(int ms)
    {
        if (!Puestos) return;
        if (disp != null && !disp.CheckAccess()) { disp.BeginInvoke((Action)(() => Despertar(ms))); return; }
        ultima = Environment.TickCount;
        if (ms > 0 && unchecked(ultima + ms - noAntesDe) > 0) noAntesDe = ultima + ms;
        if (!EnReposo) return;
        Poner(false);
        tReposo.Start();
    }

    // Un trabajo en segundo plano (guardar una imagen copiada, un arrastre hacia afuera) cuenta como uso mientras dura.
    public static void Ocupar() { Interlocked.Increment(ref ocupados); Despertar(); }
    public static void Soltar() { Interlocked.Decrement(ref ocupados); }

    static void RevisarReposo()
    {
        if (EnReposo) { tReposo.Stop(); return; }
        int ahora = Environment.TickCount;
        if (unchecked(ahora - ultima) < EsperaReposo || unchecked(ahora - noAntesDe) < 0) return;
        if (Thread.VolatileRead(ref ocupados) > 0 || Barra.AlgunaOcupada() || HayVentanaAjena()) return;
        Poner(true);
        tReposo.Stop();
        if (!avisado) { avisado = true; Barra.Log("topes: primer reposo a los " + (int)viva.Elapsed.TotalSeconds + " s"); }
    }

    public static void Poner(bool reposo)
    {
        EnReposo = reposo;
        if (!reposo) despertoEnElMinuto = true;
        IntPtr yo = GetCurrentProcess();
        // Modo eficiencia (EcoQoS, Windows 10 1709 en adelante): núcleos eficientes y menos frecuencia. En uso, velocidad plena.
        if (hayEco)
        {
            try
            {
                // Sin el modo eficiencia (apagado en Ajustes) se deja como Windows lo decida.
                var p = new Potencia { Version = 1, Control = Ahora.Eficiencia ? 1u : 0u, Estado = reposo && Ahora.Eficiencia ? 1u : 0u };
                if (!SetProcessInformation(yo, 4, ref p, Marshal.SizeOf(typeof(Potencia)))) hayEco = false;
            }
            catch { hayEco = false; }
        }
        // Memoria física: tope duro solo en reposo; en uso, como Windows la tenía (un tope duro en uso haría paginar).
        if (hayMemoria)
        {
            try
            {
                bool ok = reposo && Ahora.MemoriaMB > 0
                    ? SetProcessWorkingSetSizeEx(yo, (IntPtr)(1L << 20), (IntPtr)((long)Ahora.MemoriaMB << 20), 4 | 2)   // tope duro arriba, sin mínimo duro
                    : SetProcessWorkingSetSizeEx(yo, minDeAntes, maxDeAntes, ((banderasDeAntes & 1) != 0 ? 1u : 2u) | 8u);
                if (!ok) hayMemoria = false;
            }
            catch { hayMemoria = false; }
        }
    }

    static readonly uint miPid = (uint)Process.GetCurrentProcess().Id;

    // Una ventana de Windows que vive dentro de Lateral (copiando archivos, Propiedades, un aviso): mientras esté, no hay reposo.
    public static bool HayVentanaAjena()
    {
        bool hay = false;
        uint yo = miPid;
        var clase = new StringBuilder(64);
        try
        {
            EnumWindows((h, l) =>
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid != yo || !IsWindowVisible(h)) return true;
                clase.Length = 0;
                GetClassName(h, clase, 64);
                if (clase.ToString().StartsWith("HwndWrapper[", StringComparison.Ordinal)) return true;   // las de WPF son las barras y sus paneles
                hay = true;
                return false;
            }, IntPtr.Zero);
        }
        catch { }
        return hay;
    }

    // ---------------------------------------------------------------- el trabajo (Job Object) con la red de seguridad
    static bool CrearTrabajo()
    {
        if (trabajo != IntPtr.Zero) return true;   // de un proceso no se sale de su trabajo: se vuelve a usar el mismo
        trabajo = CreateJobObject(IntPtr.Zero, null);
        if (trabajo == IntPtr.Zero) return false;
        // Lo que Lateral abra (programas, juegos) NO queda dentro: sale solo del trabajo.
        var lim = new LimitesExtendidos();
        lim.Basicos.Banderas = 0x1000;   // JOB_OBJECT_LIMIT_SILENT_BREAKAWAY_OK
        bool ok = SetInformationJobObject(trabajo, 9, ref lim, Marshal.SizeOf(typeof(LimitesExtendidos)))
            && AssignProcessToJobObject(trabajo, GetCurrentProcess());
        if (!ok) { CloseHandle(trabajo); trabajo = IntPtr.Zero; }
        return ok;
    }

    // El tope duro de procesador del trabajo, con el número de ahora (o ninguno).
    static bool PonerRed()
    {
        if (trabajo == IntPtr.Zero) return false;
        int tasa = Ahora.Decimas > 0 ? Tasa(Ahora.Nucleos, Environment.ProcessorCount) : 10000;
        var c = tasa >= 10000 ? new CpuDelTrabajo() : new CpuDelTrabajo { Banderas = 5, Tasa = (uint)tasa };   // 5 = activo + tope duro
        return SetInformationJobObject(trabajo, 15, ref c, Marshal.SizeOf(typeof(CpuDelTrabajo)));
    }

    // La memoria física de la PC, en MB.
    public static long RamDeLaPC()
    {
        try
        {
            var m = new MemoriaDeLaPC();
            return GlobalMemoryStatusEx(m) ? (long)(m.TotalFisica >> 20) : 0;
        }
        catch { return 0; }
    }

    // ¿Ese proceso quedó dentro del trabajo de Lateral? (para las pruebas: lo que se abre no debe quedar)
    public static bool EstaDentro(IntPtr proceso)
    {
        bool si;
        return trabajo != IntPtr.Zero && IsProcessInJob(proceso, trabajo, out si) && si;
    }

    // El modo eficiencia de un proceso: 1 puesto, 0 no, -1 si Windows no lo dice.
    public static int Eficiencia(IntPtr proceso)
    {
        try
        {
            var p = new Potencia { Version = 1 };
            return GetProcessInformation(proceso, 4, ref p, Marshal.SizeOf(typeof(Potencia))) ? ((p.Estado & 1) != 0 ? 1 : 0) : -1;
        }
        catch { return -1; }
    }

    // ---------------------------------------------------------------- el vigilante
    public static long MemoriaPropia()
    {
        try
        {
            var m = new Contadores { Tam = (uint)Marshal.SizeOf(typeof(Contadores)) };
            return GetProcessMemoryInfo(GetCurrentProcess(), ref m, m.Tam) ? (long)m.Privada.ToUInt64() : 0;
        }
        catch { return 0; }
    }

    static void Vigilar()
    {
        long mem = MemoriaPropia();
        long cpu = Win.CpuDelProceso();
        double seg = Math.Max(1, minuto.Elapsed.TotalSeconds);
        double nucleos = (cpu - cpuAntes) / 1e7 / seg;
        cpuAntes = cpu; minuto.Restart();
        // El minuto cuenta si fue entero de reposo y sin el borde animado (eso sí gasta, y está bien).
        bool quieto = EnReposo && !despertoEnElMinuto && !Barra.AlgunaAnimando();
        despertoEnElMinuto = false;
        var v = Ahora;
        memSeguidas = v.VigiaMB > 0 && mem > ((long)v.VigiaMB << 20) ? memSeguidas + 1 : 0;
        cpuSeguidas = v.VigiaPct > 0 && quieto && nucleos > v.VigiaPct / 100.0 ? cpuSeguidas + 1 : 0;
        double min = viva.Elapsed.TotalMinutes;
        string motivo = null;
        if (TocaReiniciar(memSeguidas, MinutosDeFuga, min, EnReposo, Reiniciada)) motivo = (mem >> 20) + " MB de memoria durante " + memSeguidas + " minutos";
        else if (TocaReiniciar(cpuSeguidas, MinutosGirando, min, EnReposo, Reiniciada)) motivo = nucleos.ToString("0.00") + " núcleos en reposo durante " + cpuSeguidas + " minutos";
        if (motivo == null || Barra.Ajustes != null || Barra.AlgunaEnPantallaCompleta()) return;
        Barra.Log("topes: " + motivo + ": Lateral se reinicia");
        Reiniciar = true;
        Barra.Salir();
    }

    // ---------------------------------------------------------------- Windows
    [StructLayout(LayoutKind.Sequential)] struct CpuDelTrabajo { public uint Banderas, Tasa; }
    [StructLayout(LayoutKind.Sequential)]
    class MemoriaDeLaPC
    {
        public uint Tam = 64, Carga;
        public ulong TotalFisica, LibreFisica, TotalPagina, LibrePagina, TotalVirtual, LibreVirtual, LibreExtendida;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MemoriaDeLaPC m);
    [StructLayout(LayoutKind.Sequential)] struct Potencia { public uint Version, Control, Estado; }
    [StructLayout(LayoutKind.Sequential)]
    struct LimitesBasicos
    {
        public long TiempoPorProceso, TiempoPorTrabajo;
        public uint Banderas;
        public UIntPtr MemoriaMin, MemoriaMax;
        public uint Procesos;
        public UIntPtr Afinidad;
        public uint Prioridad, Clase;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct LimitesExtendidos
    {
        public LimitesBasicos Basicos;
        public ulong Io1, Io2, Io3, Io4, Io5, Io6;
        public UIntPtr MemoriaPorProceso, MemoriaDelTrabajo, PicoPorProceso, PicoDelTrabajo;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Contadores
    {
        public uint Tam, Fallos;
        public UIntPtr PicoFisica, Fisica, PicoPaginada, Paginada, PicoNoPaginada, NoPaginada, Archivo, PicoArchivo, Privada;
    }

    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr seguridad, string nombre);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr trabajo, IntPtr proceso);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr trabajo, int clase, ref LimitesExtendidos info, int tam);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr trabajo, int clase, ref CpuDelTrabajo info, int tam);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr proceso, int clase, ref Potencia info, int tam);
    [DllImport("kernel32.dll")] static extern bool GetProcessInformation(IntPtr proceso, int clase, ref Potencia info, int tam);
    [DllImport("kernel32.dll")] static extern bool GetProcessWorkingSetSizeEx(IntPtr proceso, out IntPtr min, out IntPtr max, out uint banderas);
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSizeEx(IntPtr proceso, IntPtr min, IntPtr max, uint banderas);
    [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr proceso, ref Contadores c, uint tam);
    [DllImport("kernel32.dll")] static extern bool IsProcessInJob(IntPtr proceso, IntPtr trabajo, out bool si);
    delegate bool AlEnumerar(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(AlEnumerar f, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
}

partial class Barra
{
    // Hay algo a medias que no pasa por el ratón de WPF (un menú de Windows, un arrastre, el muelle moviéndose, Ajustes a la vista).
    public static bool AlgunaOcupada()
    {
        if (AjustesALaVista) return true;
        foreach (var x in Todas) if (x.menuAbierto || x.arrastrando || x.efectoActivo) return true;
        return false;
    }

    // El borde de colores moviéndose: gasta procesador a propósito.
    public static bool AlgunaAnimando()
    {
        foreach (var x in Todas) if (x.tRgb.IsEnabled) return true;
        return false;
    }

    public static bool AlgunaEnPantallaCompleta()
    {
        foreach (var x in Todas) if (x.pantallaCompleta) return true;
        return false;
    }
}
