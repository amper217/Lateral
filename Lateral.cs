// Lateral: barra lateral de apps para Windows (C# 5 + WPF, sin instalar nada más).
// Se pega al borde de un monitor, se esconde a una franja de 9 px y se abre al pasar el mouse.
// Las apps se agregan soltándolas encima y se reordenan arrastrando. Clic derecho para todo lo demás.
//   Lateral.exe                      la barra (si ya corre, abre sus Ajustes)
//   Lateral.exe --vista <carpeta>    dibuja cada estilo, forma y lado en PNG, sin abrir ventanas
//   Lateral.exe --prueba-datos <c>   pruebas de guardar, leer, importar y actualizar (código 1 si algo falla)
//   Lateral.exe --prueba-iconos <c>  saca íconos de un .exe, un .lnk, un .url y una carpeta
//   Lateral.exe --prueba-cpu <c>     mide la CPU escondida y abierta, fuera de la pantalla
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Trazo = System.Windows.Shapes.Path;
using Rectangle = System.Windows.Shapes.Rectangle;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Lateral")]
[assembly: AssemblyProduct("Lateral")]
[assembly: AssemblyDescription("Barra lateral de apps para Windows")]
[assembly: AssemblyCopyright("© 2026 amper217. Freeware, all rights reserved.")]
[assembly: AssemblyVersion("1.5.6.0")]
[assembly: AssemblyFileVersion("1.5.6.0")]

partial class Barra : Window
{
    public static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory;
    public static EventWaitHandle SenalAjustes, SenalCerrar;

    [STAThread]
    static int Main(string[] args)
    {
        // Sin GPU: el driver de video cargaría cientos de MB para una barra de íconos.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        string a0 = args.Length > 0 ? args[0] : "", a1 = args.Length > 1 ? args[1] : null;
        if (a0 == "--hacer-icono") { Estilos.HacerIcono(a1 ?? Path.Combine(Dir, "lateral.ico")); return 0; }
        if (a0 == "--vista") return Pruebas.Vista(a1 ?? Path.Combine(Dir, "vista"));
        if (a0 == "--prueba-datos") return Pruebas.Datos(a1 ?? Path.Combine(Dir, "pruebas\\datos"));
        if (a0 == "--prueba-iconos") return Pruebas.Iconos(a1 ?? Path.Combine(Dir, "pruebas\\iconos"));
        if (a0 == "--prueba-cpu") return Pruebas.Cpu(a1 ?? Path.Combine(Dir, "pruebas\\cpu"));
        if (a0 == "--ventana-falsa") { VentanaFalsa.Sola(a1); return 0; }   // para las pruebas (una ventana de otro proceso)
        if (a0 == "--prueba-barra") return Pruebas.BarraViva(a1 ?? Path.Combine(Dir, "pruebas\\barra"));
        if (a0 == "--prueba-superior") return Pruebas.SuperiorReal(a1 ?? Path.Combine(Dir, "pruebas\\superior"));
        if (a0 == "--demo") return Pruebas.Demo(a1 ?? Path.Combine(Dir, "pruebas\\demo"), args.Length > 2 ? args[2] : "cristal", args.Length > 3 ? args[3] : "derecha", args.Length > 4 ? args[4] : "punta", args.Length > 5 ? args[5] : "");
        if (a0 == "--buscar-actualizacion")
        {
            string r;
            try { r = Actualizador.Buscar(false); } catch (Exception ex) { r = "error: " + ex.Message; }
            File.WriteAllText(Path.Combine(Dir, "prueba_actualizacion.txt"), r + "\r\n");
            return 0;
        }

        bool nuevo;
        var unico = new Mutex(true, "Local\\Lateral", out nuevo);
        // Abrir Lateral otra vez mientras ya corre = abrir sus Ajustes.
        SenalAjustes = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\LateralAjustes");
        // El instalador pide cerrarla con esta señal.
        SenalCerrar = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\LateralCerrar");
        if (!nuevo) { if (a0 != ConWindows.Argumento) SenalAjustes.Set(); return 0; }
        if (a0 == ConWindows.Argumento) ConWindows.EsperarEscritorio();   // la abrió la tarea al iniciar sesión

        var cfg = Config.Cargar(Dir);
        var apps = Lista.Cargar(Dir);
        T.Idioma = cfg.Idioma;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var errores = new Queue<DateTime>();
        app.DispatcherUnhandledException += (s, e) =>
        {
            Log("error: " + e.Exception.GetType().Name + ": " + e.Exception.Message + " @ " + e.Exception.StackTrace);
            e.Handled = true;
            errores.Enqueue(DateTime.Now);
            while (errores.Count > 0 && (DateTime.Now - errores.Peek()).TotalSeconds > 60) errores.Dequeue();
            if (errores.Count > 20) { Log("error: demasiados errores seguidos; se cierra"); app.Shutdown(); }
        };
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Log("error fatal: " + e.ExceptionObject);
        var b = new Barra(cfg, apps, false);
        b.Iniciar(false, a0 == "--ajustes", a0 == "--actualizada");
        b.Show();
        IconoBandeja.Iniciar(cfg.IconoBandeja);
        // Las otras barras (2 a 4), si existen: cada una con su ajustesN.txt, lateralN.txt e iconosN\.
        for (int n = 2; n <= MaxBarras; n++)
        {
            if (!File.Exists(Config.RutaDe(Dir, n)) && !File.Exists(Config.RutaDe(Dir, n) + ".bak")) continue;
            var c = Config.Cargar(Dir, n);
            if (!LadoLibre(c.Lado, null)) c.Lado = PrimerLadoLibre() ?? c.Lado;
            var otra = new Barra(c, Lista.Cargar(Dir, n), false);
            otra.Iniciar(false, false, false);
            otra.Show();
        }
        // Los topes de consumo (Topes.cs) se ponen medio minuto después: el arranque no se frena.
        Topes.Reiniciada = a0 == "--reiniciada";
        Despues(Topes.EsperaInicial, Topes.Arrancar);
        Despues(20000, () => System.Threading.ThreadPool.QueueUserWorkItem(_ => ConWindows.PasarATarea()));   // si aún arranca desde la carpeta Inicio
        app.Run();
        Topes.Terminar();
        if (Actualizador.Reiniciar || Topes.Reiniciar || Reabrir)
        {
            try { unico.ReleaseMutex(); unico.Dispose(); unico = null; } catch { }
            // La versión nueva siempre es Lateral.exe; el vigilante de los topes vuelve a abrir este mismo programa.
            string exe = Actualizador.Reiniciar ? Path.Combine(Dir, "Lateral.exe") : Assembly.GetEntryAssembly().Location;
            string arg = Actualizador.Reiniciar ? "--actualizada" : Topes.Reiniciar ? "--reiniciada" : "";
            try { Process.Start(new ProcessStartInfo(exe, arg) { WorkingDirectory = Dir }); }
            catch (Exception ex) { Log("error: no pude volver a abrir Lateral: " + ex.Message); }
        }
        GC.KeepAlive(unico);
        return 0;
    }

    // log.txt nunca pasa de ~64 KB.
    static int lineasLog;
    public static void Log(string texto)
    {
        try
        {
            if (++lineasLog > 2000) return;
            var ruta = System.IO.Path.Combine(Dir, "log.txt");
            var fi = new FileInfo(ruta);
            if (fi.Exists && fi.Length > 64 * 1024)
            {
                var l = File.ReadAllLines(ruta);
                var mitad = new string[l.Length / 2];
                Array.Copy(l, l.Length - mitad.Length, mitad, 0, mitad.Length);
                File.WriteAllLines(ruta, mitad, System.Text.Encoding.UTF8);
            }
            File.AppendAllText(ruta, DateTime.Now.ToString("s") + " " + texto + "\r\n");
        }
        catch { }
    }

    // ================================================================ varias barras (una por orilla, máximo 4)
    public const int MaxBarras = 4;
    public static readonly string[] Lados = { "derecha", "izquierda", "abajo", "arriba" };   // en este orden se ocupan
    public static readonly List<Barra> Todas = new List<Barra>();
    public static VentanaAjustes Ajustes;   // una sola ventana de Ajustes para todas
    static bool saliendo;

    public static Barra Principal { get { foreach (var x in Todas) if (x.Cfg.Numero == 1) return x; return Todas.Count > 0 ? Todas[0] : null; } }

    public static bool LadoLibre(string lado, Barra salvo)
    {
        foreach (var x in Todas) if (x != salvo && x.Cfg.Lado == lado) return false;
        return true;
    }

    public static string PrimerLadoLibre()
    {
        foreach (var l in Lados) if (LadoLibre(l, null)) return l;
        return null;
    }

    // Una barra nueva en la primera orilla libre, con el estilo de "modelo" y sin apps.
    public static Barra Nueva(Barra modelo)
    {
        if (Todas.Count >= MaxBarras) return null;
        string lado = PrimerLadoLibre();
        int n = 2;
        while (n <= MaxBarras && Todas.Exists(x => x.Cfg.Numero == n)) n++;
        if (lado == null || n > MaxBarras) return null;
        string dir = modelo != null ? modelo.Apps.Dir : Dir;
        var c = modelo != null ? modelo.Cfg.Copia(n) : new Config(dir, n);
        c.Lado = lado; c.Altura = "centro"; c.Monitor = modelo != null ? modelo.Cfg.Monitor : "principal";
        try { c.Guardar(); } catch (Exception ex) { Log("error: no pude guardar la barra nueva: " + ex.Message); }
        var lista = new Lista(dir, n);
        foreach (var f in new[] { lista.Ruta, lista.Ruta + ".bak" }) try { if (File.Exists(f)) File.Delete(f); } catch { }
        var b = new Barra(c, lista, false);
        b.Iniciar(modelo != null && modelo.FueraDePantalla, false, false);   // en las pruebas, también fuera de la pantalla
        b.Show();
        Log("barra nueva " + n + " (" + lado + ")");
        return b;
    }

    // Quita una barra que no sea la 1, con sus apps, ajustes e íconos.
    public void QuitarBarra()
    {
        if (Cfg.Numero == 1) return;
        int n = Cfg.Numero;
        tGuardar.Stop();
        Close();
        foreach (var f in new[] { Cfg.Ruta, Cfg.Ruta + ".bak", Apps.Ruta, Apps.Ruta + ".bak" }) try { if (File.Exists(f)) File.Delete(f); } catch { }
        try { if (Directory.Exists(Apps.CarpetaIconos)) Directory.Delete(Apps.CarpetaIconos, true); } catch { }
        Log("barra " + n + " quitada");
    }

    // Salir de Lateral: cierra todas las barras.
    public static bool Reabrir;   // "Reiniciar Lateral" del ícono de la bandeja: al cerrar se vuelve a abrir
    public static void Salir()
    {
        if (saliendo) return;
        saliendo = true;
        IconoBandeja.Terminar();
        if (Ajustes != null) Ajustes.Close();
        foreach (var x in Todas.ToArray()) x.Close();
        Portapapeles.AlSalir();
        if (Application.Current != null) Application.Current.Shutdown();
    }

    // ================================================================ estado
    public Config Cfg;
    public Lista Apps;
    readonly bool vista;                    // solo para dibujar en PNG (--vista): sin eventos ni ventana real
    public const double Asoma = 9;          // px que se ven cuando está escondida
    public const double Hueco = 4;          // espacio para el brillo del borde, dentro de la caja
    public const double MargenFuera = 18;   // espacio transparente hacia la pantalla (y arriba y abajo), sin zoom
    public const double ZoomMax = 1.8;      // efecto muelle: el ícono bajo el mouse crece a 1.8x y sus vecinos a la mitad (1.4x)
    public const double MargenBorde = 5;    // espacio entre la caja y el borde del monitor
    static readonly Brush Casi = Congelado(new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)));   // invisible pero recibe el mouse

    readonly Canvas raiz = new Canvas { ClipToBounds = true };
    // Todo se arma como barra vertical dentro de "giro"; arriba y abajo se gira 90° (y los íconos se giran de vuelta).
    readonly Canvas giro = new Canvas();
    readonly Rectangle pegado = new Rectangle { Fill = Casi };   // la orilla pegada al borde del monitor
    public Grid Caja;
    Canvas decor, capa;
    FrameworkElement sticker;               // la criatura que se asoma (Materiales.cs), o null
    StackPanel panel;
    TranslateTransform desliza;             // el desplazamiento cuando no caben todas las apps (rueda del mouse)
    double desborde;                        // cuánto no cabe (0 = caben todas)
    Border marca;
    readonly TranslateTransform mover = new TranslateTransform();
    public readonly TranslateTransform Flujo = new TranslateTransform();
    public Paleta Pal;
    double cajaW, cajaH;
    bool abierta = true, franja, pantallaCompleta, menuAbierto, arrastrando;
    IntPtr hwnd, monitorH;
    double escala = 1;
    public bool FueraDePantalla;            // --prueba-cpu: la dibuja fuera de la vista
    readonly List<KeyValuePair<Image, Func<ImageSource>>> imagenes = new List<KeyValuePair<Image, Func<ImageSource>>>();
    DispatcherTimer tPapelera, tTareas;
    System.ComponentModel.PropertyChangedEventHandler alCambiarSistema;
    readonly DispatcherTimer tEsconder = new DispatcherTimer(), tMostrar = new DispatcherTimer(), tRgb = new DispatcherTimer(),
        tMouse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }, tGuardar = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) },
        tRevisar = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };

    static T Congelado<T>(T f) where T : Freezable { f.Freeze(); return f; }

    // Margen transparente alrededor de la caja: con zoom, lo bastante ancho para que el ícono crecido quepa al sobresalir.
    // Es transparente del todo (alfa 0), así que los clics pasan a lo que hay detrás.
    public bool Horizontal { get { return Cfg.Lado == "arriba" || Cfg.Lado == "abajo"; } }
    // En la barra vertical que se arma, ¿la orilla pegada al monitor queda a la izquierda? (izquierda, y abajo ya girada)
    public bool OrillaIzq { get { return Cfg.Lado == "izquierda" || Cfg.Lado == "abajo"; } }

    public double Fuera
    {
        get
        {
            double f = Cfg.Zoom ? Math.Max(MargenFuera, Math.Ceiling((ZoomMax - 1) * (Cfg.Tamano + 32)) + 6) : MargenFuera;
            // Con sticker, la ventana crece lo que la criatura sale de la barra (puede quedar encima de otras ventanas).
            if (Stickers.Activo(Cfg)) f = Math.Max(f, Stickers.Espacio(Cfg));
            return f;
        }
    }

    public Barra(Config cfg, Lista apps, bool vista)
    {
        Cfg = cfg; Apps = apps; this.vista = vista;
        Title = "Lateral";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Manual;
        raiz.Children.Add(giro);
        Content = raiz;
        try { escala = GetDpiForSystem() / 96.0; } catch { }
        Construir();
    }

    // Lo que solo hace la barra de verdad: eventos de Windows, timers y la posición.
    public void Iniciar(bool prueba, bool abrirAjustes, bool actualizada)
    {
        Left = -10000; Top = 0; Width = 10; Height = 10;
        bool principal = Cfg.Numero == 1;
        Todas.Add(this);
        tEsconder.Tick += (s, e) => { tEsconder.Stop(); if (!IsMouseOver && !MouseEnSelector) Esconder(true); };
        tMostrar.Tick += (s, e) => { tMostrar.Stop(); if (IsMouseOver) Mostrar(true); };
        tRgb.Tick += (s, e) => { Flujo.Y = (Flujo.Y + tRgb.Interval.TotalSeconds / Cfg.Velocidad * 0.5) % 0.5; };
        tMouse.Tick += (s, e) => { if (!abierta && MonitorDelMouse() != monitorH) Aplicar(); };
        tGuardar.Tick += (s, e) => { tGuardar.Stop(); GuardarAjustes(); };
        tRevisar.Tick += (s, e) => RevisarActualizacion(false);
        // La papelera cambia de dibujo cuando se llena o se vacía.
        // Solo con la barra a la vista (preguntarlo cuesta unos 11 ms de procesador); al abrirse se revisa enseguida.
        tPapelera = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        tPapelera.Tick += (s, e) => { if (papeleraImg != null && !FueraDePantalla && abierta && !franja && !pantallaCompleta) RevisarPapelera(); };
        tPapelera.Start();

        MouseEnter += (s, e) =>
        {
            tEsconder.Stop();
            if (abierta && !franja) return;
            if (Cfg.RetrasoMostrar <= 0) Mostrar(true);
            else { tMostrar.Interval = TimeSpan.FromMilliseconds(Cfg.RetrasoMostrar); tMostrar.Start(); }
        };
        MouseLeave += (s, e) => { tMostrar.Stop(); PedirEsconder(); };
        MouseRightButtonUp += (s, e) => { if (!e.Handled) { e.Handled = true; MenuGeneral(); } };
        AllowDrop = true;
        // Un arrastre desde otro programa no pasa por el ratón de WPF: hay que despertar a mano.
        DragEnter += (s, e) => { Topes.Despertar(); if (e.Data.GetDataPresent(DataFormats.FileDrop)) { tEsconder.Stop(); tMostrar.Stop(); QuitarEfecto(); Mostrar(true); } };
        DragOver += (s, e) =>
        {
            Topes.Despertar();
            bool ok = e.Data.GetDataPresent(DataFormats.FileDrop);
            // Sobre el centro de una app no se ancla: se espera a que salga su ventana para soltarlo allá.
            bool sobreApp = ok && ArrastreSobre(el => e.GetPosition(el), e.GetPosition(panel).Y);
            e.Effects = !ok || sobreApp ? DragDropEffects.None : (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : DragDropEffects.Copy;
            e.Handled = true;
            tEsconder.Stop();
        };
        DragLeave += (s, e) => { Resorte(null); if (marca != null) marca.Visibility = Visibility.Collapsed; PedirEsconder(); };
        Drop += (s, e) => { Resorte(null); Topes.Despertar(10000); Soltar(e); };
        tResorte.Tick += (s, e) => SaltarResorte();

        if (prueba) FueraDePantalla = true;
        SourceInitialized += (s, e) =>
        {
            hwnd = new WindowInteropHelper(this).Handle;
            SinFoco();
            var src = HwndSource.FromHwnd(hwnd);
            escala = src.CompositionTarget.TransformToDevice.M11;
            if (prueba) return;
            src.AddHook(Mensajes);
            RegistrarAppBar();
            RegistrarAtajo();
            SeguirAbiertas();
            if (principal)
            {
                // La barra de tareas de Windows: si se eligió esconderla, se vuelve a esconder si el Explorador la muestra.
                if (Cfg.OcultarTareas) BarraDeTareas.Esconder();
                tTareas = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                tTareas.Tick += (o, a) => { if (Cfg.OcultarTareas && !saliendoSesion) BarraDeTareas.Esconder(); };
                tTareas.IsEnabled = Cfg.OcultarTareas;   // sin esconderla, nada que vigilar
                SystemEvents.SessionEnding += (o, a) => saliendoSesion = true;
            }
            if (Win.gancho == IntPtr.Zero)
            {
                // Un solo gancho para todas las barras.
                Win.ganchoProc = (h, ev, w, o, c, hilo, t) =>
                {
                    foreach (var x in Todas.ToArray()) x.AlCambiarVentana();
                    if (BarraSuperior.Actual != null) BarraSuperior.Actual.AlCambiarVentana();
                };
                Win.gancho = Win.SetWinEventHook(3 /* EVENT_SYSTEM_FOREGROUND */, 3, IntPtr.Zero, Win.ganchoProc, 0, 0, 0x2 /* SKIPOWNPROCESS */);
            }
        };
        Loaded += (s, e) =>
        {
            bool empezarEscondida = Cfg.Esconder && Apps.Items.Count > 0 && !abrirAjustes;
            if (empezarEscondida) { abierta = false; franja = true; SoltarIconos(); }
            Aplicar();
            Log(string.Format("abierta {0} (barra {5}, {1} apps, estilo {2}, {3}, escala {4})", Actualizador.Actual.ToString(3), Apps.Items.Count, Cfg.Estilo, Cfg.Lado, escala, Cfg.Numero));
            if (prueba) return;
            if (principal) BarraSuperior.Sincronizar(this);
            RevisarPantalla();
            if (abrirAjustes) AbrirAjustes();
            Despues(3000, Adelgazar);
            if (!principal) return;
            Despues(60000, () => RevisarActualizacion(false));
            tRevisar.Start();
            if (actualizada) Log("actualización: ya corre la " + Actualizador.Actual.ToString(3));
        };
        if (!prueba)
        {
            alCambiarSistema = (s, e) => { if (e.PropertyName == "WorkArea") PedirAplicar(); };
            SystemParameters.StaticPropertyChanged += alCambiarSistema;
            SystemEvents.DisplaySettingsChanged += AlCambiarPantallas;
            if (principal && SenalAjustes != null)
            {
                ThreadPool.RegisterWaitForSingleObject(SenalAjustes, (o, t) => Dispatcher.BeginInvoke((Action)AbrirAjustes), null, -1, false);
                ThreadPool.RegisterWaitForSingleObject(SenalCerrar, (o, t) => Dispatcher.BeginInvoke((Action)Salir), null, -1, false);
            }
        }
        Closed += (s, e) =>
        {
            if (tGuardar.IsEnabled) GuardarAjustes();
            QuitarEfecto();
            CerrarCarpeta();
            SeguirVidrio(false);
            QuitarVidrio();
            Todas.Remove(this);
            // Una barra quitada no sigue trabajando escondida: sus relojes se paran (si no, la retienen en memoria).
            foreach (var t in new[] { tRgb, tPapelera, tMouse, tEsconder, tMostrar, tResorte, tRevisar, tTareas }) if (t != null) t.Stop();
            if (alCambiarSistema != null) SystemParameters.StaticPropertyChanged -= alCambiarSistema;
            if (Ajustes != null && Todas.Count == 0) Ajustes.Close();
            if (prueba) return;
            DejarAbiertas();
            QuitarAtajo();
            if (Cfg.Numero == 1 && !saliendoSesion) BarraDeTareas.Devolver();
            if (Cfg.Numero == 1 && BarraSuperior.Actual != null) BarraSuperior.Actual.Close();
            QuitarAppBar();
            if (Todas.Count == 0 && Win.gancho != IntPtr.Zero) { Win.UnhookWinEvent(Win.gancho); Win.gancho = IntPtr.Zero; }
            SystemEvents.DisplaySettingsChanged -= AlCambiarPantallas;
            // La barra 1 se cerró (Salir, el instalador o una actualización): se va todo Lateral.
            if (principal) Salir();
        };
    }

    void AlCambiarPantallas(object s, EventArgs e) { PedirAplicar(); }

    // Un cambio de pantalla llega por tres lados a la vez (resolución, área de trabajo, barras de Windows): se rehace una vez.
    bool aplicarPedido;
    void PedirAplicar()
    {
        if (aplicarPedido) return;
        aplicarPedido = true;
        Dispatcher.BeginInvoke((Action)(() => { aplicarPedido = false; Aplicar(); }));
    }

    public static void Despues(int ms, Action a)
    {
        var tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        tm.Tick += (s, e) => { tm.Stop(); a(); };
        tm.Start();
    }

    // Libera lo que WPF ya no usa y devuelve a Windows las páginas inactivas.
    public static void Adelgazar()
    {
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        try { Win.EmptyWorkingSet((IntPtr)(-1)); } catch { }   // -1: este mismo proceso, sin abrir otro identificador
    }

    // Al esconderse no se adelgaza enseguida: si vuelves a abrirla en un rato, tendría que traer todo otra vez del disco.
    // Si sigue escondida 20 s, sí (y no más de una vez cada dos minutos).
    static DateTime ultimoAdelgazar;
    void AdelgazarSiSigue()
    {
        Despues(20000, () =>
        {
            if (abierta || !franja || (DateTime.UtcNow - ultimoAdelgazar).TotalMinutes < 2) return;
            ultimoAdelgazar = DateTime.UtcNow;
            Adelgazar();
        });
    }

    // ================================================================ construir
    // Se rehace entera con cada cambio de ajustes o de apps: son pocos elementos y así nunca queda nada viejo.
    public void Construir()
    {
        T.Idioma = Principal != null ? Principal.Cfg.Idioma : Cfg.Idioma;   // el idioma es de todo Lateral (barra 1)
        Pal = Estilos.Hacer(Cfg, Flujo);
        bool izq = OrillaIzq;
        var mon = vista ? null : ElegirMonitor();
        double maxAlto = vista ? 4000 : Math.Max(120, (Horizontal ? mon.Trabajo.Width : mon.Trabajo.Height) - 2 * Fuera + 8);
        double cabe = maxAlto - 2 * (Hueco + 14);
        // Si no caben y así se eligió, los íconos se achican hasta caber (hasta 20 px); si no, se desplazan con la rueda.
        tam = Cfg.Tamano;
        var sueltasAhora = vista ? new List<Elemento>() : Sueltas();
        for (int vuelta = 0; ; vuelta++)
        {
            imagenes.Clear();
            puntos.Clear();
            papeleraImg = null;
            // Fondo casi invisible (alfa 1): así el mouse no "atraviesa" la barra entre un ícono y otro.
            panel = new StackPanel { Background = Casi };
            efectos.Clear(); mouseY = double.NaN; estiradoArriba = estiradoAbajo = 0;
            // Las apps abiertas sin fijar van al final o antes de los últimos grupos (Ajustes > Apps).
            int lugarSueltas = LugarSueltas();
            for (int i = 0; i <= Apps.Items.Count; i++)
            {
                if (i == lugarSueltas && sueltasAhora.Count > 0)
                {
                    panel.Children.Add(DivisionSueltas());
                    foreach (var e in sueltasAhora) panel.Children.Add(Boton(e));
                }
                if (i < Apps.Items.Count) panel.Children.Add(Apps.Items[i].Separador ? Separador(Apps.Items[i]) : Boton(Apps.Items[i]));
            }
            if (Apps.Items.Count == 0) panel.Children.Add(Vacio());
            if (vista || Cfg.Desborde != "achicar" || vuelta >= 5 || tam <= 20) break;
            panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double alto = panel.DesiredSize.Height;
            if (alto <= cabe) break;
            // Cada ícono crece igual que su tamaño: se le quita a cada uno lo que sobra repartido.
            int iconos = 0;
            foreach (var x in Apps.Items) if (!x.Separador) iconos++;
            iconos = Math.Max(1, iconos + sueltasAhora.Count);
            int nuevo = tam - (int)Math.Ceiling((alto - cabe) / iconos);
            tam = Math.Max(20, Math.Min(tam - 1, nuevo));
        }
        // Sin ScrollViewer: recorta todo lo que se sale y el ícono crecido no podría sobresalir. Si no caben todas,
        // se recorta solo de arriba y abajo y se desplaza con la rueda.
        desliza = new TranslateTransform();
        panel.RenderTransform = desliza;
        var marco = new Canvas { Margin = new Thickness(Hueco + 9, Hueco + 14, Hueco + 9, Hueco + 14) };
        marco.Children.Add(panel);
        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double pw = Math.Ceiling(panel.DesiredSize.Width), ph = Math.Ceiling(panel.DesiredSize.Height);
        marco.Width = pw;
        marco.Height = Math.Max(20, Math.Min(ph, maxAlto - 2 * (Hueco + 14)));
        desborde = Math.Max(0, ph - marco.Height);
        if (desborde > 0)
        {
            var clip = new RectangleGeometry(new Rect(-1000, 0, pw + 2000, marco.Height)); clip.Freeze();
            marco.Clip = clip;
        }
        marco.MouseWheel += (s, ev) =>
        {
            if (desborde <= 0) return;
            desliza.Y = Math.Max(-desborde, Math.Min(0, desliza.Y + ev.Delta / 3.0));
            mouseY = ev.GetPosition(panel).Y; ActivarEfecto();
            ev.Handled = true;
        };
        if (!vista)
        {
            panel.MouseMove += (s, ev) => { if (!Cfg.Zoom || arrastrando) return; mouseY = ev.GetPosition(panel).Y; ActivarEfecto(); };
            panel.MouseLeave += (s, ev) => { mouseY = double.NaN; ActivarEfecto(); };
        }
        decor = new Canvas { IsHitTestVisible = false };
        capa = new Canvas { IsHitTestVisible = false };
        marca = new Border { Height = 3, Background = Pal.Borde, Visibility = Visibility.Collapsed, CornerRadius = new CornerRadius(1.5) };
        capa.Children.Add(marca);
        Caja = new Grid { RenderTransform = mover };
        Caja.Children.Add(decor);
        Caja.Children.Add(marco);
        Caja.Children.Add(capa);
        var cfg = Cfg; var pal = Pal; var dec = decor;
        Caja.SizeChanged += (s, e) => Estilos.Dibujar(dec, e.NewSize.Width, e.NewSize.Height, cfg, pal, izq);
        giro.Children.Clear();
        giro.Children.Add(pegado);
        giro.Children.Add(Caja);
        Caja.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        cajaW = Math.Ceiling(Caja.DesiredSize.Width);
        cajaH = Math.Ceiling(Caja.DesiredSize.Height);
        Caja.Width = cajaW; Caja.Height = cajaH;
        sticker = Stickers.Hacer(Cfg, cajaW, cajaH, Hueco);
        if (sticker != null) Caja.Children.Add(sticker);
    }

    // Rehace la barra con los ajustes y apps actuales y la vuelve a colocar.
    public void Aplicar()
    {
        CerrarSelector();
        if (vista) return;
        Construir();
        if (franja) SoltarIconos();
        Colocar();
        Ritmo();
        tMouse.IsEnabled = Cfg.Monitor == "mouse" && !FueraDePantalla;
        if (!Cfg.Esconder && !abierta) Mostrar(false);
    }

    int Px(int t) { return (int)Math.Ceiling(t * escala * (Cfg.Zoom ? ZoomMax : 1)); }

    int tam;   // el tamaño de los íconos en esta vuelta (menos que Cfg.Tamano si se achicaron para caber)
    Image papeleraImg;
    bool papeleraLlena;

    FrameworkElement Boton(Elemento e)
    {
        int t = tam > 0 ? tam : Cfg.Tamano;
        var img = new Image { Width = t, Height = t, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        string ruta = Apps.RutaIcono(e);
        int px = Px(t);
        var pal = Pal;
        // Una carpeta con el ícono de Windows lleva el dibujo de Lateral; si le pusiste uno a mano, se queda el tuyo.
        bool carpetaPropia = EsCarpeta(e) && Iconos.Automatico(e.Ruta, e.Icono);
        Func<ImageSource> fuente = carpetaPropia ? (Func<ImageSource>)(() => Estilos.Carpeta(pal.Acento))
            : () => IconoGuardado(ruta, px) ?? Estilos.Letra(e.Nombre, pal);
        if (e.Ruta.StartsWith("lateral:") && !e.EsPapelera && Iconos.Automatico(e.Ruta, e.Icono))
            fuente = () => Especial.Dibujo(e.Ruta, pal.Acento);
        else if (carpetaPropia && EsPila(e))
            fuente = () => Especial.Pila(pal.Acento, IconosDePila(e, 48));   // lee la carpeta solo cuando se va a ver
        if (e.EsPapelera && Iconos.Automatico(e.Ruta, e.Icono))
        {
            if (!franja) papeleraLlena = Papelera.Llena();   // escondida se usa lo último sabido: al abrirse se revisa
            fuente = () => Estilos.Papelera(pal.Acento, papeleraLlena);
            if (!vista) papeleraImg = img;
        }
        // Escondida no se ven: se cargan al abrirse (RecargarIconos).
        if (!franja) img.Source = fuente();
        imagenes.Add(new KeyValuePair<Image, Func<ImageSource>>(img, fuente));
        if (e.Falta) img.Opacity = 0.35;
        var contenido = new StackPanel();
        if (Horizontal) contenido.LayoutTransform = new RotateTransform(90);   // derecho en la barra girada
        if (e.Admin)
        {
            // Las que se abren como administrador llevan un escudito.
            var conEscudo = new Grid();
            conEscudo.Children.Add(img);
            var escudo = new Border
            {
                Width = Math.Max(14, t * 0.38), Height = Math.Max(14, t * 0.38), CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xC2, 0x3D)),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -2, -2),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = "\uEA18", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = Math.Max(9, t * 0.24), Foreground = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            conEscudo.Children.Add(escudo);
            contenido.Children.Add(conEscudo);
        }
        else contenido.Children.Add(img);
        if (Cfg.Nombres == "siempre")
            contenido.Children.Add(new TextBlock
            {
                Text = e.Nombre, FontSize = 11, Foreground = Pal.Texto, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = t + 24,
                TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0)
            });
        FrameworkElement hijo = contenido;
        if (!vista && Ventanas.ExeDe(e) != null)
        {
            var conPunto = new Grid();
            conPunto.Children.Add(contenido);
            conPunto.Children.Add(Punto(e, t));
            hijo = conPunto;
        }
        double sep = Cfg.Separacion / 2.0;
        var b = new Border
        {
            Child = hijo, Padding = new Thickness(4), Margin = new Thickness(0, sep, 0, sep), Background = Casi, Cursor = Cursors.Hand,
            CornerRadius = new CornerRadius(Cfg.Forma == "redondeada" ? 10 : 0), Tag = e
        };
        var ef = NuevoEfecto(b, true);
        if (Cfg.Nombres == "pasar")
        {
            b.ToolTip = Estilos.Globo(e.Nombre + (e.Falta ? T.X(" (ya no está)", " (missing)") : ""), Pal, Cfg.Lado);
            ToolTipService.SetInitialShowDelay(b, Cfg.Zoom ? 260 : 150);   // con zoom, cuando el ícono ya creció
        }
        if (vista) return b;

        // Sin zoom se resalta el fondo; con zoom no (el efecto muelle ya marca cuál es).
        b.MouseEnter += (s, ev) => { if (!arrastrando && !Cfg.Zoom) b.Background = Pal.Resalte; };
        b.MouseLeave += (s, ev) => b.Background = Casi;
        SelectorEnIcono(b, e);
        if (e.Suelta != null)
        {
            // Una app abierta sin fijar: no se arrastra; clic trae su ventana, clic derecho para fijarla o cerrarla.
            b.MouseLeftButtonDown += (s, ev) => ev.Handled = true;
            b.MouseLeftButtonUp += (s, ev) => { ev.Handled = true; if (!b.IsMouseOver) return; AnimarAbrir(b, ef); Abrir(e, false); };
            b.MouseRightButtonUp += (s, ev) => { ev.Handled = true; MenuSuelta(e); };
            return b;
        }
        ArrastrarYClic(b, () =>
        {
            AnimarAbrir(b, ef);
            Abrir(e, false);
        }, () => { b.Background = Casi; QuitarEfecto(); });
        b.MouseRightButtonUp += (s, ev) => { ev.Handled = true; MenuApp(e); };
        return b;
    }

    FrameworkElement Separador(Elemento e)
    {
        var linea = new Border { Height = 2, Margin = new Thickness(8, 0, 8, 0), Background = Pal.Separador, Opacity = Pal.Brillo ? 0.55 : 1, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border { Height = 16, Background = Casi, Child = linea, Tag = e };
        NuevoEfecto(b, false);
        if (vista) return b;
        ArrastrarYClic(b, null, null);
        b.MouseRightButtonUp += (s, ev) => { ev.Handled = true; MenuSeparador(e); };
        return b;
    }

    // Primera vez (o sin apps): un recuadro para soltar apps y un botón para buscarlas.
    FrameworkElement Vacio()
    {
        double w = Math.Max(Cfg.Tamano + 34, 92);
        var sp = new StackPanel { Width = w };
        if (Horizontal) { sp.Width = 170; sp.LayoutTransform = new RotateTransform(90); }   // acostado en la barra girada
        var g = new Grid { Height = Horizontal ? 64 : 124 };
        g.Children.Add(new Rectangle { Stroke = Pal.Tenue, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 }, RadiusX = 8, RadiusY = 8 });
        var txt = new TextBlock { TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = Pal.Texto, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6) };
        txt.Inlines.Add(new System.Windows.Documents.Run("+\n") { FontSize = 26, Foreground = Pal.Tenue });
        txt.Inlines.Add(new System.Windows.Documents.Run(T.X("Suelta aquí tus apps", "Drop your apps here")));
        g.Children.Add(txt);
        sp.Children.Add(g);
        var boton = new Border
        {
            Margin = new Thickness(0, 10, 0, 2), Padding = new Thickness(6, 6, 6, 6), CornerRadius = new CornerRadius(6), Background = Pal.Resalte, Cursor = Cursors.Hand,
            Child = new TextBlock { Text = T.X("Agregar app", "Add app"), Foreground = Pal.Texto, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }
        };
        if (!vista)
        {
            boton.MouseLeftButtonUp += (s, e) => { e.Handled = true; AgregarApp(Apps.Items.Count); };
            boton.MouseRightButtonUp += (s, e) => e.Handled = false;
        }
        sp.Children.Add(boton);
        return sp;
    }

    // ================================================================ efecto muelle
    // El ícono bajo el mouse crece a ZoomMax y sobresale hacia la pantalla; los de junto crecen la mitad y los demás
    // se apartan para que nada se encime. Se calcula con la altura del mouse y se acerca suave paso a paso;
    // solo corre mientras se mueve algo (su reloj se detiene al llegar).
    // El reloj es propio y no el de cada cuadro del monitor: la barra se dibuja con el procesador, y así nunca pasa
    // de unos 60 pasos por segundo (en un monitor de 144 Hz costaría más del doble). Si aun así la PC no alcanza,
    // baja a 30. El avance se calcula con el tiempo que pasó: se mueve igual de rápido a cualquier ritmo.
    class Efecto { public FrameworkElement El; public ScaleTransform S; public TranslateTransform T; public bool Icono; }
    readonly List<Efecto> efectos = new List<Efecto>();
    double mouseY = double.NaN;
    bool efectoActivo;
    DispatcherTimer tEfecto;
    readonly Stopwatch relojEfecto = new Stopwatch();
    static bool muelleLento;                               // esta PC no da para 60 pasos por segundo: va a 30
    static readonly Stopwatch relojCarga = new Stopwatch();
    static long cpuCarga;
    static int avisosMuelle, vecesCargada;
    static readonly Stopwatch desdeInicio = Stopwatch.StartNew();
    double estiradoArriba, estiradoAbajo;   // cuánto se estiró el fondo para que quepan los íconos crecidos

    Efecto NuevoEfecto(FrameworkElement el, bool icono)
    {
        var ef = new Efecto { El = el, S = new ScaleTransform(1, 1), T = new TranslateTransform(), Icono = icono };
        var g = new TransformGroup();
        g.Children.Add(ef.S); g.Children.Add(ef.T);
        el.RenderTransform = g;
        // Crece desde la orilla pegada al borde del monitor, así sobresale hacia la pantalla.
        el.RenderTransformOrigin = new Point(OrillaIzq ? 0 : 1, 0.5);
        efectos.Add(ef);
        return ef;
    }

    void ActivarEfecto()
    {
        if (efectoActivo || vista) return;
        efectoActivo = true;
        if (tEfecto == null) { tEfecto = new DispatcherTimer(DispatcherPriority.Render); tEfecto.Tick += PasoEfecto; }
        tEfecto.Interval = IntervaloDeMuelle(muelleLento);
        relojEfecto.Restart();
        cpuCarga = Win.CpuDelProceso(); relojCarga.Restart();
        tEfecto.Start();
    }

    // El reloj de Windows va de 15.6 en 15.6 ms: 15 ms son 64 pasos por segundo y 31 ms son 32.
    public static TimeSpan IntervaloDeMuelle(bool lento) { return TimeSpan.FromMilliseconds(lento ? 31 : 15); }

    // Cuánto se acerca cada cosa a su destino en un paso: 0.3 si pasó un cuadro de 60 por segundo, y lo mismo que
    // varios pasos seguidos si pasó más tiempo.
    public static double AvanceDeMuelle(double ms) { return 1 - Math.Pow(0.7, Math.Max(4, Math.Min(100, ms)) / (1000.0 / 60)); }

    // ¿Va a 30? "carga" son los núcleos que Lateral ocupó mientras el muelle se movía. Pasa a 30 si a 60 ocupa más
    // de 0.6 y vuelve a 60 cuando a 30 ocupa menos de un tercio de núcleo.
    public static bool MuelleLento(bool lento, double carga) { return lento ? carga >= 0.33 : carga > 0.6; }

    void MedirCarga()
    {
        if (relojCarga.ElapsedMilliseconds < 700) return;
        long cpu = Win.CpuDelProceso();
        double carga = (cpu - cpuCarga) / 10000.0 / relojCarga.Elapsed.TotalMilliseconds;
        cpuCarga = cpu; relojCarga.Restart();
        bool lento = MuelleLento(muelleLento, carga);
        // Para bajar hace falta verlo dos veces seguidas y ya pasado el arranque (que también gasta procesador).
        if (lento && !muelleLento && (desdeInicio.ElapsedMilliseconds < 30000 || ++vecesCargada < 2)) return;
        if (!lento) vecesCargada = 0;
        if (lento == muelleLento) return;
        muelleLento = lento;
        tEfecto.Interval = IntervaloDeMuelle(lento);
        if (++avisosMuelle <= 6) Log(string.Format(lento ? "muelle: la PC no alcanza 60 pasos por segundo (Lateral ocupa {0:N2} de un núcleo): baja a 30" : "muelle: vuelve a 60 pasos por segundo ({0:N2} de un núcleo)", carga));
    }

    // Vuelve todo a su tamaño al instante (al arrastrar o esconderse).
    void QuitarEfecto()
    {
        mouseY = double.NaN;
        if (efectoActivo) { tEfecto.Stop(); efectoActivo = false; }
        foreach (var ef in efectos) { ef.S.ScaleX = ef.S.ScaleY = 1; ef.T.Y = 0; Panel.SetZIndex(ef.El, 0); }
        Estirar(0, 0);
    }

    // Como el muelle de Mac: mientras los íconos crecen, el fondo de la barra se alarga arriba y abajo para contenerlos.
    void Estirar(double arriba, double abajo)
    {
        if (decor == null || Caja == null) return;
        arriba = Math.Ceiling(arriba); abajo = Math.Ceiling(abajo);
        if (arriba == estiradoArriba && abajo == estiradoAbajo) return;
        estiradoArriba = arriba; estiradoAbajo = abajo;
        decor.Margin = new Thickness(0, -arriba, 0, -abajo);
        Estilos.Dibujar(decor, cajaW, cajaH + arriba + abajo, Cfg, Pal, OrillaIzq);
        if (sticker != null) sticker.RenderTransform = new TranslateTransform(0, -arriba);   // se va con la orilla
        if (Pal != null && Pal.Vidrio) { raiz.UpdateLayout(); ActualizarVidrio(); }
    }

    void PasoEfecto(object s, EventArgs e)
    {
        double ms = relojEfecto.Elapsed.TotalMilliseconds;
        relojEfecto.Restart();
        if (AplicarEfecto(SystemParameters.ClientAreaAnimation ? AvanceDeMuelle(ms) : 1)) { tEfecto.Stop(); efectoActivo = false; }
        else MedirCarga();
    }

    // Mueve cada escala y desplazamiento una fracción "paso" hacia su destino. Devuelve true si ya todo llegó.
    public bool AplicarEfecto(double paso)
    {
        int n = efectos.Count;
        if (n == 0) return true;
        var alto = new double[n]; var arriba = new double[n];
        double y = 0, ref1 = 0;
        for (int i = 0; i < n; i++)
        {
            var el = efectos[i].El;
            alto[i] = el.ActualHeight + el.Margin.Top + el.Margin.Bottom;
            arriba[i] = y; y += alto[i];
            if (efectos[i].Icono && ref1 == 0) ref1 = alto[i];
        }
        if (ref1 <= 0) ref1 = 1;
        var meta = new double[n]; var extra = new double[n];
        bool hay = Cfg.Zoom && !double.IsNaN(mouseY);
        for (int i = 0; i < n; i++)
        {
            meta[i] = 1;
            if (hay && efectos[i].Icono)
            {
                double d = Math.Abs(mouseY - (arriba[i] + alto[i] / 2)) / ref1;
                meta[i] = 1 + (ZoomMax - 1) * Math.Max(0, 1 - d / 2);   // 1.8 bajo el mouse, 1.4 a un ícono, 1 a dos
            }
            extra[i] = (meta[i] - 1) * alto[i];
        }
        // El punto bajo el mouse se queda quieto: lo de arriba sube y lo de abajo baja.
        double ajuste = 0;
        if (hay)
        {
            double antes = 0;
            for (int i = 0; i < n; i++)
            {
                if (mouseY < arriba[i] + alto[i] || i == n - 1)
                {
                    double u = Math.Max(0, Math.Min(1, (mouseY - arriba[i]) / Math.Max(1, alto[i])));
                    ajuste = -(antes + u * extra[i]);
                    break;
                }
                antes += extra[i];
            }
        }
        bool listo = true;
        double acum = 0;
        for (int i = 0; i < n; i++)
        {
            var ef = efectos[i];
            double ty = hay ? acum + extra[i] / 2 + ajuste : 0;
            acum += extra[i];
            double sx = ef.S.ScaleX + (meta[i] - ef.S.ScaleX) * paso;
            double tt = ef.T.Y + (ty - ef.T.Y) * paso;
            if (Math.Abs(meta[i] - sx) < 0.003) sx = meta[i]; else listo = false;
            if (Math.Abs(ty - tt) < 0.3) tt = ty; else listo = false;
            ef.S.ScaleX = ef.S.ScaleY = sx;
            ef.T.Y = tt;
            Panel.SetZIndex(ef.El, (int)Math.Round(sx * 100));
        }
        // Hasta dónde llegan ahora el primero y el último (con el desplazamiento de la rueda): eso se estira el fondo.
        if (desborde <= 0)
        {
            var a = efectos[0]; var z = efectos[n - 1];
            double top = arriba[0] + a.T.Y - (a.S.ScaleY - 1) * alto[0] / 2;
            double fondo = arriba[n - 1] + alto[n - 1] + z.T.Y + (z.S.ScaleY - 1) * alto[n - 1] / 2;
            Estirar(Math.Max(0, -top), Math.Max(0, fondo - y));
        }
        return listo;
    }

    // ================================================================ arrastrar para reordenar, clic para abrir
    // El elemento arrastrado nunca sale del panel (perdería el mouse): se mueven sus vecinos.
    void ArrastrarYClic(FrameworkElement el, Action clic, Action alEmpezar)
    {
        bool presionado = false;
        Point inicio = new Point();
        el.MouseLeftButtonDown += (s, e) => { presionado = true; inicio = e.GetPosition(panel); el.CaptureMouse(); e.Handled = true; };
        el.MouseMove += (s, e) =>
        {
            if (!presionado || e.LeftButton != MouseButtonState.Pressed) return;
            var p = e.GetPosition(panel);
            if (!arrastrando)
            {
                if (Math.Abs(p.Y - inicio.Y) < 6) return;
                arrastrando = true; el.Opacity = 0.55; CerrarSelector();
                if (alEmpezar != null) alEmpezar();
            }
            // Llevado hasta otra barra: esa se muestra y marca dónde caería; al soltar, pasa allá.
            var pt = PointToScreen(e.GetPosition(this));
            var otra = (el.Tag as Elemento) != null && ((Elemento)el.Tag).Suelta == null ? BarraEn(pt) : null;
            if (otra != destinoArrastre)
            {
                if (destinoArrastre != null) destinoArrastre.DejarIcono();
                destinoArrastre = otra;
                if (marca != null && otra != null) marca.Visibility = Visibility.Collapsed;
            }
            if (otra != null) { otra.RecibirIcono(pt); return; }
            Reordenar(el, p.Y);
        };
        MouseButtonEventHandler soltar = (s, e) =>
        {
            if (!presionado) return;
            presionado = false;
            bool eraArrastre = arrastrando;
            el.ReleaseMouseCapture();
            if (eraArrastre) { TerminarArrastre(el); return; }
            if (el.IsMouseOver && clic != null) clic();
        };
        el.MouseLeftButtonUp += soltar;
        el.LostMouseCapture += (s, e) => { if (arrastrando) { presionado = false; TerminarArrastre(el); } };
    }

    void TerminarArrastre(FrameworkElement el)
    {
        if (!arrastrando) return;
        arrastrando = false;
        el.Opacity = 1;
        var otra = destinoArrastre;
        destinoArrastre = null;
        if (otra != null)
        {
            otra.DejarIcono();
            var e = el.Tag as Elemento;
            Point pt;
            try { pt = PointToScreen(Mouse.GetPosition(this)); } catch { pt = new Point(double.NaN, double.NaN); }
            if (e != null && BarraEn(pt) == otra && PasarA(otra, e, pt))
            {
                GuardarApps();
                Aplicar();
                PedirEsconder();
                return;
            }
        }
        // Mientras se arrastra, el efecto muelle no sigue al mouse; al soltar se recalcula desde donde quedó
        // el mouse, si no el ícono se queda grande hasta que algo más mueva la barra.
        var m = Mouse.GetPosition(panel);
        bool dentro = m.X >= 0 && m.Y >= 0 && m.X <= panel.ActualWidth && m.Y <= panel.ActualHeight;
        mouseY = Cfg.Zoom && dentro ? m.Y : double.NaN;
        ActivarEfecto();
        GuardarApps();
        if (!IsMouseOver) PedirEsconder();
    }

    // ---------------------------------------------------------------- de una barra a otra
    Barra destinoArrastre;   // la otra barra sobre la que va el ícono que se arrastra

    // La otra barra que está bajo ese punto de la pantalla (en píxeles), si no está esta encima.
    Barra BarraEn(Point pantalla)
    {
        if (double.IsNaN(pantalla.X)) return null;
        Win.RECT r;
        if (hwnd != IntPtr.Zero && Win.GetWindowRect(hwnd, out r) && Dentro(r, pantalla)) return null;
        foreach (var x in Todas)
        {
            if (x == this || x.hwnd == IntPtr.Zero || x.FueraDePantalla || x.vista || !x.IsVisible) continue;
            if (Win.GetWindowRect(x.hwnd, out r) && Dentro(r, pantalla)) return x;
        }
        return null;
    }

    static bool Dentro(Win.RECT r, Point p) { return p.X >= r.L && p.X < r.R && p.Y >= r.T && p.Y < r.B; }

    // Otra barra trae un ícono hasta aquí: se muestra (si estaba escondida) y marca dónde caería.
    void RecibirIcono(Point pantalla)
    {
        tEsconder.Stop(); tMostrar.Stop();
        if (!abierta || franja) { QuitarEfecto(); Mostrar(true); }
        try { MostrarMarca(panel.PointFromScreen(pantalla).Y); } catch { }
    }

    void DejarIcono()
    {
        if (marca != null) marca.Visibility = Visibility.Collapsed;
        PedirEsconder();
    }

    // Pasa una app (o separador, o pila) de esta barra a la otra, donde se soltó. Cada barra tiene su carpeta de
    // íconos y de pilas: se lleva su ícono y, si es una pila, la carpeta con lo que tiene adentro.
    bool PasarA(Barra otra, Elemento e, Point pantalla)
    {
        int i = Apps.Items.IndexOf(e);
        if (i < 0 || e.Suelta != null) return false;
        var n = new Elemento { Nombre = e.Nombre, Icono = e.Icono, Ruta = e.Ruta, Admin = e.Admin, Separador = e.Separador };
        try
        {
            if (!e.Separador && !string.IsNullOrEmpty(e.Icono) && !System.IO.Path.IsPathRooted(e.Icono))
            {
                string de = Apps.RutaIcono(e);
                if (File.Exists(de))
                {
                    Directory.CreateDirectory(otra.Apps.CarpetaIconos);
                    string a = System.IO.Path.Combine(otra.Apps.CarpetaIconos, e.Icono);
                    if (!File.Exists(a)) File.Copy(de, a);
                }
            }
            if (!e.Separador && EsPila(e))
            {
                Directory.CreateDirectory(otra.CarpetaPilas);
                string nueva = Accesos.Libre(otra.CarpetaPilas, System.IO.Path.GetFileName(RutaReal(e).TrimEnd('\\')), "");
                Directory.Move(RutaReal(e), nueva);
                n.Ruta = nueva;
            }
        }
        catch (Exception ex) { Log("error: no pude pasar «" + e.Nombre + "» a la barra " + otra.Cfg.Numero + ": " + ex.Message); return false; }
        int pos;
        try { pos = otra.Fija(otra.Indice(otra.panel.PointFromScreen(pantalla).Y)); } catch { pos = otra.Apps.Items.Count; }
        otra.Apps.Agregar(n, pos);
        otra.GuardarApps();
        otra.Aplicar();
        Apps.Quitar(Apps.Items.IndexOf(e));
        Log((e.Separador ? "separador" : "«" + e.Nombre + "»") + " pasó de la barra " + Cfg.Numero + " a la " + otra.Cfg.Numero);
        return true;
    }

    // En qué lugar de las apps fijas (Apps.Items) cae un lugar del panel: no cuenta las apps abiertas sin fijar.
    int Fija(int lugarPanel)
    {
        int n = 0;
        for (int i = 0; i < Math.Min(lugarPanel, panel.Children.Count); i++)
        {
            var t = ((FrameworkElement)panel.Children[i]).Tag as Elemento;
            if (t != null && t.Suelta == null) n++;
        }
        return n;
    }

    // Antes de qué app fija van las abiertas sin fijar: al final, o antes del separador de los últimos grupos.
    public int LugarSueltas()
    {
        int n = Apps.Items.Count;
        if (Cfg.AbiertasLugar <= 0) return n;
        var seps = new List<int>();
        for (int i = 0; i < n; i++) if (Apps.Items[i].Separador) seps.Add(i);
        if (seps.Count == 0) return n;
        return seps[Math.Max(0, seps.Count - Cfg.AbiertasLugar)];
    }

    void Reordenar(FrameworkElement el, double y)
    {
        int de = panel.Children.IndexOf(el);
        int deFija = Fija(de);
        int a = Indice(y);
        if (a > de) a--;
        if (de < 0 || a == de) return;
        while (panel.Children.IndexOf(el) < a)
        {
            int i = panel.Children.IndexOf(el);
            var n = panel.Children[i + 1];
            panel.Children.RemoveAt(i + 1);
            panel.Children.Insert(i, n);
        }
        while (panel.Children.IndexOf(el) > a)
        {
            int i = panel.Children.IndexOf(el);
            var n = panel.Children[i - 1];
            panel.Children.RemoveAt(i - 1);
            panel.Children.Insert(i, n);
        }
        Apps.Mover(deFija, Fija(panel.Children.IndexOf(el)));
        // El efecto muelle va en el orden de la lista: tiene que seguir al nuevo orden de la barra,
        // si no, con el mouse en un lugar crece el ícono que antes estaba ahí.
        efectos.Sort((p, q) =>
        {
            int a1 = panel.Children.IndexOf(p.El), a2 = panel.Children.IndexOf(q.El);
            return (a1 < 0 ? int.MaxValue : a1).CompareTo(a2 < 0 ? int.MaxValue : a2);
        });
        panel.UpdateLayout();
    }

    // En qué lugar queda algo soltado a la altura "y" del panel (antes del primer elemento cuyo centro esté más abajo).
    int Indice(double y)
    {
        if (Apps.Items.Count == 0) return 0;
        for (int i = 0; i < panel.Children.Count; i++)
        {
            var c = (FrameworkElement)panel.Children[i];
            double arriba = c.TranslatePoint(new Point(0, 0), panel).Y;
            if (y < arriba + c.ActualHeight / 2) return i;
        }
        return panel.Children.Count;
    }

    void MostrarMarca(double y)
    {
        if (marca == null || panel == null) return;
        int i = Indice(y);
        double py;
        if (Apps.Items.Count == 0) py = panel.ActualHeight / 2;
        else if (i < panel.Children.Count) py = ((FrameworkElement)panel.Children[i]).TranslatePoint(new Point(0, 0), panel).Y;
        else { var u = (FrameworkElement)panel.Children[panel.Children.Count - 1]; py = u.TranslatePoint(new Point(0, u.ActualHeight), panel).Y; }
        var p = panel.TranslatePoint(new Point(0, py), capa);
        Canvas.SetLeft(marca, p.X + 2);
        Canvas.SetTop(marca, p.Y - 1.5);
        marca.Width = Math.Max(10, panel.ActualWidth - 4);
        marca.Visibility = Visibility.Visible;
    }

    // ---------------------------------------------------------------- arrastrar algo hasta una app abierta
    // Como en la barra de tareas: te paras con el archivo sobre el ícono de una app, al rato sale su ventana
    // y lo sueltas donde quieras de ella. El centro del ícono es «sobre la app»; sus orillas y los huecos
    // son «entre dos íconos», donde sale la raya y se ancla.
    public const int EsperaResorte = 550, EsperaSiguiente = 1300;
    readonly DispatcherTimer tResorte = new DispatcherTimer();
    Elemento resorteEn;
    List<IntPtr> resorteVentanas;
    int resorteCual;

    public static bool CentroDeIcono(double p, double largo) { return largo > 0 && p >= largo * 0.25 && p <= largo * 0.75; }

    // La app (ni pila ni separador) con el punto en su centro. 'en' da el punto visto desde cada ícono.
    Elemento AppBajo(Func<FrameworkElement, Point> en)
    {
        foreach (var ef in efectos)
        {
            var e = ef.El.Tag as Elemento;
            if (e == null || e.Separador || EsPila(e)) continue;
            var p = en(ef.El);
            if (p.X >= 0 && p.X <= ef.El.ActualWidth && CentroDeIcono(p.Y, ef.El.ActualHeight)) return e;
        }
        return null;
    }

    // Un arrastre pasando por la barra: sobre una app (true) no hay raya y corre la espera; si no, la raya de anclar.
    bool ArrastreSobre(Func<FrameworkElement, Point> en, double yPanel)
    {
        var sobre = franja ? null : AppBajo(en);
        Resorte(sobre);
        if (sobre != null) { if (marca != null) marca.Visibility = Visibility.Collapsed; return true; }
        if (!franja) MostrarMarca(yPanel);
        return false;
    }

    void Resorte(Elemento e)
    {
        if (e == resorteEn) return;
        resorteEn = e;
        resorteVentanas = null;
        tResorte.Stop();
        if (e == null || VentanasDe(e) == null) return;
        tResorte.Interval = TimeSpan.FromMilliseconds(EsperaResorte);
        tResorte.Start();
    }

    // Pasó la espera: sale la ventana de la app. Si tiene varias, mientras sigas encima van saliendo una tras otra.
    void SaltarResorte()
    {
        tResorte.Stop();
        if (resorteEn == null) return;
        if (resorteVentanas == null)
        {
            var l = VentanasDe(resorteEn);
            if (l == null || l.Count == 0) return;
            resorteVentanas = new List<IntPtr>(l);
            resorteCual = 0;
        }
        // En las pruebas no se le quita el foco a quien esté trabajando: la ventana solo sube.
        Ventanas.AlFrente(resorteVentanas[resorteCual % resorteVentanas.Count], !FueraDePantalla);
        resorteCual++;
        if (resorteVentanas.Count > 1) { tResorte.Interval = TimeSpan.FromMilliseconds(EsperaSiguiente); tResorte.Start(); }
    }

    // Archivos soltados desde el Explorador, el escritorio o el menú Inicio: se agregan donde cayeron.
    void Soltar(DragEventArgs e)
    {
        if (marca != null) marca.Visibility = Visibility.Collapsed;
        var archivos = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (archivos == null || archivos.Length == 0) return;
        // Soltadas encima de una pila, van adentro de la pila.
        if (!franja)
            foreach (var ef in efectos)
            {
                var pe = ef.El.Tag as Elemento;
                if (pe == null || !EsPila(pe)) continue;
                var p = e.GetPosition(ef.El);
                if (p.X >= 0 && p.Y >= 0 && p.X <= ef.El.ActualWidth && p.Y <= ef.El.ActualHeight) { AgregarAPila(pe, archivos); return; }
            }
        AgregarArchivos(archivos, franja ? Apps.Items.Count : Fija(Indice(e.GetPosition(panel).Y)));
    }

    public void AgregarArchivos(string[] archivos, int pos)
    {
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            foreach (var f in archivos)
            {
                try
                {
                    // Un acceso del escritorio: se guarda en Lateral y sale del escritorio (si así se eligió).
                    string ruta = f, nombre = null;
                    if (Cfg.QuitarDelEscritorio && !vista && DelEscritorio.EnElEscritorio(f))
                    {
                        string guardado = DelEscritorio.Guardar(f, Apps.Dir);
                        if (guardado != null) { ruta = guardado; nombre = System.IO.Path.GetFileNameWithoutExtension(f); Log("escritorio: " + System.IO.Path.GetFileName(f) + " pasó a la barra"); }
                        else Log("escritorio: no pude mover " + System.IO.Path.GetFileName(f) + "; se queda también en el escritorio");
                    }
                    var e = Apps.Crear(ruta);
                    if (nombre != null) e.Nombre = nombre;
                    Apps.Agregar(e, pos++);
                }
                catch (Exception ex) { Log("error: no pude agregar " + f + ": " + ex.Message); }
            }
        }
        finally { Mouse.OverrideCursor = null; }
        Log("agregadas " + archivos.Length + " apps soltándolas");
        GuardarApps();
        Aplicar();
    }

    // ================================================================ abrir apps
    void Abrir(Elemento e, bool admin)
    {
        CerrarSelector();
        // Una app de la Tienda que se actualizó mientras Lateral estaba abierta: se busca su versión nueva.
        string fija = e.Falta ? Paquetes.Estable(e.Ruta) : null;
        if (fija != null) { e.Ruta = fija; GuardarApps(); }
        if (e.Falta)
        {
            if (MessageBox.Show(string.Format(T.X("«{0}» ya no está en tu computadora:\n{1}\n\n¿La quito de la barra?", "\"{0}\" is no longer on your computer:\n{1}\n\nRemove it from the bar?"), e.Nombre, e.Ruta),
                "Lateral", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) Quitar(e);
            return;
        }
        if (e.EsPapelera)
        {
            try { Process.Start("explorer.exe", "shell:RecycleBinFolder"); } catch { }
            PedirEsconder();
            return;
        }
        if (e.Ruta.StartsWith("lateral:")) { Especial.Hacer(e.Ruta, this); PedirEsconder(); return; }
        if (e.Suelta != null) { Ventanas.Traer(VentanasDe(e)); PedirEsconder(); return; }
        if (!admin && EsPila(e)) { AbrirCarpeta(e); return; }   // las pilas siempre en su panel
        if (e.Admin) admin = true;
        if (TraerSiAbierta(e, admin)) return;
        // Una carpeta muestra sus archivos junto a la barra (a menos que en Ajustes se prefiera el Explorador).
        if (!admin && Cfg.Carpetas == "barra" && EsCarpeta(e)) { AbrirCarpeta(e); return; }
        string ruta = Environment.ExpandEnvironmentVariables(e.Ruta);
        try
        {
            // Un .url se abre por su dirección: el manejador de Windows para .url toca la carpeta Favoritos
            // y la protección contra ransomware lo bloquea con un aviso.
            string url = admin ? null : Accesos.UrlDe(ruta);
            var psi = new ProcessStartInfo(url ?? ruta) { UseShellExecute = true };
            if (url == null && File.Exists(ruta)) psi.WorkingDirectory = System.IO.Path.GetDirectoryName(ruta);
            if (admin) psi.Verb = "runas";
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            var w = ex as System.ComponentModel.Win32Exception;
            if (w == null || w.NativeErrorCode != 1223)   // 1223 = cancelaste el aviso de administrador
                MessageBox.Show(string.Format(T.X("No pude abrir {0}:\n{1}", "Couldn't open {0}:\n{1}"), e.Nombre, ex.Message), "Lateral");
        }
        PedirEsconder();
    }

    void AbrirUbicacion(Elemento e)
    {
        string r = Environment.ExpandEnvironmentVariables(e.Ruta);
        try
        {
            if (File.Exists(r) || Directory.Exists(r)) Process.Start("explorer.exe", "/select,\"" + r + "\"");
            else
            {
                string d = System.IO.Path.GetDirectoryName(r);
                if (Directory.Exists(d)) Process.Start("explorer.exe", "\"" + d + "\"");
            }
        }
        catch { }
    }

    // ================================================================ cambios en las apps
    public void GuardarApps()
    {
        try { Apps.Guardar(); }
        catch (Exception ex) { Log("error: no pude guardar lateral.txt: " + ex.Message); }
    }

    void Quitar(Elemento e)
    {
        Apps.Quitar(Apps.Items.IndexOf(e));
        GuardarApps();
        Aplicar();
        DevolverAlEscritorio(e);
    }

    // Un acceso que vino del escritorio vuelve a él al quitarlo de la barra (si ninguna otra barra lo usa).
    public static void DevolverAlEscritorio(Elemento e)
    {
        if (e == null || e.Separador || !DelEscritorio.EsGuardado(e.Ruta, Dir)) return;
        foreach (var x in Todas)
            foreach (var o in x.Apps.Items)
                if (string.Equals(o.Ruta, e.Ruta, StringComparison.OrdinalIgnoreCase)) return;
        string r = DelEscritorio.Devolver(e.Ruta);
        Log(r != null ? "escritorio: " + System.IO.Path.GetFileName(r) + " volvió al escritorio" : "escritorio: no pude devolver " + e.Ruta);
    }

    void AgregarSeparador(int pos)
    {
        Apps.Agregar(Elemento.Sep(), pos);
        GuardarApps();
        Aplicar();
    }

    // "Agregar app…": se abre en la carpeta de programas del menú Inicio. Los accesos (.lnk) se quedan como accesos.
    public void AgregarApp(int pos)
    {
        menuAbierto = true;
        try
        {
            var d = new OpenFileDialog
            {
                Title = T.X("Agregar apps a Lateral", "Add apps to Lateral"), Multiselect = true, DereferenceLinks = false,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Filter = T.X("Apps y accesos", "Apps and shortcuts") + "|*.exe;*.lnk;*.url;*.bat;*.cmd;*.appref-ms|" + T.X("Todos los archivos", "All files") + "|*.*"
            };
            if (d.ShowDialog() != true) return;
            if (pos < 0 || pos > Apps.Items.Count) pos = Apps.Items.Count;
            foreach (var f in d.FileNames) Apps.Agregar(Apps.Crear(f), pos++);
            GuardarApps();
            Aplicar();
        }
        finally { menuAbierto = false; PedirEsconder(); }
    }

    void CambiarNombre(Elemento e)
    {
        menuAbierto = true;
        try
        {
            string n = Pedir.Texto(T.X("Cambiar nombre", "Rename"), T.X("Nombre en la barra:", "Name on the bar:"), e.Nombre);
            if (string.IsNullOrWhiteSpace(n) || n.Trim() == e.Nombre) return;
            e.Nombre = n.Trim();
            GuardarApps();
            Aplicar();
        }
        finally { menuAbierto = false; PedirEsconder(); }
    }

    void CambiarIcono(Elemento e)
    {
        menuAbierto = true;
        try
        {
            var d = new OpenFileDialog
            {
                Title = T.X("Elige un ícono", "Choose an icon"), DereferenceLinks = false,
                Filter = T.X("Imágenes e íconos", "Images and icons") + "|*.png;*.ico;*.exe;*.jpg;*.jpeg;*.dll|" + T.X("Todos los archivos", "All files") + "|*.*"
            };
            if (d.ShowDialog() != true) return;
            string nuevo = Iconos.Guardar(d.FileName, Apps.CarpetaIconos, e.Ruta + "|" + DateTime.Now.Ticks);
            if (nuevo == null) { MessageBox.Show(T.X("No pude sacar un ícono de ese archivo.", "Couldn't get an icon from that file."), "Lateral"); return; }
            string viejo = e.Icono;
            e.Icono = nuevo;
            bool compartido = false;
            foreach (var o in Apps.Items) if (o != e && o.Icono == viejo) compartido = true;
            if (!compartido && !string.IsNullOrEmpty(viejo) && !System.IO.Path.IsPathRooted(viejo))
                try { File.Delete(System.IO.Path.Combine(Apps.CarpetaIconos, viejo)); } catch { }
            GuardarApps();
            Aplicar();
        }
        finally { menuAbierto = false; PedirEsconder(); }
    }

    // ================================================================ menús (clic derecho)
    void MenuApp(Elemento e)
    {
        int i = Apps.Items.IndexOf(e);
        var ops = new List<KeyValuePair<string, Action>>();
        ops.Add(Op(T.X("Abrir", "Open"), () => Abrir(e, false)));
        if (e.EsPapelera)
        {
            ops.Add(Op(T.X("Vaciar papelera", "Empty Recycle Bin"), () => { Papelera.Vaciar(hwnd); firmaPapelera = null; RevisarPapelera(); PedirEsconder(); }));
            ops.Add(Op(null, null));
            ops.Add(Op(T.X("Cambiar nombre…", "Rename…"), () => CambiarNombre(e)));
            ops.Add(Op(T.X("Agregar separador", "Add separator"), () => AgregarSeparador(i + 1)));
            ops.Add(Op(null, null));
            ops.Add(Op(T.X("Quitar de la barra", "Remove from bar"), () => Quitar(e)));
            Menu(ops);
            return;
        }
        if (EsCarpeta(e))
            ops.Add(Op(T.X("Abrir en el Explorador", "Open in File Explorer"), () => { try { Process.Start("explorer.exe", "\"" + RutaReal(e) + "\""); } catch { } PedirEsconder(); }));
        else if (!e.Falta && !e.Ruta.StartsWith("lateral:"))
        {
            if (!e.Admin) ops.Add(Op(T.X("Abrir como administrador", "Run as administrator"), () => Abrir(e, true)));
            ops.Add(Op(e.Admin ? T.X("✓ Siempre como administrador", "✓ Always as administrator") : T.X("Siempre como administrador", "Always as administrator"), () =>
            {
                e.Admin = !e.Admin;
                GuardarApps();
                Aplicar();
            }));
        }
        ops.Add(Op(T.X("Abrir ubicación", "Open file location"), () => AbrirUbicacion(e)));
        ops.Add(Op(null, null));
        ops.Add(Op(T.X("Cambiar nombre…", "Rename…"), () => CambiarNombre(e)));
        ops.Add(Op(T.X("Cambiar ícono…", "Change icon…"), () => CambiarIcono(e)));
        ops.Add(Op(T.X("Agregar separador", "Add separator"), () => AgregarSeparador(i + 1)));
        // Pasar la app a una pila de esta barra.
        if (!e.Ruta.StartsWith("lateral:") && !EsPila(e))
            foreach (var x in Apps.Items.ToArray())
            {
                var pila = x;
                if (pila != e && EsPila(pila)) ops.Add(Op(string.Format(T.X("Mover a la pila «{0}»", "Move to stack \"{0}\""), pila.Nombre), () => MoverAPila(e, pila)));
            }
        OpsAbierta(e, ops);
        ops.Add(Op(null, null));
        ops.Add(Op(T.X("Quitar de la barra", "Remove from bar"), () => Quitar(e)));
        Menu(ops);
    }

    void MenuSeparador(Elemento e)
    {
        Menu(new List<KeyValuePair<string, Action>> { Op(T.X("Quitar separador", "Remove separator"), () => Quitar(e)) });
    }

    void MenuGeneral()
    {
        var ops = new List<KeyValuePair<string, Action>>();
        ops.Add(Op(T.X("Agregar app…", "Add app…"), () => AgregarApp(Apps.Items.Count)));
        ops.Add(Op(T.X("Agregar separador", "Add separator"), () => AgregarSeparador(Apps.Items.Count)));
        ops.Add(Op(T.X("Nueva pila…", "New stack…"), PedirNuevaPila));
        ops.Add(Op(null, null));
        ops.Add(Op(T.X("Ajustes", "Settings"), AbrirAjustes));
        ops.Add(Op(Cfg.Esconder ? T.X("Fijar (no esconder)", "Pin (don't hide)") : T.X("Esconder sola", "Auto-hide"), () =>
        {
            Cfg.Esconder = !Cfg.Esconder;
            CambiarAjustes();
            if (Ajustes != null) Ajustes.Rehacer();
        }));
        ops.Add(Op(null, null));
        ops.Add(Op(T.X("Salir", "Exit"), Salir));
        Menu(ops);
    }

    static KeyValuePair<string, Action> Op(string t, Action a) { return new KeyValuePair<string, Action>(t, a); }

    // Menú propio (un Popup) con los colores del estilo: el de Windows no combina con los estilos oscuros.
    public void Menu(List<KeyValuePair<string, Action>> ops)
    {
        tEsconder.Stop();
        menuAbierto = true;
        var sp = new StackPanel { MinWidth = 190 };
        var pop = new Popup { Placement = PlacementMode.MousePoint, StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade };
        foreach (var op in ops)
        {
            if (op.Key == null) { sp.Children.Add(new Border { Height = 1, Margin = new Thickness(8, 4, 8, 4), Background = Pal.Tenue, Opacity = 0.4 }); continue; }
            var accion = op.Value;
            var item = new Border
            {
                Padding = new Thickness(12, 6, 18, 6), Background = Brushes.Transparent, CornerRadius = new CornerRadius(4), Cursor = Cursors.Hand,
                Child = new TextBlock { Text = op.Key, Foreground = Pal.Texto, FontSize = 13 }
            };
            item.MouseEnter += (s, e) => item.Background = Pal.Resalte;
            item.MouseLeave += (s, e) => item.Background = Brushes.Transparent;
            item.MouseLeftButtonUp += (s, e) =>
            {
                pop.IsOpen = false;
                Dispatcher.BeginInvoke((Action)(() => accion()));
            };
            sp.Children.Add(item);
        }
        pop.Child = new Border
        {
            Child = sp, Background = Pal.TipFondo, BorderBrush = Pal.Borde, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4), Margin = new Thickness(0, 0, 8, 8)
        };
        TextElement.SetFontFamily(pop.Child, new FontFamily("Segoe UI"));
        ((Border)pop.Child).Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Opacity = 0.45 };
        pop.Closed += (s, e) => { menuAbierto = false; PedirEsconder(); };
        Emergentes.CerrarAlClicFuera(pop);   // un clic en cualquier lugar de la pantalla lo cierra
        pop.PlacementTarget = this;
        pop.IsOpen = true;
    }

    // ================================================================ ajustes
    public void AbrirAjustes()
    {
        Topes.Despertar();
        if (Ajustes != null)
        {
            // Si quedó minimizada (p. ej. con «Mostrar escritorio»), Activate solo no la trae de vuelta.
            if (Ajustes.WindowState == WindowState.Minimized) Ajustes.WindowState = WindowState.Normal;
            Ajustes.Elegir(this); Ajustes.Show(); Ajustes.Activate(); Mostrar(true); return;
        }
        Ajustes = new VentanaAjustes(this);
        Ajustes.Closed += (s, e) => { Ajustes = null; foreach (var x in Todas.ToArray()) x.PedirEsconder(); Despues(1500, Adelgazar); };
        // Minimizada no estorba: las barras vuelven a esconderse solas.
        Ajustes.StateChanged += (s, e) => { if (AjustesALaVista) return; foreach (var x in Todas.ToArray()) x.PedirEsconder(); };
        Ajustes.Show();
        Ajustes.Activate();
        Mostrar(true);
    }

    // Cada cambio en Ajustes se aplica al momento; se guarda un instante después (para no escribir en cada paso de un deslizador).
    static bool saliendoSesion;   // Windows se apaga o cierra sesión: la barra de tareas se queda como está

    public void CambiarAjustes()
    {
        if (Cfg.Numero == 1 && !vista && hwnd != IntPtr.Zero && !FueraDePantalla)
        {
            RegistrarAtajo();
            if (Cfg.OcultarTareas) BarraDeTareas.Esconder(); else BarraDeTareas.Devolver();
            if (tTareas != null) tTareas.IsEnabled = Cfg.OcultarTareas;
            BarraSuperior.Sincronizar(this);
        }
        RevisarAbiertas();
        Aplicar();
        tGuardar.Stop();
        tGuardar.Start();
        if (Cfg.Esconder && abierta && !IsMouseOver) PedirEsconder();
    }

    void GuardarAjustes()
    {
        try { Cfg.Guardar(); }
        catch (Exception ex) { Log("error: no pude guardar ajustes.txt: " + ex.Message); }
    }

    // ================================================================ mostrar y esconder
    // Ajustes abierta y no minimizada: mientras tanto la barra no se esconde.
    static bool AjustesALaVista { get { return Ajustes != null && Ajustes.WindowState != WindowState.Minimized; } }

    public void PedirEsconder()
    {
        if (vista || !Cfg.Esconder || !abierta || menuAbierto || arrastrando || AjustesALaVista || SelectorAbierto || Apps.Items.Count == 0) return;
        tEsconder.Interval = TimeSpan.FromMilliseconds(Cfg.RetrasoEsconder);
        tEsconder.Stop();
        tEsconder.Start();
    }

    // Posición de la caja dentro de la ventana: abierta, escondida con la ventana completa, o en la franja (ventana chica).
    double XCerrada { get { return OrillaIzq ? Asoma - cajaW - MargenBorde : cajaW + MargenBorde - Asoma; } }
    double XFranja { get { return OrillaIzq ? Asoma - cajaW - MargenBorde : -Fuera; } }

    public void Mostrar(bool animar)
    {
        Topes.Despertar();
        tMostrar.Stop(); tEsconder.Stop();
        if (abierta && !franja) return;
        abierta = true;
        if (franja) { franja = false; RecargarIconos(); Colocar(); if (papeleraImg != null) Despues(400, RevisarPapelera); }
        Ritmo();
        Deslizar(0, animar, 180, null);
    }

    public void Esconder(bool animar)
    {
        if (!Cfg.Esconder || !abierta || menuAbierto || arrastrando || AjustesALaVista || Apps.Items.Count == 0) return;
        abierta = false;
        CerrarCarpeta();
        CerrarSelector();
        QuitarEfecto();
        Ritmo();
        Deslizar(XCerrada, animar, 260, () =>
        {
            if (abierta) return;
            franja = true;
            Colocar();
            SoltarIconos();
            AdelgazarSiSigue();
        });
    }

    void Deslizar(double destino, bool animar, int ms, Action fin)
    {
        if (!animar || !SystemParameters.ClientAreaAnimation)
        {
            mover.BeginAnimation(TranslateTransform.XProperty, null);
            mover.X = destino;
            raiz.UpdateLayout(); ActualizarVidrio();
            if (fin != null) fin();
            return;
        }
        var a = new DoubleAnimation(destino, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Timeline.SetDesiredFrameRate(a, 60);   // como el muelle: en pantallas de 144 Hz no dibuja 144 veces por segundo
        a.Completed += (s, e) => { SeguirVidrio(false); ActualizarVidrio(); };
        if (fin != null) a.Completed += (s, e) => fin();
        if (Pal != null && Pal.Vidrio) SeguirVidrio(true);
        mover.BeginAnimation(TranslateTransform.XProperty, a);
    }

    // Escondida no se ven: se sueltan y se vuelven a leer de la caché al abrirse (son PNG chicos).
    void SoltarIconos() { foreach (var kv in imagenes) kv.Key.Source = null; iconosHechos.Clear(); }

    // Los íconos ya leídos de disco en esta barra: al rehacerla (abrir o cerrar una app, cambiar un ajuste)
    // se vuelven a usar en vez de leer y decodificar cada PNG otra vez. Escondida se sueltan (SoltarIconos).
    readonly Dictionary<string, ImageSource> iconosHechos = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

    ImageSource IconoGuardado(string ruta, int px)
    {
        if (string.IsNullOrEmpty(ruta)) return null;
        long marca;
        try { marca = File.GetLastWriteTimeUtc(ruta).Ticks; } catch { return null; }
        string clave = ruta + "|" + px + "|" + marca;   // si cambias el ícono, el archivo cambia de fecha y se vuelve a leer
        ImageSource s;
        if (iconosHechos.TryGetValue(clave, out s)) return s;
        s = Iconos.Cargar(ruta, px);
        if (s != null) { if (iconosHechos.Count > 200) iconosHechos.Clear(); iconosHechos[clave] = s; }
        return s;
    }
    void RecargarIconos() { foreach (var kv in imagenes) if (kv.Key.Source == null) kv.Key.Source = kv.Value(); }

    // Pone la ventana en su lugar. Escondida, la ventana se achica a la franja: cada cuadro del arcoíris
    // vuelve a dibujar 9 px de ancho en vez de toda la barra.
    public void Colocar()
    {
        if (vista || Caja == null) return;
        var m = ElegirMonitor();
        monitorH = m.H;
        bool izq = OrillaIzq, hor = Horizontal;
        // Medidas de la barra vertical que se arma ("a lo ancho" = hacia la pantalla, "a lo largo" = por la orilla).
        double fuera = Fuera, fullW = cajaW + fuera + MargenBorde, largo = cajaH + 2 * fuera;
        double ancho = franja ? Asoma : fullW;
        var wa = m.Trabajo;
        double inicio = hor ? wa.Left : wa.Top, tramo = hor ? wa.Width : wa.Height, pos;
        // Pegada arriba, una barra vertical con sticker baja lo que él sale, para que se vea completo.
        if (Cfg.Altura == "arriba") pos = inicio - fuera + 10 + (!hor && Stickers.Activo(Cfg) ? Stickers.Espacio(Cfg) : 0);
        else if (Cfg.Altura == "abajo") pos = inicio + tramo - largo + fuera - 10;
        else pos = inicio + (tramo - largo) / 2;
        double left, top, w, h;
        if (!hor) { w = ancho; h = largo; top = pos; left = Cfg.Lado == "izquierda" ? wa.Left : wa.Right - w; }
        else { w = largo; h = ancho; left = pos; top = Cfg.Lado == "arriba" ? wa.Top : wa.Bottom - h; }
        Canvas.SetLeft(Caja, izq ? MargenBorde : fuera);
        Canvas.SetTop(Caja, fuera);
        double orilla = MargenBorde + Hueco + 1;
        pegado.Width = orilla; pegado.Height = largo;
        Canvas.SetLeft(pegado, izq ? 0 : fullW - orilla);
        // Escondida, "giro" se recorre para que la franja visible quede en la ventana chica.
        if (hor)
        {
            var g = new TransformGroup();
            g.Children.Add(new RotateTransform(-90));
            g.Children.Add(new TranslateTransform(0, ancho));
            giro.RenderTransform = g;
        }
        else giro.RenderTransform = null;
        raiz.Background = franja ? Casi : null;
        raiz.Width = w; raiz.Height = h;
        mover.BeginAnimation(TranslateTransform.XProperty, null);
        mover.X = franja ? XFranja : abierta ? 0 : XCerrada;
        if (FueraDePantalla) { left = -5000; top = 0; }
        if (hwnd == IntPtr.Zero) { Left = left; Top = top; Width = w; Height = h; return; }
        // Fija y con "Apartar su espacio": se pega a la franja que Windows le apartó.
        double borde;
        if (Reservar(m, out borde))
        {
            if (Cfg.Lado == "abajo") top = borde - h;
            else if (Cfg.Lado == "arriba") top = borde;
            else if (Cfg.Lado == "izquierda") left = borde;
            else left = borde - w;
        }
        // Mover y cambiar de tamaño en un solo paso (en pixeles reales).
        Win.SetWindowPos(hwnd, new IntPtr(-1) /* TOPMOST */, (int)Math.Round(left * escala), (int)Math.Round(top * escala),
            (int)Math.Round(w * escala), (int)Math.Round(h * escala), 0x0010 /* NOACTIVATE */);
        raiz.UpdateLayout();
        ActualizarVidrio();
    }

    // ================================================================ animación del borde
    // Solo el arcoíris se anima: 20 cuadros/s abierta, 4 escondida, nada con pantalla completa
    // o si apagaste los efectos de animación de Windows.
    void Ritmo()
    {
        bool animar = !vista && Pal != null && Pal.Animado && !pantallaCompleta && SystemParameters.ClientAreaAnimation
            && (Cfg.Animar == "siempre" || (Cfg.Animar == "abierta" && abierta));
        if (!animar) { tRgb.Stop(); return; }
        var iv = TimeSpan.FromMilliseconds(abierta && !franja ? 50 : 250);
        if (tRgb.Interval != iv) tRgb.Interval = iv;
        if (!tRgb.IsEnabled) tRgb.Start();
    }

    // ================================================================ monitores
    public class Monitor { public IntPtr H; public string Nombre; public Rect Trabajo, Pantalla; public bool Principal; public int Ancho, Alto; }

    public List<Monitor> Monitores()
    {
        var l = new List<Monitor>();
        Win.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr dc, ref Win.RECT r, IntPtr d) =>
        {
            var mi = new Win.MONITORINFOEX { cb = Marshal.SizeOf(typeof(Win.MONITORINFOEX)) };
            if (Win.GetMonitorInfo(h, ref mi))
                l.Add(new Monitor
                {
                    H = h, Nombre = mi.szDevice, Principal = (mi.flags & 1) != 0, Ancho = mi.mon.R - mi.mon.L, Alto = mi.mon.B - mi.mon.T,
                    Trabajo = new Rect(mi.work.L / escala, mi.work.T / escala, (mi.work.R - mi.work.L) / escala, (mi.work.B - mi.work.T) / escala),
                    Pantalla = new Rect(mi.mon.L / escala, mi.mon.T / escala, (mi.mon.R - mi.mon.L) / escala, (mi.mon.B - mi.mon.T) / escala)
                });
            return true;
        }, IntPtr.Zero);
        // La resolución real (las coordenadas de un monitor con otra escala vienen ajustadas por Windows).
        foreach (var m in l)
        {
            var dm = new Win.DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(Win.DEVMODE)) };
            try { if (Win.EnumDisplaySettings(m.Nombre, -1 /* ENUM_CURRENT_SETTINGS */, ref dm) && dm.dmPelsWidth > 0) { m.Ancho = dm.dmPelsWidth; m.Alto = dm.dmPelsHeight; } } catch { }
        }
        return l;
    }

    IntPtr MonitorDelMouse()
    {
        Win.POINT p;
        Win.GetCursorPos(out p);
        return Win.MonitorFromPoint(p, 2);
    }

    Monitor ElegirMonitor()
    {
        var l = Monitores();
        Monitor elegido = null, principal = null;
        IntPtr delMouse = Cfg.Monitor == "mouse" ? MonitorDelMouse() : IntPtr.Zero;
        foreach (var m in l)
        {
            if (m.Principal) principal = m;
            if (Cfg.Monitor == "mouse" ? m.H == delMouse : m.Nombre == Cfg.Monitor) elegido = m;
        }
        var r = elegido ?? principal ?? (l.Count > 0 ? l[0] : null);
        if (r == null)
        {
            var wa = SystemParameters.WorkArea;
            r = new Monitor { Trabajo = wa, Pantalla = wa, Principal = true, Nombre = "principal" };
        }
        return r;
    }

    // ================================================================ Win32: sin foco, appbar y pantalla completa
    void SinFoco()
    {
        // NOACTIVATE (no roba el foco) | TOOLWINDOW (fuera de Alt+Tab)
        Win.SetWindowLong(hwnd, -20, Win.GetWindowLong(hwnd, -20) | 0x08000000 | 0x00000080);
    }

    // Se registra como "appbar" SIN reservar espacio: así Windows le avisa cuando una app se pone en pantalla completa
    // (ABN_FULLSCREENAPP), sin tener que revisarlo cada rato.
    int msgAppBar;
    void RegistrarAppBar()
    {
        msgAppBar = Win.RegisterWindowMessage("LateralAppBar");
        var d = new Win.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Win.APPBARDATA)), hWnd = hwnd, uCallbackMessage = msgAppBar };
        Win.SHAppBarMessage(0 /* ABM_NEW */, ref d);
    }

    // Como la barra de tareas (o un muelle): Windows aparta la franja de la barra, las ventanas maximizadas no la tapan
    // y lo que se para en el borde del área de trabajo queda encima de ella. Solo si no se esconde.
    bool reservando;
    Win.RECT reservado;

    bool Reservar(Monitor m, out double borde)
    {
        borde = 0;
        bool quiere = Cfg.Reservar && !Cfg.Esconder && msgAppBar != 0 && !vista && !FueraDePantalla && hwnd != IntPtr.Zero;
        if (!quiere)
        {
            // Devuelve el espacio: se quita como appbar y se vuelve a anotar solo para los avisos de pantalla completa.
            if (reservando) { reservando = false; reservado = new Win.RECT(); QuitarAppBar(); RegistrarAppBar(); }
            return false;
        }
        var mi = new Win.MONITORINFOEX { cb = Marshal.SizeOf(typeof(Win.MONITORINFOEX)) };
        if (!Win.GetMonitorInfo(m.H, ref mi)) return false;
        int lado = Cfg.Lado == "izquierda" ? 0 : Cfg.Lado == "arriba" ? 1 : Cfg.Lado == "derecha" ? 2 : 3;
        int grosor = Math.Max(1, (int)Math.Round((cajaW + MargenBorde) * escala));
        var d = new Win.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Win.APPBARDATA)), hWnd = hwnd, uEdge = lado, rc = mi.mon };
        Win.SHAppBarMessage(2 /* ABM_QUERYPOS: deja fuera otras barras, como la de Windows */, ref d);
        var r = d.rc;
        if (lado == 0) r.R = r.L + grosor; else if (lado == 1) r.B = r.T + grosor; else if (lado == 2) r.L = r.R - grosor; else r.T = r.B - grosor;
        // Solo avisa a Windows si cambió: así no rebota con la barra superior.
        if (!reservando || r.L != reservado.L || r.T != reservado.T || r.R != reservado.R || r.B != reservado.B)
        {
            d.rc = r;
            Win.SHAppBarMessage(3 /* ABM_SETPOS */, ref d);
            reservado = r;
            reservando = true;
            Log(string.Format("barra {0}: aparta {1} px en el borde ({2})", Cfg.Numero, grosor, Cfg.Lado));
        }
        borde = (lado == 0 ? reservado.L : lado == 1 ? reservado.T : lado == 2 ? reservado.R : reservado.B) / escala;
        return true;
    }

    void QuitarAppBar()
    {
        if (msgAppBar == 0) return;
        var d = new Win.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Win.APPBARDATA)), hWnd = hwnd };
        Win.SHAppBarMessage(1 /* ABM_REMOVE */, ref d);
    }

    IntPtr Mensajes(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool manejado)
    {
        if (msg == 0x0312 /* WM_HOTKEY */ && w.ToInt32() == IdAtajo) { AlternarTodas(); manejado = true; return IntPtr.Zero; }
        if (msg == msgVentanas && msgVentanas != 0) { if (AvisoDeVentana(w.ToInt32())) AlAvisarVentana(w.ToInt32()); return IntPtr.Zero; }
        if (msg == msgAppBar && msgAppBar != 0)
        {
            int n = w.ToInt32();
            if (n == 2 /* ABN_FULLSCREENAPP */) { RevisarPantalla(); Despues(400, RevisarPantalla); }
            else if (n == 1 /* ABN_POSCHANGED */) PedirAplicar();
        }
        return IntPtr.Zero;
    }

    // Cambió la ventana de enfrente.
    public void AlCambiarVentana()
    {
        RevisarPantalla();
        Despues(700, RevisarPantalla);
        if (Cfg.Monitor == "mouse" && !abierta && MonitorDelMouse() != monitorH) Aplicar();
    }

    void RevisarPantalla()
    {
        bool pc = Cfg.OcultarJuegos && HayPantallaCompleta();
        if (pc == pantallaCompleta) return;
        pantallaCompleta = pc;
        Visibility = pc ? Visibility.Hidden : Visibility.Visible;
        if (!pc) Colocar(); else OcultarVidrio();
        Ritmo();
        Log(pc ? "pantalla completa: se oculta" : "pantalla completa terminó: vuelve");
    }

    bool HayPantallaCompleta()
    {
        return CubrePantalla(Win.GetForegroundWindow(), monitorH);
    }

    // ¿La ventana de enfrente es un juego o un video en pantalla completa en ese monitor?
    // Una ventana maximizada no cuenta aunque tape todo el monitor (Codex y otras apps con su propio marco lo hacen).
    public static bool CubrePantalla(IntPtr fg, IntPtr monitorH)
    {
        if (fg == IntPtr.Zero) return false;
        uint pid;
        Win.GetWindowThreadProcessId(fg, out pid);
        if (pid == miPid) return false;
        var cls = new System.Text.StringBuilder(64);
        Win.GetClassName(fg, cls, 64);
        var c = cls.ToString();
        if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return false;
        var mon = Win.MonitorFromWindow(fg, 2);
        if (mon != monitorH) return false;   // pantalla completa en otro monitor: no estorba
        int quns;
        if (Win.SHQueryUserNotificationState(out quns) != 0) quns = 0;
        if (quns != 3 /* QUNS_RUNNING_D3D_FULL_SCREEN */)
        {
            Win.RECT r;
            if (!Win.GetWindowRect(fg, out r)) return false;
            var mi = new Win.MONITORINFOEX { cb = Marshal.SizeOf(typeof(Win.MONITORINFOEX)) };
            if (!Win.GetMonitorInfo(mon, ref mi)) return false;
            if (!EsPantallaCompleta(Win.IsZoomed(fg), Win.GetWindowLong(fg, -16), r, mi.mon, quns)) return false;
        }
        // Lo caro al final (abre el proceso de la ventana): la tecla Windows sobre un juego deja ver la barra mientras Inicio esté abierto.
        return !Ventanas.EsMenuDeWindows(fg);
    }

    // Sin barra de título y tapando todo el monitor. Una ventana maximizada es una app normal (Codex y otras con su
    // propio marco tapan todo), salvo una: Opera y Chrome con un video en pantalla completa se quedan marcados como
    // maximizados. Esa se reconoce porque Windows avisa que hay una app en pantalla completa (QUNS_BUSY) y la ventana
    // mide justo el monitor (una maximizada se sale unos píxeles por los bordes).
    public static bool EsPantallaCompleta(bool maximizada, int estilo, Win.RECT r, Win.RECT mon, int quns)
    {
        if (quns == 3 /* QUNS_RUNNING_D3D_FULL_SCREEN */) return true;
        if ((estilo & 0x00C00000) == 0x00C00000) return false;   // con barra de título: no es pantalla completa
        if (!(r.L <= mon.L && r.T <= mon.T && r.R >= mon.R && r.B >= mon.B)) return false;
        if (!maximizada) return true;
        return quns == 2 /* QUNS_BUSY */ && r.L == mon.L && r.T == mon.T && r.R == mon.R && r.B == mon.B;
    }
    static readonly uint miPid = (uint)Process.GetCurrentProcess().Id;

    [DllImport("user32.dll")] static extern uint GetDpiForSystem();

    // ================================================================ actualización automática
    public void RevisarActualizacion(bool ahora)
    {
        Actualizador.Revisar(this, ahora);
        if (Actualizador.Pendiente != null) InstalarActualizacion();
    }

    // El botón "Buscar actualización" de Ajustes: busca ya, aunque "Actualizar sola" esté apagado.
    public void BuscarActualizacionAhora()
    {
        Actualizador.Revisar(this, true, true);
        if (Actualizador.Pendiente != null) InstalarActualizacion();
    }

    public void TrasBuscar(string res, bool ahora)
    {
        if (Ajustes != null) Ajustes.MostrarActualizacion(res);
        if (Actualizador.Pendiente != null) InstalarActualizacion();
    }

    // Se instala cuando la barra está escondida y sin ventanas abiertas, y se reinicia en la versión nueva.
    void InstalarActualizacion()
    {
        if (Actualizador.Pendiente == null) return;
        if (abierta || menuAbierto || arrastrando || Ajustes != null) { Despues(60000, InstalarActualizacion); return; }
        string err = Actualizador.Instalar(Actualizador.Pendiente, Dir);
        Actualizador.Pendiente = null;
        if (err != null) { Log("error: actualización: " + err); return; }
        Log("actualización: instalada la " + Actualizador.VersionPendiente + "; reinicio");
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Lateral", true))
                if (k != null && string.Equals(((k.GetValue("InstallLocation") as string) ?? "").TrimEnd('\\'), Dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    k.SetValue("DisplayVersion", Actualizador.VersionPendiente.TrimStart('v'));
        }
        catch { }
        Actualizador.Reiniciar = true;
        Salir();
    }
}

// ======================================================================= ESTILOS
class Paleta
{
    public Brush Fondo, Borde, Separador, Texto, Tenue, Resalte, TipFondo;
    public Color Acento;
    public bool Brillo, Marcas, Animado;
    public bool Vidrio;                 // difumina lo de atrás (ventana de vidrio detrás de la barra)
    public byte Lustre;                 // el brillo blanco que cae desde arriba (alfa), solo en los cristales
    public byte[] Filo;                 // el filo de luz: alfa en sus esquinas y lados, como Muelle
    public Color ColorFilo = Colors.White;
    public double Grosor = 2;
    public Color Base;                  // los fondos de material: su color de fondo promedio (para Cenit y las letras)
}

static class Estilos
{
    static readonly Color[] Arcoiris = {
        Color.FromRgb(0xFF, 0x2D, 0x55), Color.FromRgb(0xFF, 0x9F, 0x0A), Color.FromRgb(0xFF, 0xE6, 0x20), Color.FromRgb(0x30, 0xE0, 0x6A),
        Color.FromRgb(0x20, 0xD5, 0xFF), Color.FromRgb(0x5A, 0x6B, 0xFF), Color.FromRgb(0xC0, 0x3B, 0xFF), Color.FromRgb(0xFF, 0x2D, 0x55) };
    public const double Corte = 18, CorteChico = 7;

    public static Color ColorDe(string hex, Color def)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); } catch { return def; }
    }

    static Brush Solido(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static Color Alfa(Color c, double a) { return Color.FromArgb((byte)Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }
    static Color Mas(Color c, int n) { return Color.FromRgb((byte)Math.Min(255, c.R + n), (byte)Math.Min(255, c.G + n), (byte)Math.Min(255, c.B + n)); }

    public static Paleta Hacer(Config c, TranslateTransform flujo)
    {
        var p = new Paleta();
        double op = c.Opacidad / 100.0;
        var acento = ColorDe(c.Acento, Color.FromRgb(0x6E, 0x82, 0xFF));
        var oscuro = Color.FromRgb(0x0B, 0x0C, 0x12);
        Func<Color, Color> tenido = a => Color.FromRgb((byte)(0x0B + a.R / 24), (byte)(0x0C + a.G / 40), (byte)(0x12 + a.B / 30));
        p.Texto = Solido(Color.FromRgb(0xEE, 0xF1, 0xFF));
        p.Tenue = Solido(Color.FromRgb(0x8A, 0x90, 0xA8));
        p.TipFondo = Solido(Color.FromArgb(0xF4, 0x12, 0x14, 0x1B));
        // Madera, agua, metal, tierra, lava y hielo: textura sólida (sin opacidad) y sus propios colores.
        if (Materiales.Es(c.Estilo))
        {
            Materiales.Pintar(p, c.Estilo);
            if (c.Borde > 0) p.Grosor = c.Borde;
            return p;
        }
        switch (c.Estilo)
        {
            case "gx":
            case "neon":
            case "aurora":
            case "atardecer":
            case "oceano":
            case "rgb":
            default:
                var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.25, 0.5), SpreadMethod = GradientSpreadMethod.Repeat };
                Color fondo;
                Color[] tramo;
                if (Degradados.TryGetValue(c.Estilo, out tramo))
                {
                    // Degradados con nombre: corren igual que el arcoíris, con su propio fondo apenas teñido.
                    for (int k = 0; k < tramo.Length; k++) g.GradientStops.Add(new GradientStop(tramo[k], k / (double)(tramo.Length - 1)));
                    g.RelativeTransform = flujo;
                    p.Acento = tramo[1];
                    p.Animado = true;
                    fondo = tenido(tramo[1]);
                    p.Resalte = Solido(Alfa(tramo[1], 52));
                }
                else if (c.Estilo == "gx" || c.Estilo == "neon")
                {
                    Color a = c.Estilo == "gx" ? Color.FromRgb(0xFA, 0x1E, 0x4E) : acento;
                    Color b = c.Estilo == "gx" ? Color.FromRgb(0xFF, 0x4F, 0xA8) : Mas(a, 60);
                    g.GradientStops.Add(new GradientStop(a, 0)); g.GradientStops.Add(new GradientStop(b, 0.5)); g.GradientStops.Add(new GradientStop(a, 1));
                    g.Freeze();
                    p.Acento = a;
                    fondo = tenido(a);
                    p.Resalte = Solido(Alfa(a, 60));
                }
                else
                {
                    for (int i = 0; i < Arcoiris.Length; i++) g.GradientStops.Add(new GradientStop(Arcoiris[i], i / (double)(Arcoiris.Length - 1)));
                    g.RelativeTransform = flujo;   // el arcoíris corre moviendo este desplazamiento
                    p.Acento = Colors.White;
                    p.Animado = true;
                    fondo = oscuro;
                    p.Resalte = Solido(Alfa(Colors.White, 34));
                }
                p.Borde = g; p.Separador = g;
                p.Fondo = Solido(Alfa(fondo, 0xF0 * op));
                p.Brillo = true; p.Marcas = true;
                p.TipFondo = Solido(Alfa(fondo, 0xF4));
                break;
            case "oscuro":
                p.Fondo = Solido(Alfa(Color.FromRgb(0x1B, 0x1D, 0x23), 0xF4 * op));
                p.Borde = Solido(Color.FromRgb(0x3A, 0x3E, 0x4A));
                p.Separador = p.Borde;
                p.Grosor = 1;
                p.Acento = acento;
                p.Resalte = Solido(Alfa(acento, 56));
                p.Texto = Solido(Color.FromRgb(0xE8, 0xEA, 0xF0));
                p.TipFondo = Solido(Color.FromArgb(0xF8, 0x1B, 0x1D, 0x23));
                break;
            case "claro":
                p.Fondo = Solido(Alfa(Color.FromRgb(0xF5, 0xF6, 0xF9), 0xF4 * op));
                p.Borde = Solido(Color.FromRgb(0xC8, 0xCC, 0xD6));
                p.Separador = Solido(Color.FromRgb(0xD5, 0xD8, 0xE0));
                p.Grosor = 1;
                p.Acento = acento;
                p.Resalte = Solido(Alfa(acento, 48));
                p.Texto = Solido(Color.FromRgb(0x1D, 0x20, 0x27));
                p.Tenue = Solido(Color.FromRgb(0x6B, 0x70, 0x80));
                p.TipFondo = Solido(Color.FromArgb(0xFA, 0xF5, 0xF6, 0xF9));
                break;
            case "cristal":
            case "cristal_oscuro":
            case "cristal_blanco":
                // Como el vidrio de Muelle: lo de atrás difuminado, un tinte encima, un brillo que cae desde arriba
                // y un filo de luz más fuerte en las esquinas. Sin desenfoque (o con la transparencia de Windows
                // apagada) el tinte es más denso para que se siga leyendo.
                bool real = c.Difuminar && Barra.VidrioPosible && Barra.TransparenciaDeWindows();
                p.Vidrio = real;
                p.Grosor = 1.2;
                p.Acento = acento;
                if (c.Estilo == "cristal_blanco")
                {
                    p.Fondo = Solido(real ? Alfa(Color.FromRgb(0xFA, 0xFB, 0xFD), 205 * op) : Alfa(Color.FromRgb(0xEC, 0xEE, 0xF2), 0xF0 * op));
                    p.Lustre = 70; p.Filo = new byte[] { 210, 70, 55, 150 };
                    p.Borde = Solido(Alfa(Colors.White, 0xE6));
                    p.Separador = Solido(Alfa(acento, 0x90));
                    p.Resalte = Solido(Alfa(acento, 60));
                    p.Texto = Solido(Color.FromRgb(0x1A, 0x1D, 0x26));
                    p.Tenue = Solido(Color.FromRgb(0x5E, 0x64, 0x74));
                    p.TipFondo = Solido(Color.FromArgb(0xF2, 0xF7, 0xF8, 0xFB));
                }
                else if (c.Estilo == "cristal_oscuro")
                {
                    p.Fondo = Solido(real ? Alfa(Color.FromRgb(0x08, 0x08, 0x0C), 190 * op) : Alfa(Color.FromRgb(0x10, 0x11, 0x16), 0xF0 * op));
                    p.Lustre = 28; p.Filo = new byte[] { 200, 70, 50, 150 }; p.ColorFilo = Mas(acento, 30);
                    p.Borde = Solido(Alfa(Mas(acento, 30), 0xB4));
                    p.Separador = Solido(Alfa(acento, 0x70));
                    p.Resalte = Solido(Alfa(acento, 50));
                    p.TipFondo = Solido(Color.FromArgb(0xEE, 0x10, 0x11, 0x16));
                }
                else
                {
                    p.Fondo = Solido(real ? Alfa(Color.FromRgb(0x1C, 0x1C, 0x1E), 82 * op) : Alfa(Color.FromRgb(0x26, 0x29, 0x33), 0xE8 * op));
                    p.Lustre = 38; p.Filo = new byte[] { 150, 40, 30, 105 };
                    p.Borde = Solido(Alfa(Colors.White, 0x70));
                    p.Separador = Solido(Alfa(Colors.White, 0x40));
                    p.Resalte = Solido(Alfa(Colors.White, 40));
                    p.TipFondo = Solido(Color.FromArgb(0xE8, 0x20, 0x24, 0x30));
                }
                break;
        }
        if (c.Borde > 0) p.Grosor = c.Borde;
        return p;
    }

    static Color Hex(uint v) { return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); }
    static readonly Dictionary<string, Color[]> Degradados = new Dictionary<string, Color[]>
    {
        { "aurora",    new[] { Hex(0x00F5A0), Hex(0x00D9F5), Hex(0x7B61FF), Hex(0xE040FB), Hex(0x00F5A0) } },
        { "atardecer", new[] { Hex(0xFF5F6D), Hex(0xFF9A5C), Hex(0xFFC371), Hex(0xFF4FA8), Hex(0xFF5F6D) } },
        { "oceano",    new[] { Hex(0x00C6FF), Hex(0x0072FF), Hex(0x28D7C4), Hex(0x3D5AFE), Hex(0x00C6FF) } },
    };

    public static Geometry Forma(string forma, double x, double y, double w, double h)
    {
        Geometry g;
        if (forma == "redondeada") { double r = Radio(w, h); g = new RectangleGeometry(new Rect(x, y, w, h), r, r); }
        else if (forma == "recta") g = new RectangleGeometry(new Rect(x, y, w, h));
        else g = Chaflan(x, y, w, h, Corte, CorteChico);
        g.Freeze();
        return g;
    }

    // Esquinas como las del dock de Mac: crecen con el grueso de la barra (≈ 30 %), hasta 22 px.
    public static double Radio(double w, double h) { return Math.Max(8, Math.Min(22, Math.Min(w, h) * 0.3)); }

    public static Geometry Chaflan(double x, double y, double w, double h, double grande, double chico)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(x + grande, y), true, true);
            c.LineTo(new Point(x + w - chico, y), true, false);
            c.LineTo(new Point(x + w, y + chico), true, false);
            c.LineTo(new Point(x + w, y + h - grande), true, false);
            c.LineTo(new Point(x + w - grande, y + h), true, false);
            c.LineTo(new Point(x + chico, y + h), true, false);
            c.LineTo(new Point(x, y + h - chico), true, false);
            c.LineTo(new Point(x, y + grande), true, false);
        }
        g.Freeze();
        return g;
    }

    // Fondo y borde. A la izquierda se dibuja en espejo (las esquinas en punta quedan del lado de la pantalla).
    public static void Dibujar(Canvas decor, double w, double h, Config c, Paleta p, bool izq)
    {
        decor.Children.Clear();
        if (w < 30 || h < 30) return;
        double i = Barra.Hueco, cw = w - 2 * i, ch = h - 2 * i;
        var forma = Forma(c.Forma, i, i, cw, ch);
        Materiales.Adornar(decor, i, cw, ch, c);
        if (p.Filo != null)
        {
            DibujarCristal(decor, forma, w, h, c, p, izq);
            decor.RenderTransform = izq ? new ScaleTransform(-1, 1, w / 2, 0) : null;
            return;
        }
        decor.Children.Add(new Trazo { Data = forma, Fill = p.Fondo });
        if (p.Brillo)
        {
            // Brillo: tres trazos del mismo borde, del más ancho y tenue al más fino y fuerte (más barato que un desenfoque).
            double k = c.Borde > 0 ? c.Borde / 2 : 1;
            decor.Children.Add(new Trazo { Data = forma, Stroke = p.Borde, StrokeThickness = 8 * k, Opacity = 0.12 });
            decor.Children.Add(new Trazo { Data = forma, Stroke = p.Borde, StrokeThickness = 4.5 * k, Opacity = 0.3 });
            decor.Children.Add(new Trazo { Data = forma, Stroke = p.Borde, StrokeThickness = 2 * k });
        }
        else decor.Children.Add(new Trazo { Data = forma, Stroke = p.Borde, StrokeThickness = p.Grosor });
        if (p.Marcas && c.Forma == "punta")
        {
            // Tramos gruesos junto a los cortes grandes y una marca a media altura, del lado de afuera.
            var marcas = new StreamGeometry();
            using (var g = marcas.Open())
            {
                g.BeginFigure(new Point(i + Corte + 4, i), false, false); g.LineTo(new Point(i + Corte + 34, i), true, false);
                g.BeginFigure(new Point(i + cw - Corte - 34, i + ch), false, false); g.LineTo(new Point(i + cw - Corte - 4, i + ch), true, false);
                g.BeginFigure(new Point(i, i + ch / 2 - 22), false, false); g.LineTo(new Point(i, i + ch / 2 + 22), true, false);
            }
            marcas.Freeze();
            decor.Children.Add(new Trazo { Data = marcas, Stroke = p.Borde, StrokeThickness = 5, StrokeEndLineCap = PenLineCap.Flat });
        }
        decor.RenderTransform = izq ? new ScaleTransform(-1, 1, w / 2, 0) : null;
    }

    // Sombra suave, el tinte, el brillo que cae desde arriba de la pantalla y el filo de luz con degradado.
    static void DibujarCristal(System.Windows.Controls.Canvas decor, Geometry forma, double w, double h, Config c, Paleta p, bool izq)
    {
        decor.Children.Add(new Trazo { Data = forma, Stroke = new SolidColorBrush(Color.FromArgb(0xFF, 0, 0, 0)), StrokeThickness = 7, Opacity = 0.07 });
        decor.Children.Add(new Trazo { Data = forma, Stroke = new SolidColorBrush(Color.FromArgb(0xFF, 0, 0, 0)), StrokeThickness = 3.5, Opacity = 0.12 });
        decor.Children.Add(new Trazo { Data = forma, Fill = p.Fondo });
        // "Arriba" de la pantalla, en el espacio de la barra que se arma vertical (las de arriba y abajo se giran).
        Point de = new Point(0, 0), a = new Point(0, 1);
        if (c.Lado == "arriba") { de = new Point(1, 0); a = new Point(0, 0); }
        else if (c.Lado == "abajo") { de = new Point(0, 0); a = new Point(1, 0); }
        bool hor = c.Lado == "arriba" || c.Lado == "abajo";
        var lustre = new LinearGradientBrush { StartPoint = de, EndPoint = a };
        lustre.GradientStops.Add(new GradientStop(Color.FromArgb(p.Lustre, 255, 255, 255), 0));
        // En las barras verticales (largas) el brillo solo cubre la parte de arriba, como en Muelle.
        lustre.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), hor ? 0.55 : Math.Min(0.55, 160 / Math.Max(1, h))));
        lustre.Freeze();
        decor.Children.Add(new Trazo { Data = forma, Fill = lustre });
        var filo = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1), ColorInterpolationMode = ColorInterpolationMode.ScRgbLinearInterpolation };
        double[] en = { 0, 0.35, 0.65, 1 };
        for (int k = 0; k < 4; k++) filo.GradientStops.Add(new GradientStop(Color.FromArgb(p.Filo[k], p.ColorFilo.R, p.ColorFilo.G, p.ColorFilo.B), en[k]));
        filo.Freeze();
        decor.Children.Add(new Trazo { Data = forma, Stroke = filo, StrokeThickness = p.Grosor });
    }

    public static ToolTip Globo(string texto, Paleta p, string lado)
    {
        var pm = lado == "izquierda" ? PlacementMode.Right : lado == "arriba" ? PlacementMode.Bottom : lado == "abajo" ? PlacementMode.Top : PlacementMode.Left;
        return new ToolTip
        {
            Content = texto, Placement = pm,
            HorizontalOffset = lado == "izquierda" ? 8 : lado == "derecha" ? -8 : 0, VerticalOffset = lado == "arriba" ? 8 : lado == "abajo" ? -8 : 0,
            Background = p.TipFondo, Foreground = p.Texto, BorderBrush = p.Borde, BorderThickness = new Thickness(0, 0, 0, 2),
            Padding = new Thickness(10, 5, 10, 5), FontFamily = new FontFamily("Segoe UI Semibold"), FontSize = 13
        };
    }

    // Si una app no tiene ícono: un cuadro con su inicial.
    public static ImageSource Letra(string nombre, Paleta p)
    {
        string l = string.IsNullOrEmpty(nombre) ? "?" : nombre.Substring(0, 1).ToUpperInvariant();
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Alfa(p.Acento == Colors.White ? Color.FromRgb(0x5A, 0x6B, 0xFF) : p.Acento, 0xD0)), null, new Rect(0, 0, 64, 64), 14, 14);
            var ft = new FormattedText(l, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 34, Brushes.White, 1.0);
            dc.DrawText(ft, new Point(32 - ft.Width / 2, 32 - ft.Height / 2));
        }
        var di = new DrawingImage(g);
        di.Freeze();
        return di;
    }

    // Una carpeta al estilo de Lateral: la pestaña de atrás más oscura y el frente con las esquinas en punta,
    // todo del color de acento (si es blanco o muy oscuro, un azul violeta).
    public static ImageSource Carpeta(Color acento)
    {
        double l = (0.299 * acento.R + 0.587 * acento.G + 0.114 * acento.B) / 255;
        if (l > 0.92 || l < 0.18) acento = Color.FromRgb(0x5A, 0x6B, 0xFF);
        Func<Color, double, Color> hacia = (c, t) => Color.FromRgb((byte)(acento.R + (c.R - acento.R) * t), (byte)(acento.G + (c.G - acento.G) * t), (byte)(acento.B + (c.B - acento.B) * t));
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            // Atrás, con su pestaña.
            var atras = new StreamGeometry();
            using (var s = atras.Open())
            {
                s.BeginFigure(new Point(6, 18), true, true);
                s.LineTo(new Point(11, 12), true, false);
                s.LineTo(new Point(25, 12), true, false);
                s.LineTo(new Point(30, 17), true, false);
                s.LineTo(new Point(55, 17), true, false);
                s.LineTo(new Point(58, 20), true, false);
                s.LineTo(new Point(58, 46), true, false);
                s.LineTo(new Point(6, 46), true, false);
            }
            dc.DrawGeometry(new SolidColorBrush(hacia(Colors.Black, 0.45)), null, atras);
            // Una hoja asomándose.
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xE6, 0xF4, 0xF6, 0xFA)), null, new Rect(11, 20, 42, 14));
            // El frente, con la luz arriba.
            var frente = Chaflan(4, 25, 56, 29, 9, 4);
            var luz = new LinearGradientBrush(hacia(Colors.White, 0.28), hacia(Colors.Black, 0.12), 90);
            dc.DrawGeometry(luz, new Pen(new SolidColorBrush(hacia(Colors.Black, 0.3)), 0.8), frente);
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF)), 1.2), new Point(13.5, 26.2), new Point(59, 26.2));
            // Una rayita, como la del acento en Ajustes.
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)), null, new Rect(12, 46, 12, 2.4));
        }
        var di = new DrawingImage(g);
        di.Freeze();
        return di;
    }

    // Una papelera en punta del color de acento; llena, con hojas asomándose.
    public static ImageSource Papelera(Color acento, bool llena)
    {
        double l = (0.299 * acento.R + 0.587 * acento.G + 0.114 * acento.B) / 255;
        if (l > 0.92 || l < 0.18) acento = Color.FromRgb(0x5A, 0x6B, 0xFF);
        Func<Color, double, Color> hacia = (c, t) => Color.FromRgb((byte)(acento.R + (c.R - acento.R) * t), (byte)(acento.G + (c.G - acento.G) * t), (byte)(acento.B + (c.B - acento.B) * t));
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            if (llena)
            {
                var hoja = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xFA));
                var borde = new Pen(new SolidColorBrush(Color.FromArgb(0x60, 0, 0, 0)), 0.6);
                dc.PushTransform(new RotateTransform(-14, 24, 18)); dc.DrawRectangle(hoja, borde, new Rect(15, 8, 18, 20)); dc.Pop();
                dc.PushTransform(new RotateTransform(11, 40, 18)); dc.DrawRectangle(hoja, borde, new Rect(31, 6, 17, 21)); dc.Pop();
            }
            // La tapa, con su asa.
            var tapa = new SolidColorBrush(hacia(Colors.Black, 0.35));
            dc.DrawRectangle(tapa, null, new Rect(26, 11, 12, 4));
            dc.DrawGeometry(tapa, null, Chaflan(9, 15, 46, 7, 3, 3));
            // El cuerpo se angosta hacia abajo; esquinas en punta.
            var cuerpo = new StreamGeometry();
            using (var c = cuerpo.Open())
            {
                c.BeginFigure(new Point(13, 24), true, true);
                c.LineTo(new Point(51, 24), true, false);
                c.LineTo(new Point(47, 52), true, false);
                c.LineTo(new Point(42, 57), true, false);
                c.LineTo(new Point(17, 57), true, false);
            }
            dc.DrawGeometry(new LinearGradientBrush(hacia(Colors.White, 0.28), hacia(Colors.Black, 0.15), 90), new Pen(new SolidColorBrush(hacia(Colors.Black, 0.3)), 0.8), cuerpo);
            var raya = new Pen(new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)), 2.2);
            dc.DrawLine(raya, new Point(23, 30), new Point(24, 50));
            dc.DrawLine(raya, new Point(32, 30), new Point(32, 50));
            dc.DrawLine(raya, new Point(41, 30), new Point(40, 50));
        }
        var di = new DrawingImage(g);
        di.Freeze();
        return di;
    }

    // ---------------------------------------------------------------- el ícono del programa (lateral.ico)
    public static BitmapSource DibujoIcono(int px)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(px / 256.0, px / 256.0));
            var forma = Chaflan(72, 12, 112, 232, 34, 14);
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            for (int i = 0; i < Arcoiris.Length; i++) g.GradientStops.Add(new GradientStop(Arcoiris[i], i / (double)(Arcoiris.Length - 1)));
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(0x0B, 0x0C, 0x12)), new Pen(g, px <= 32 ? 22 : 14), forma);
            var cuadros = new[] { Color.FromRgb(0xFF, 0x2D, 0x55), Color.FromRgb(0x30, 0xE0, 0x6A), Color.FromRgb(0x20, 0xD5, 0xFF) };
            for (int k = 0; k < 3; k++)
                dc.DrawRoundedRectangle(new SolidColorBrush(cuadros[k]), null, new Rect(100, 46 + k * 60, 56, 46), 10, 10);
            dc.Pop();
        }
        var r = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
        r.Render(dv);
        r.Freeze();
        return r;
    }

    // Un .ico con imágenes PNG de 16, 24, 32, 48 y 256 px.
    public static void HacerIcono(string ruta)
    {
        var tams = new[] { 16, 24, 32, 48, 256 };
        var datos = new List<byte[]>();
        foreach (var t in tams)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(DibujoIcono(t)));
            using (var ms = new MemoryStream()) { enc.Save(ms); datos.Add(ms.ToArray()); }
        }
        using (var f = new BinaryWriter(File.Create(ruta)))
        {
            f.Write((short)0); f.Write((short)1); f.Write((short)tams.Length);
            int offset = 6 + 16 * tams.Length;
            for (int i = 0; i < tams.Length; i++)
            {
                f.Write((byte)(tams[i] >= 256 ? 0 : tams[i])); f.Write((byte)(tams[i] >= 256 ? 0 : tams[i]));
                f.Write((byte)0); f.Write((byte)0); f.Write((short)1); f.Write((short)32);
                f.Write(datos[i].Length); f.Write(offset);
                offset += datos[i].Length;
            }
            foreach (var d in datos) f.Write(d);
        }
    }
}

// ======================================================================= un cuadro para escribir un texto
static class Pedir
{
    public static string Texto(string titulo, string pregunta, string valor)
    {
        var w = new Window
        {
            Title = titulo, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = new SolidColorBrush(Color.FromRgb(0x17, 0x19, 0x20)), Topmost = true, ShowInTaskbar = false
        };
        var sp = new StackPanel { Margin = new Thickness(18), Width = 320 };
        sp.Children.Add(new TextBlock { Text = pregunta, Foreground = Brushes.White, FontSize = 13, Margin = new Thickness(0, 0, 0, 8) });
        var tb = new TextBox { Text = valor, FontSize = 14, Padding = new Thickness(4) };
        sp.Children.Add(tb);
        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var ok = new Button { Content = T.X("Aceptar", "OK"), IsDefault = true, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3) };
        var no = new Button { Content = T.X("Cancelar", "Cancel"), IsCancel = true, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(8, 0, 0, 0) };
        string res = null;
        ok.Click += (s, e) => { res = tb.Text; w.Close(); };
        botones.Children.Add(ok); botones.Children.Add(no);
        sp.Children.Add(botones);
        w.Content = sp;
        w.Loaded += (s, e) => { w.Activate(); tb.Focus(); tb.SelectAll(); };
        w.ShowDialog();
        return res;
    }
}

// ======================================================================= Win32
static partial class Win
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int cb; public RECT mon, work; public uint flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
        public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplaySettings(string dispositivo, int modo, ref DEVMODE dm);
    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public int uCallbackMessage, uEdge; public RECT rc; public IntPtr lParam; }
    public delegate bool MonitorProc(IntPtr h, IntPtr dc, ref RECT r, IntPtr d);
    public delegate void WinEventProc(IntPtr gancho, uint ev, IntPtr hwnd, int obj, int hijo, uint hilo, uint tiempo);
    public static WinEventProc ganchoProc;   // se guarda para que el recolector no lo borre
    public static IntPtr gancho;

    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr despues, int x, int y, int w, int alto, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, uint f);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX mi);
    [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint hilo, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(int msg, ref APPBARDATA d);
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int estado);
    [DllImport("psapi.dll")] public static extern bool EmptyWorkingSet(IntPtr proceso);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr proceso, out long creado, out long salio, out long kernel, out long usuario);

    // El tiempo de procesador que lleva gastado Lateral, en unidades de 100 ns.
    public static long CpuDelProceso()
    {
        long c, s, k, u;
        return GetProcessTimes(GetCurrentProcess(), out c, out s, out k, out u) ? k + u : 0;
    }
}
