// Lateral: la barra superior. Si se esconde la barra de tareas de Windows también se van su reloj y sus íconos:
// esta barra los trae de vuelta arriba, con el estilo de Lateral. A la izquierda, la app que tienes enfrente;
// a la derecha, la música que suena, la red, el volumen, la batería (si hay) y la fecha y la hora.
// Reserva su espacio (las ventanas maximizadas no la tapan) y se quita sola con los juegos en pantalla completa.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class BarraSuperior : Window
{
    public static BarraSuperior Actual;
    // Flotante: la isla va dentro del mismo alto, con aire a los lados y arriba/abajo (no crece).
    const double MargenIsla = 6, AireIsla = 3;
    double AltoBarra { get { return Math.Max(22, Math.Min(44, Cfg.CenitAlto)); } }
    double AltoTotal { get { return AltoBarra; } }
    bool reservando = true, escondida;
    readonly DispatcherTimer tEsconder = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
    Grid capas;
    // Cada letra con su tamaño y grueso de siempre (para el tamaño y las negritas que se elijan).
    readonly List<Tuple<TextBlock, double, FontWeight, bool>> letras = new List<Tuple<TextBlock, double, FontWeight, bool>>();
    public bool Escondida { get { return escondida; } }
    public void ArrancarRelojes() { tSistema.Start(); tRecursos.Start(); }   // la prueba de CPU
    public bool Forma()
    {
        return fondo.CornerRadius.TopLeft == Cfg.CenitRadio && fondo.Effect != null && capas.Clip != null && relojT.FontWeight == FontWeights.Bold
            && Math.Abs(relojT.FontSize - 12.5 * Cfg.CenitLetra / 12.0) < 0.01 && linea.Visibility == Visibility.Collapsed && AltoTotal == Cfg.CenitAlto;
    }
    public bool FormaNormal()
    {
        return fondo.CornerRadius.TopLeft == 0 && fondo.Effect == null && capas.Clip == null && relojT.FontWeight == FontWeights.SemiBold && Math.Abs(relojT.FontSize - 12.5) < 0.01
            && linea.Visibility == Visibility.Visible && AltoTotal == 30;
    }

    readonly Barra dueño;
    readonly bool prueba;
    IntPtr hwnd;
    int msgAppBar;
    double escala = 1;
    bool enPantallaCompleta;
    VidrioSuelto vidrio;

    Border fondo, linea;
    StackPanel pIzq, pCentro, pDer, appPieza;
    Image appIcono;
    TextBlock appNombre;
    Border musica, ocultos, salida, red, vol, bat, reloj;
    TextBlock musicaTexto, musicaPausa, ocultosG, salidaG, redG, volG, batG, batT, relojT;
    // Lo que gasta la PC: CPU, RAM, GPU, VRAM, red y disco (en ese orden).
    Border recursos;
    readonly FrameworkElement[] recPartes = new FrameworkElement[6];
    readonly TextBlock[] recValores = new TextBlock[6], recNombres = new TextBlock[6];
    readonly DispatcherTimer tRecursos = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    public const int EsperaGpu = 20000;
    static readonly Stopwatch desdeArranque = Stopwatch.StartNew();
    bool leyendoRecursos;
    readonly DispatcherTimer tReloj = new DispatcherTimer(), tSistema = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
    int vueltas;
    static readonly Dictionary<string, KeyValuePair<string, ImageSource>> apps = new Dictionary<string, KeyValuePair<string, ImageSource>>(StringComparer.OrdinalIgnoreCase);

    Config Cfg { get { return dueño.Cfg; } }
    Paleta palCenit;
    Paleta Pal { get { return palCenit ?? dueño.Pal; } }
    public Color ColorDeFondo { get { var s = fondo.Background as SolidColorBrush; return s != null ? s.Color : Colors.Transparent; } }
    public Brush PincelTexto { get { return appNombre.Foreground; } }

    // Para las pruebas.
    public string TextoReloj { get { return relojT.Text; } }
    public string TextoApp { get { return appNombre.Text; } }
    public string TextoRecurso(int i) { return recValores[i].Text; }
    public bool Ve(string que)
    {
        int ir = Array.IndexOf(new[] { "cpu", "ram", "gpu", "vram", "vel", "disco" }, que);
        if (ir >= 0) return recursos.Visibility == Visibility.Visible && recPartes[ir].Visibility == Visibility.Visible;
        if (que == "recursos") return recursos.Visibility == Visibility.Visible;
        FrameworkElement e = que == "app" ? (FrameworkElement)appNombre : que == "musica" ? musica : que == "ocultos" ? ocultos : que == "portapapeles" ? portapapeles : que == "salida" ? salida : que == "red" ? red : que == "volumen" ? vol : que == "bateria" ? bat : reloj;
        return e.Visibility == Visibility.Visible;
    }

    // La abre, la cierra o la actualiza según los ajustes de la barra 1.
    public static void Sincronizar(Barra principal)
    {
        Barra.Log("barra superior: sincronizar (superior=" + principal.Cfg.Superior + ", abierta=" + (Actual != null) + ")");
        if (principal.Cfg.Superior && Actual == null) { var s = new BarraSuperior(principal, false); s.Show(); }
        else if (!principal.Cfg.Superior && Actual != null) Actual.Close();
        else if (Actual != null) Actual.Aplicar();
    }

    public BarraSuperior(Barra dueño, bool prueba)
    {
        this.dueño = dueño;
        this.prueba = prueba;
        if (!prueba) Actual = this;
        Title = "Lateral";
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false; Topmost = true; ShowActivated = false;
        Left = -10000; Top = -10000; Width = 1200; Height = AltoBarra;
        TextElement.SetFontFamily(this, new FontFamily("Segoe UI"));
        Construir();

        SourceInitialized += (s, e) =>
        {
            hwnd = new WindowInteropHelper(this).Handle;
            Win.SetWindowLong(hwnd, -20, Win.GetWindowLong(hwnd, -20) | 0x08000000 | 0x00000080);   // NOACTIVATE | TOOLWINDOW
            var src = HwndSource.FromHwnd(hwnd);
            escala = src.CompositionTarget.TransformToDevice.M11;
            if (prueba) return;
            src.AddHook(Mensajes);
            EscucharPortapapeles();
            msgAppBar = Win.RegisterWindowMessage("LateralBarraSuperior");
            var d = Datos();
            d.uCallbackMessage = msgAppBar;
            Win.SHAppBarMessage(0 /* ABM_NEW */, ref d);
            Colocar();
            Barra.Log("barra superior: lista en la pantalla");
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += AlCambiarPantallas;
            NetworkChange.NetworkAddressChanged += AlCambiarRed;
            NetworkChange.NetworkAvailabilityChanged += AlCambiarRed;
            // Windows avisa cuando cambia el volumen, la salida de audio o la corriente: no hace falta preguntar cada segundo.
            Microsoft.Win32.SystemEvents.PowerModeChanged += AlCambiarCorriente;
            AvisosDeAudio.Volumen += AlCambiarVolumen;
            AvisosDeAudio.Salida += AlCambiarSalida;
            if (!AvisosDeAudio.Empezar()) Barra.Log("barra superior: sin avisos de audio, se pregunta cada 1.5 s");
        };
        Loaded += (s, e) =>
        {
            Aplicar();
            tReloj.Tick += (o, a) => PonerHora();
            tSistema.Tick += (o, a) =>
            {
                vueltas++;
                // Con los avisos de Windows andando solo se repasa todo cada 30 s, por si alguno se perdió.
                bool avisos = AvisosDeAudio.Activos;
                if (!avisos) PonerVolumen();
                if (!avisos && vueltas % 4 == 0) PonerSalida();
                if (vueltas % 20 == 0) { PonerRed(); PonerBateria(); if (avisos) { PonerVolumen(); PonerSalida(); } }
                if (Cfg.SupMusica && vueltas % 2 == 0) PonerMusica();
            };
            PonerHora(); PonerVolumen(); PonerRed(); PonerBateria(); PonerSalida(); AlCambiarVentana();
            if (Cfg.SupMusica) PonerMusica();
            tRecursos.Tick += (o, a) => PonerRecursos();
            PonerRecursos();
            if (!prueba) { tSistema.Start(); tRecursos.Start(); }
            Barra.Log("barra superior abierta");
        };
        Closed += (s, e) =>
        {
            tReloj.Stop(); tSistema.Stop(); tRecursos.Stop(); tEsconder.Stop();
            DejarPortapapeles();
            if (vidrio != null) vidrio.Quitar();
            if (Actual == this) Actual = null;
            if (prueba) return;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= AlCambiarPantallas;
            NetworkChange.NetworkAddressChanged -= AlCambiarRed;
            NetworkChange.NetworkAvailabilityChanged -= AlCambiarRed;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= AlCambiarCorriente;
            AvisosDeAudio.Volumen -= AlCambiarVolumen;
            AvisosDeAudio.Salida -= AlCambiarSalida;
            AvisosDeAudio.Terminar();
            var d = Datos();
            Win.SHAppBarMessage(1 /* ABM_REMOVE */, ref d);
        };
        // Esconderse sola: queda una franja de 2 px arriba; sale al llegar con el mouse.
        MouseEnter += (s, e) => { tEsconder.Stop(); if (Cfg.CenitEsconder && escondida) { escondida = false; if (!prueba) Colocar(); AlVolverAVerse(); } };
        MouseLeave += (s, e) => { if (Cfg.CenitEsconder && !escondida) tEsconder.Start(); };
        tEsconder.Tick += (s, e) => { tEsconder.Stop(); if (Cfg.CenitEsconder && !IsMouseOver && !ClipAbierto) { escondida = true; if (!prueba) Colocar(); } };
        MouseRightButtonUp += (s, e) =>
        {
            e.Handled = true;
            dueño.Menu(new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(T.X("Ajustes de Cenit…", "Cenit settings…"), () => { dueño.AbrirAjustes(); if (Barra.Ajustes != null) Barra.Ajustes.IrA("cenit"); }),
                new KeyValuePair<string, Action>(Cfg.CenitEsconder ? T.X("✓ Esconderse sola", "✓ Auto-hide") : T.X("Esconderse sola", "Auto-hide"), () => { Cfg.CenitEsconder = !Cfg.CenitEsconder; dueño.CambiarAjustes(); }),
                new KeyValuePair<string, Action>(null, null),
                // Apagarla la quita del todo: se vuelve a encender en Ajustes → Cenit → Mostrar Cenit.
                new KeyValuePair<string, Action>(T.X("Apagar Cenit (se enciende en Ajustes)", "Turn off Cenit (turn on in Settings)"), () => { Cfg.Superior = false; dueño.CambiarAjustes(); })
            });
        };
    }

    // ---------------------------------------------------------------- lo que se ve
    void Construir()
    {
        appIcono = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(appIcono, BitmapScalingMode.HighQuality);
        appNombre = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 };
        appPieza = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        appPieza.Children.Add(appIcono);
        appPieza.Children.Add(appNombre);
        // Tres lugares; cada parte va en el que se eligió en Ajustes > Cenit.
        pIzq = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(10, 0, 0, 0) };
        pCentro = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        pDer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0) };
        // Música: lo que suena; clic en el texto pausa o sigue, la flecha pasa a la siguiente.
        musicaTexto = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 280 };
        musicaPausa = Glifo("");
        var siguiente = Glifo("");
        siguiente.Margin = new Thickness(8, 0, 0, 0);
        siguiente.Cursor = Cursors.Hand;
        siguiente.MouseLeftButtonUp += (s, e) => { e.Handled = true; Musica.Siguiente(); Dispatcher.BeginInvoke((Action)PonerMusica, DispatcherPriority.Background); };
        var nota = Glifo("");
        nota.Margin = new Thickness(0, 0, 7, 0);
        var mp = new StackPanel { Orientation = Orientation.Horizontal };
        mp.Children.Add(nota); mp.Children.Add(musicaTexto); mp.Children.Add(new Border { Width = 8 }); mp.Children.Add(musicaPausa); mp.Children.Add(siguiente);
        musica = Pieza(mp, () => { Musica.PausarOSeguir(); Despues(300, PonerMusica); });
        musica.Margin = new Thickness(2, 3, 10, 3);

        // Lo que gasta la PC. Clic: el Administrador de tareas.
        var rp = new StackPanel { Orientation = Orientation.Horizontal };
        string[] nombres = { "CPU", "RAM", "GPU", "VRAM", "", "C:" };
        double[] anchos = { 30, 62, 30, 62, 140, 44 };
        for (int i = 0; i < 6; i++)
        {
            recNombres[i] = new TextBlock { Text = nombres[i], FontSize = 10.5, FontWeight = FontWeights.SemiBold, Opacity = 0.6, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            recValores[i] = new TextBlock { Text = "–", FontSize = 12, MinWidth = anchos[i], VerticalAlignment = VerticalAlignment.Center };
            var parte = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(i == 0 ? 0 : 10, 0, 0, 0) };
            if (nombres[i].Length > 0) parte.Children.Add(recNombres[i]);
            parte.Children.Add(recValores[i]);
            recPartes[i] = parte;
            rp.Children.Add(parte);
        }
        recursos = Pieza(rp, () => { try { Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); } catch { } });
        recursos.Margin = new Thickness(2, 3, 8, 3);

        // Los íconos ocultos de la bandeja (Discord, Steam…): abre el panel de Windows con la flecha "^".
        ocultosG = Glifo("\uE70D");
        ocultos = Pieza(ocultosG, AbrirOcultos);
        ConstruirPortapapeles();
        ocultos.ToolTip = T.X("Íconos ocultos (Discord, Steam…)", "Hidden icons (Discord, Steam…)");
        // La salida de audio: un clic pasa de los audífonos al altavoz (y al revés); clic derecho, la lista.
        salidaG = Glifo("\uE7F5");
        salida = Pieza(salidaG, CambiarSalida);
        salida.MouseRightButtonUp += (s, e) => { e.Handled = true; MenuSalidas(); };
        redG = Glifo("");
        red = Pieza(redG, () => Especial.TeclaWindows(0x41 /* A: ajustes rápidos */));
        volG = Glifo("");
        vol = Pieza(volG, () => Especial.TeclaWindows(0x41));
        vol.MouseWheel += (s, e) => { e.Handled = true; Volumen.Cambiar(e.Delta > 0 ? 0.02f : -0.02f); PonerVolumen(); };
        batG = Glifo("");
        batT = new TextBlock { FontSize = 12, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var bp = new StackPanel { Orientation = Orientation.Horizontal };
        bp.Children.Add(batG); bp.Children.Add(batT);
        bat = Pieza(bp, () => Especial.TeclaWindows(0x41));
        relojT = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        reloj = Pieza(relojT, () => Especial.TeclaWindows(0x4E /* N: calendario y notificaciones */));
        reloj.Margin = new Thickness(6, 3, 0, 3);
        Acomodar(null);

        var fila = new Grid();
        fila.Children.Add(pIzq);
        fila.Children.Add(pCentro);
        fila.Children.Add(pDer);
        linea = new Border { Height = 1.5, VerticalAlignment = VerticalAlignment.Bottom };
        capas = new Grid();
        capas.Children.Add(fila);
        capas.Children.Add(linea);
        capas.SizeChanged += (s, e) => Recortar();
        fondo = new Border { Child = capas };
        Content = fondo;
        Recoger(fondo);
    }

    // Anota cada letra (y si es un ícono) para poder cambiarles el tamaño y el grueso.
    void Recoger(DependencyObject o)
    {
        foreach (var h in LogicalTreeHelper.GetChildren(o))
        {
            var t = h as TextBlock;
            if (t != null) letras.Add(Tuple.Create(t, t.FontSize, t.FontWeight, t.ReadLocalValue(TextBlock.FontFamilyProperty) != DependencyProperty.UnsetValue));
            var d = h as DependencyObject;
            if (d != null) Recoger(d);
        }
    }

    // Flotante: lo de adentro (la línea) se recorta con las mismas esquinas.
    void Recortar()
    {
        double r = Cfg.CenitIsla ? Cfg.CenitRadio : 0;
        capas.Clip = r > 0 ? new RectangleGeometry(new Rect(capas.RenderSize), r, r) : null;
    }

    // Reparte las partes en izquierda, centro y derecha, siempre en el mismo orden.
    void Acomodar(Config c)
    {
        foreach (var p in new[] { pIzq, pCentro, pDer }) p.Children.Clear();
        var partes = new List<KeyValuePair<string, UIElement[]>>
        {
            new KeyValuePair<string, UIElement[]>(c == null ? "izquierda" : c.LugarApp, new UIElement[] { appPieza }),
            new KeyValuePair<string, UIElement[]>(c == null ? "derecha" : c.LugarUso, new UIElement[] { recursos }),
            new KeyValuePair<string, UIElement[]>(c == null ? "derecha" : c.LugarMusica, new UIElement[] { musica }),
            new KeyValuePair<string, UIElement[]>(c == null ? "derecha" : c.LugarBandeja, new UIElement[] { portapapeles, ocultos, salida, red, vol, bat }),
            new KeyValuePair<string, UIElement[]>(c == null ? "derecha" : c.LugarReloj, new UIElement[] { reloj })
        };
        foreach (var p in partes)
        {
            var panel = p.Key == "izquierda" ? pIzq : p.Key == "centro" ? pCentro : pDer;
            foreach (var e in p.Value) panel.Children.Add(e);
        }
    }

    // Para las pruebas: en qué lugar quedó una parte.
    public string LugarDe(string que)
    {
        UIElement e = que == "app" ? appPieza : que == "uso" ? recursos : que == "musica" ? musica : que == "bandeja" ? (UIElement)red : reloj;
        return pIzq.Children.Contains(e) ? "izquierda" : pCentro.Children.Contains(e) ? "centro" : "derecha";
    }

    // Las letras: el color elegido o, en automático, claras u oscuras según el fondo (si el fondo tapa lo de atrás).
    public static Brush LetrasPara(Color fondo, Paleta pal, string elegido)
    {
        if (!string.IsNullOrEmpty(elegido)) return new SolidColorBrush(Estilos.ColorDe(elegido, Colors.White));
        if (fondo.A < 0x70) return pal.Texto;
        double luz = (0.299 * fondo.R + 0.587 * fondo.G + 0.114 * fondo.B) / 255;
        return new SolidColorBrush(luz > 0.6 ? Color.FromRgb(0x1A, 0x1D, 0x26) : Color.FromRgb(0xEE, 0xF1, 0xFF));
    }

    TextBlock Glifo(string g)
    {
        return new TextBlock { Text = g, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
    }

    Border Pieza(UIElement hijo, Action clic)
    {
        var b = new Border { Child = hijo, Padding = new Thickness(9, 0, 9, 0), Margin = new Thickness(1, 3, 1, 3), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        b.MouseEnter += (s, e) => b.Background = Pal.Resalte;
        b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
        b.MouseLeftButtonUp += (s, e) => { if (e.Handled) return; e.Handled = true; clic(); };
        return b;
    }

    // Colores del estilo y piezas encendidas o apagadas según los ajustes.
    public void Aplicar()
    {
        // Sus propios colores (Ajustes > Cenit > Colores) o los de la barra 1.
        var pal = dueño.Pal;
        string estilo = Cfg.CenitEstilo == "barra" ? Cfg.Estilo : Cfg.CenitEstilo;
        if (Cfg.CenitEstilo != "barra" || Cfg.CenitLinea != "")
        {
            var cc = Cfg.Copia();
            if (Cfg.CenitEstilo != "barra") { cc.Estilo = Cfg.CenitEstilo; cc.Opacidad = 100; }
            if (Cfg.CenitLinea != "") cc.Acento = Cfg.CenitLinea;
            pal = Estilos.Hacer(cc, new TranslateTransform());
        }
        palCenit = pal;
        // El tinte del estilo (en los cristales va encima del difuminado, como en las barras).
        var sf = pal.Fondo as SolidColorBrush;
        Color fc = sf != null ? sf.Color : Color.FromArgb(0xF0, 0x10, 0x11, 0x16);
        if (Cfg.CenitFondo != "")
        {
            var cu = Estilos.ColorDe(Cfg.CenitFondo, fc);
            fc = Color.FromArgb(pal.Vidrio ? (byte)0xA0 : (byte)0xF0, cu.R, cu.G, cu.B);
        }
        fc = Color.FromArgb((byte)Math.Round(fc.A * (1 - Cfg.CenitTransparencia / 100.0)), fc.R, fc.G, fc.B);
        Brush texto = LetrasPara(fc, pal, Cfg.CenitTexto);
        fondo.Background = new SolidColorBrush(fc);
        // Flotante ("isla"): separada de las orillas, con esquinas y sombra.
        bool isla = Cfg.CenitIsla;
        fondo.Margin = isla ? new Thickness(MargenIsla, AireIsla, MargenIsla, AireIsla) : new Thickness(0);
        fondo.CornerRadius = new CornerRadius(isla ? Cfg.CenitRadio : 0);
        fondo.Effect = isla ? new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 5, ShadowDepth = 1, Direction = 270, Opacity = 0.3 } : null;
        Recortar();
        // La letra: tipo, tamaño (12 = el de siempre) y negritas.
        TextElement.SetFontFamily(this, new FontFamily(Cfg.CenitFuente + ", Segoe UI"));
        double f = Math.Max(10, Math.Min(16, Cfg.CenitLetra)) / 12.0;
        foreach (var l in letras)
        {
            l.Item1.FontSize = l.Item2 * f;
            if (!l.Item4) l.Item1.FontWeight = Cfg.CenitNegritas ? FontWeights.Bold : l.Item3;
        }
        // La línea: grosor (0 = sin línea), arriba o abajo.
        linea.Height = Math.Max(1, Cfg.CenitLineaGrosor);
        linea.Visibility = Cfg.CenitLineaGrosor > 0 ? Visibility.Visible : Visibility.Collapsed;
        linea.VerticalAlignment = Cfg.CenitLineaLugar == "arriba" ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        if (!Cfg.CenitEsconder) { escondida = false; tEsconder.Stop(); }
        else if (!IsMouseOver) escondida = true;
        if (estilo == "rgb" && Cfg.CenitLinea == "")
        {
            var arcoiris = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            var tonos = new[] { "#FF3B3B", "#FFB13B", "#F5FF3B", "#3BFF6E", "#3BD8FF", "#5A6BFF", "#C23BFF", "#FF3B9D" };
            for (int i = 0; i < tonos.Length; i++) arcoiris.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(tonos[i]), i / (double)(tonos.Length - 1)));
            linea.Background = arcoiris;
        }
        else linea.Background = new SolidColorBrush(Color.FromArgb(0xC0, pal.Acento.R, pal.Acento.G, pal.Acento.B));
        foreach (var t in new[] { appNombre, musicaTexto, musicaPausa, portapapelesG, ocultosG, salidaG, redG, volG, batG, batT, relojT }) t.Foreground = texto;
        foreach (var t in ((StackPanel)((Border)musica).Child).Children.OfType<TextBlock>()) t.Foreground = texto;
        foreach (var t in recValores.Concat(recNombres)) t.Foreground = texto;
        var quiere = RecursosElegidos();
        for (int i = 0; i < 6; i++) recPartes[i].Visibility = quiere[i] ? Visibility.Visible : Visibility.Collapsed;
        recursos.Visibility = quiere.Any(x => x) ? Visibility.Visible : Visibility.Collapsed;
        PonerRecursos();

        Acomodar(Cfg);
        appNombre.Visibility = appIcono.Visibility = Cfg.SupApp ? Visibility.Visible : Visibility.Collapsed;
        var sis = Cfg.SupSistema ? Visibility.Visible : Visibility.Collapsed;
        red.Visibility = vol.Visibility = sis;
        ocultos.Visibility = Cfg.SupOcultos ? Visibility.Visible : Visibility.Collapsed;
        portapapeles.Visibility = Cfg.SupPortapapeles ? Visibility.Visible : Visibility.Collapsed;
        PonerSalida();
        bat.Visibility = Cfg.SupSistema && Bateria.Hay ? Visibility.Visible : Visibility.Collapsed;
        if (!Cfg.SupMusica) musica.Visibility = Visibility.Collapsed;
        else PonerMusica();
        PonerHora();
        if (hwnd != IntPtr.Zero && !prueba) Colocar();
        else if (vidrio != null && !Pal.Vidrio) vidrio.Quitar();
    }

    // ---------------------------------------------------------------- lugar en la pantalla
    Win.APPBARDATA Datos()
    {
        return new Win.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Win.APPBARDATA)), hWnd = hwnd, uEdge = 1 /* ABE_TOP */ };
    }

    // Arriba del monitor principal, a todo lo ancho: Windows le aparta el espacio.
    void Colocar()
    {
        var mi = new Win.MONITORINFOEX { cb = Marshal.SizeOf(typeof(Win.MONITORINFOEX)) };
        if (!Win.GetMonitorInfo(Win.MonitorFromPoint(new Win.POINT(), 1 /* PRIMARY */), ref mi)) return;
        int alto = (int)Math.Round(AltoTotal * escala);
        var d = Datos();
        d.rc = new Win.RECT { L = mi.mon.L, T = mi.mon.T, R = mi.mon.R, B = mi.mon.T + alto };
        if (!Cfg.CenitEsconder)
        {
            if (!reservando)
            {
                var n = Datos(); n.uCallbackMessage = msgAppBar;
                Win.SHAppBarMessage(0 /* ABM_NEW */, ref n);
                reservando = true;
            }
            Win.SHAppBarMessage(2 /* ABM_QUERYPOS */, ref d);
            d.rc.B = d.rc.T + alto;
            Win.SHAppBarMessage(3 /* ABM_SETPOS */, ref d);
        }
        else if (reservando)
        {
            // Escondida sola no aparta espacio: se quita y se vuelve a anotar solo para los avisos de pantalla completa.
            var q = Datos();
            Win.SHAppBarMessage(1 /* ABM_REMOVE */, ref q);
            q.uCallbackMessage = msgAppBar;
            Win.SHAppBarMessage(0 /* ABM_NEW */, ref q);
            reservando = false;
        }
        bool franja = Cfg.CenitEsconder && escondida;
        int h = franja ? 2 : alto;
        // La franja casi invisible (alfa 1) para que el mouse la encuentre.
        Background = franja ? new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) : Brushes.Transparent;
        fondo.Visibility = franja ? Visibility.Hidden : Visibility.Visible;
        Left = d.rc.L / escala; Top = d.rc.T / escala; Width = (d.rc.R - d.rc.L) / escala; Height = h / escala;
        Win.SetWindowPos(hwnd, new IntPtr(-1) /* TOPMOST */, d.rc.L, d.rc.T, d.rc.R - d.rc.L, h, 0x0010 /* NOACTIVATE */);
        PonerVidrio(d.rc, franja);
    }

    void PonerVidrio(Win.RECT r, bool franja)
    {
        // Escondida por un juego, el vidrio tampoco va: Windows avisa «se movió» al entrar el juego y no debe volver.
        if (!Pal.Vidrio || franja || Visibility != Visibility.Visible) { if (vidrio != null) vidrio.Quitar(); return; }
        if (vidrio == null) vidrio = new VidrioSuelto();
        if (!vidrio.Crear()) return;
        if (!Cfg.CenitIsla) { vidrio.Poner(hwnd, r.L, r.T, r.R - r.L, (int)Math.Round(AltoBarra * escala), 0); return; }
        int m = (int)Math.Round(MargenIsla * escala), a = (int)Math.Round(AireIsla * escala);
        vidrio.Poner(hwnd, r.L + m, r.T + a, r.R - r.L - 2 * m, (int)Math.Round(AltoBarra * escala) - 2 * a, Cfg.CenitRadio * escala);
    }

    void AlCambiarPantallas(object s, EventArgs e) { Dispatcher.BeginInvoke((Action)(() => { if (hwnd != IntPtr.Zero) Colocar(); })); }
    void AlCambiarRed(object s, EventArgs e) { Recursos.OlvidarRedes(); Dispatcher.BeginInvoke((Action)PonerRed); }
    void AlCambiarCorriente(object s, EventArgs e) { Dispatcher.BeginInvoke((Action)PonerBateria); }
    void AlCambiarVolumen(float nivel, bool mudo) { PonerVolumen(true, nivel, mudo); }
    void AlCambiarSalida() { PonerSalida(); PonerVolumen(); }

    IntPtr Mensajes(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool manejado)
    {
        if (msg == 0x031D /* WM_CLIPBOARDUPDATE */) ClipCambio();
        if (msg == msgAppBar && msgAppBar != 0)
        {
            int n = w.ToInt32();
            if (n == 1 /* ABN_POSCHANGED */) Dispatcher.BeginInvoke((Action)Colocar);
            else if (n == 2 /* ABN_FULLSCREENAPP */)
            {
                // Un juego o un video en pantalla completa: se quita del camino y vuelve al terminar. Windows también
                // avisa con apps maximizadas que tapan todo el monitor (Codex): eso lo decide CubrePantalla.
                RevisarCompleta();
                Despues(400, RevisarCompleta);
            }
        }
        return IntPtr.Zero;
    }

    static void Despues(int ms, Action a) { Barra.Despues(ms, a); }

    // ---------------------------------------------------------------- la app de enfrente
    void RevisarCompleta()
    {
        if (prueba || hwnd == IntPtr.Zero) return;
        var fg = Win.GetForegroundWindow();
        bool antes = enPantallaCompleta;
        enPantallaCompleta = fg != hwnd && Barra.CubrePantalla(fg, Win.MonitorFromWindow(hwnd, 2));
        if (antes == enPantallaCompleta) return;
        Barra.Log("barra superior: pantalla completa " + (enPantallaCompleta ? "sí" : "no"));
        Mostrarse(!enPantallaCompleta || Ventanas.EsMenuDeWindows(fg));
    }

    // Se quita o vuelve con un juego en pantalla completa. El vidrio (Cristal) es otra ventana: va con ella,
    // si no se queda encima del juego como una franja difuminada.
    void Mostrarse(bool si)
    {
        if (si == (Visibility == Visibility.Visible)) return;
        if (si) Topes.Despertar();
        Visibility = si ? Visibility.Visible : Visibility.Hidden;
        if (!si) { if (vidrio != null) vidrio.Quitar(); if (panelClip != null) panelClip.IsOpen = false; }
        else Dispatcher.BeginInvoke((Action)(() => { if (hwnd != IntPtr.Zero) Colocar(); AlVolverAVerse(); }));
    }

    public void AlCambiarVentana()
    {
        if (!prueba) RevisarCompleta();
        // Con un juego en pantalla completa sigue escondida, salvo mientras esté abierto el menú Inicio
        // (tecla Windows), la búsqueda o los ajustes rápidos.
        if (enPantallaCompleta && !prueba)
        {
            bool menu = Ventanas.EsMenuDeWindows(Win.GetForegroundWindow());
            Mostrarse(menu);
            if (menu) { Win.SetWindowPos(hwnd, new IntPtr(-1) /* TOPMOST */, 0, 0, 0, 0, 0x0013 /* NOSIZE|NOMOVE|NOACTIVATE */); PonerRecursos(); }
        }
        if (!Cfg.SupApp) return;
        var fg = Win.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == hwnd) return;
        var cls = new System.Text.StringBuilder(64);
        Win.GetClassName(fg, cls, 64);
        string c = cls.ToString();
        if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return;
        string nombre; ImageSource icono = null;
        if (c == "Progman" || c == "WorkerW") nombre = T.X("Escritorio", "Desktop");
        else
        {
            string exe = Ventanas.RutaDeVentana(fg);
            var r = NombreDeApp(exe, Ventanas.Titulo(fg));
            nombre = r.Key; icono = r.Value;
        }
        appNombre.Text = nombre;
        appIcono.Source = icono;
        appIcono.Visibility = Cfg.SupApp && icono != null ? Visibility.Visible : Visibility.Collapsed;
    }

    // El nombre que se lee en el programa ("Google Chrome") y su ícono; se guardan para no volver a buscarlos.
    public static KeyValuePair<string, ImageSource> NombreDeApp(string exe, string titulo)
    {
        if (string.IsNullOrEmpty(exe)) return new KeyValuePair<string, ImageSource>(string.IsNullOrEmpty(titulo) ? "Windows" : titulo, null);
        string archivo = Path.GetFileName(exe).ToLowerInvariant();
        if (archivo == "applicationframehost.exe") return new KeyValuePair<string, ImageSource>(string.IsNullOrEmpty(titulo) ? "Windows" : titulo, null);
        KeyValuePair<string, ImageSource> r;
        if (apps.TryGetValue(exe, out r)) return r;
        string nombre = null;
        if (archivo == "explorer.exe") nombre = T.X("Explorador de archivos", "File Explorer");
        else
        {
            try
            {
                var v = FileVersionInfo.GetVersionInfo(exe);
                nombre = (v.FileDescription ?? "").Trim();
                if (nombre.Length == 0 || nombre.Length > 40) nombre = (v.ProductName ?? "").Trim();
            }
            catch { }
            if (string.IsNullOrEmpty(nombre)) nombre = Path.GetFileNameWithoutExtension(exe);
            if (nombre.EndsWith(".Root", StringComparison.OrdinalIgnoreCase)) nombre = nombre.Substring(0, nombre.Length - 5);
        }
        ImageSource icono = null;
        // Se ve a 16 px: se guarda a 48 (pantallas con zoom) y no a 256, que son 256 KB por app.
        try { var grande = Iconos.Extraer(exe); if (grande != null) icono = Iconos.Achicar(grande, 48); } catch { }
        r = new KeyValuePair<string, ImageSource>(nombre, icono);
        if (apps.Count >= 64) apps.Clear();   // alguien que pasa por cientos de programas no los acumula todos
        apps[exe] = r;
        return r;
    }

    // ---------------------------------------------------------------- fecha y hora
    void PonerHora()
    {
        var ahora = DateTime.Now;
        relojT.Text = Hora(ahora, Cfg);
        reloj.ToolTip = Cultura.TextInfo.ToTitleCase(ahora.ToString("D", Cultura));
        // Sin segundos, despierta justo al cambiar el minuto (una vez por minuto).
        tReloj.Stop();
        tReloj.Interval = Cfg.SupSegundos ? TimeSpan.FromMilliseconds(1000 - ahora.Millisecond + 5) : TimeSpan.FromMilliseconds((60 - ahora.Second) * 1000 - ahora.Millisecond + 20);
        tReloj.Start();
    }

    // GetCultureInfo las guarda: el reloj no crea una cultura nueva cada segundo.
    static CultureInfo Cultura { get { return CultureInfo.GetCultureInfo(T.Ingles ? "en-US" : "es-MX"); } }

    public static string Hora(DateTime t, Config c)
    {
        var cu = Cultura;
        string hora;
        if (c.Sup24) hora = t.ToString(c.SupSegundos ? "HH:mm:ss" : "HH:mm", cu);
        else
        {
            hora = t.ToString(c.SupSegundos ? "h:mm:ss" : "h:mm", cu);
            hora += T.Ingles ? (t.Hour < 12 ? " AM" : " PM") : (t.Hour < 12 ? " a. m." : " p. m.");
        }
        if (!c.SupFecha) return hora;
        string fecha;
        if (c.CenitFecha == "numero") fecha = t.ToString(T.Ingles ? "MM/dd" : "dd/MM", cu);
        else if (c.CenitFecha == "larga") fecha = t.ToString(T.Ingles ? "dddd, MMMM d" : "dddd d 'de' MMMM", cu);
        else fecha = t.ToString("ddd d MMM", cu).Replace(".", "");
        fecha = char.ToUpper(fecha[0], cu) + fecha.Substring(1);
        return fecha + "   " + hora;
    }

    // ---------------------------------------------------------------- red, volumen y batería
    void PonerRed()
    {
        string tipo = Red.Tipo();
        redG.Text = tipo == "wifi" ? "" : tipo == "cable" ? "" : "";
        red.ToolTip = tipo == "wifi" ? "Wi-Fi" : tipo == "cable" ? "Ethernet" : T.X("Sin conexión", "Not connected");
    }

    void PonerVolumen()
    {
        float nivel; bool mudo;
        PonerVolumen(Volumen.Leer(out nivel, out mudo), nivel, mudo);
    }

    void PonerVolumen(bool hay, float nivel, bool mudo)
    {
        if (!hay) { volG.Text = ""; vol.ToolTip = T.X("Sin sonido", "No audio device"); return; }
        volG.Text = GlifoVolumen(nivel, mudo);
        vol.ToolTip = mudo ? T.X("Silenciado", "Muted") : string.Format(T.X("Volumen {0} %  (rueda del mouse para cambiarlo)", "Volume {0}%  (mouse wheel to change it)"), (int)Math.Round(nivel * 100));
    }

    public static string GlifoVolumen(float nivel, bool mudo)
    {
        if (mudo || nivel <= 0.001f) return "";
        if (nivel < 0.34f) return "";
        if (nivel < 0.67f) return "";
        return "";
    }

    void PonerBateria()
    {
        int pct; bool cargando;
        bool hay = Bateria.Leer(out pct, out cargando);
        bat.Visibility = Cfg.SupSistema && hay ? Visibility.Visible : Visibility.Collapsed;
        if (!hay) return;
        batG.Text = GlifoBateria(pct, cargando);
        batT.Text = pct + " %";
        bat.ToolTip = cargando ? T.X("Cargando", "Charging") : T.X("Con batería", "On battery");
    }

    public static string GlifoBateria(int pct, bool cargando)
    {
        int i = Math.Max(0, Math.Min(10, (pct + 5) / 10));
        return ((char)((cargando ? 0xEBAB : 0xEBA0) + i)).ToString();
    }

    // ---------------------------------------------------------------- íconos ocultos de la bandeja
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string clase, string nombre);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    static void Tecla(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); keybd_event(vk, 0, 2, UIntPtr.Zero); }

    // Busca la flecha "^" de los íconos ocultos en la barra de tareas y la aprieta (aunque la barra de tareas
    // esté escondida). Si no la encuentra, prueba con Win+B, que pone el foco en la bandeja.
    bool abriendoOcultos;
    async void AbrirOcultos()
    {
        if (abriendoOcultos) return;
        abriendoOcultos = true;
        try
        {
            string como = await Task.Run(() => ApretarFlecha());
            if (como == null)
            {
                Especial.TeclaWindows(0x42 /* B */);
                await Task.Delay(350);
                como = await Task.Run(() => FlechaDesdeElFoco());
            }
            if (como == null) { Tecla(0x1B /* Esc */); return; }
            // El panel sale junto a la barra de tareas (abajo): se sube junto a esta barra.
            for (int i = 0; i < 15; i++)
            {
                await Task.Delay(60);
                IntPtr p = FindWindow("TopLevelWindowForOverflowXamlIsland", null);
                if (p == IntPtr.Zero) p = FindWindow("NotifyIconOverflowWindow", null);
                if (p == IntPtr.Zero || !IsWindowVisible(p)) continue;
                Win.RECT r;
                if (!Win.GetWindowRect(p, out r)) break;
                var b = BotonEnPantalla(ocultos);
                int x = (int)Math.Round(b.X + b.Width / 2 - (r.R - r.L) / 2.0), y = (int)Math.Round(b.Bottom + 6 * escala);
                var mi = new Win.MONITORINFOEX { cb = Marshal.SizeOf(typeof(Win.MONITORINFOEX)) };
                if (Win.GetMonitorInfo(Win.MonitorFromPoint(new Win.POINT(), 1), ref mi)) x = Math.Max(mi.mon.L + 4, Math.Min(x, mi.mon.R - (r.R - r.L) - 4));
                Win.SetWindowPos(p, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010 /* NOSIZE | NOZORDER | NOACTIVATE */);
                break;
            }
        }
        finally { abriendoOcultos = false; }
    }

    // ¿Es la flecha de los íconos ocultos? En Windows 11 se llama SystemTrayIcon; en Windows 10 es un botón
    // "Mostrar iconos ocultos" dentro de la bandeja.
    static bool EsFlecha(System.Windows.Automation.AutomationElement e)
    {
        try
        {
            var c = e.Current;
            string id = c.AutomationId ?? "", n = (c.Name ?? "").ToLowerInvariant();
            if (id == "SystemTrayIcon") return true;
            return (n.Contains("ocult") || n.Contains("hidden") || n.Contains("chevron")) && id != "StartButton";
        }
        catch { return false; }
    }

    static string Apretar(System.Windows.Automation.AutomationElement e)
    {
        object pat;
        if (e.TryGetCurrentPattern(System.Windows.Automation.InvokePattern.Pattern, out pat)) { ((System.Windows.Automation.InvokePattern)pat).Invoke(); return "invoke"; }
        if (e.TryGetCurrentPattern(System.Windows.Automation.TogglePattern.Pattern, out pat)) { ((System.Windows.Automation.TogglePattern)pat).Toggle(); return "toggle"; }
        if (e.TryGetCurrentPattern(System.Windows.Automation.ExpandCollapsePattern.Pattern, out pat)) { ((System.Windows.Automation.ExpandCollapsePattern)pat).Expand(); return "expand"; }
        return null;
    }

    static string ApretarFlecha()
    {
        try
        {
            var t = FindWindow("Shell_TrayWnd", null);
            if (t == IntPtr.Zero) return null;
            var raiz = System.Windows.Automation.AutomationElement.FromHandle(t);
            var botones = raiz.FindAll(System.Windows.Automation.TreeScope.Descendants,
                new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty, System.Windows.Automation.ControlType.Button));
            var vistos = new List<string>();
            foreach (System.Windows.Automation.AutomationElement b in botones)
            {
                if (EsFlecha(b))
                {
                    string r = Apretar(b);
                    Barra.Log("íconos ocultos: flecha «" + b.Current.Name + "» (" + b.Current.AutomationId + ") " + (r ?? "sin forma de apretarla"));
                    if (r != null) return r;
                }
                else if (vistos.Count < 12) vistos.Add(b.Current.Name + " (" + b.Current.AutomationId + ")");
            }
            Barra.Log("íconos ocultos: no hay flecha entre " + botones.Count + " botones: " + string.Join(", ", vistos));
        }
        catch (Exception ex) { Barra.Log("íconos ocultos: " + ex.Message); }
        return null;
    }

    // Respaldo: tras Win+B, la flecha es el elemento con foco o uno de sus vecinos en la bandeja.
    static string FlechaDesdeElFoco()
    {
        try
        {
            var f = System.Windows.Automation.AutomationElement.FocusedElement;
            if (f == null) return null;
            if (EsFlecha(f)) { var r = Apretar(f); if (r == null) { Tecla(0x0D /* Enter */); r = "enter"; } return r; }
            var w = System.Windows.Automation.TreeWalker.ControlViewWalker;
            var padre = w.GetParent(f);
            if (padre != null)
                for (var h = w.GetFirstChild(padre); h != null; h = w.GetNextSibling(h))
                    if (EsFlecha(h)) { var r = Apretar(h); if (r != null) return r; }
            Barra.Log("íconos ocultos: el foco quedó en «" + f.Current.Name + "» (" + f.Current.AutomationId + ")");
        }
        catch (Exception ex) { Barra.Log("íconos ocultos: " + ex.Message); }
        return null;
    }

    // Un elemento de esta barra en píxeles de pantalla.
    Rect BotonEnPantalla(FrameworkElement el)
    {
        try { return new Rect(el.PointToScreen(new Point(0, 0)), el.PointToScreen(new Point(el.ActualWidth, el.ActualHeight))); }
        catch { return new Rect(); }
    }

    // ---------------------------------------------------------------- salida de audio
    bool[] RecursosElegidos() { return new[] { Cfg.SupCpu, Cfg.SupRam, Cfg.SupGpu, Cfg.SupVram, Cfg.SupVel, Cfg.SupDisco }; }

    // Cada segundo, fuera de la ventana (los contadores de la GPU tardan un poco); nada si está escondida.
    async void PonerRecursos()
    {
        var q = RecursosElegidos();
        if (leyendoRecursos || !q.Any(x => x) || (!prueba && !ALaVista)) return;
        // Los contadores de la tarjeta de video gastan unos 3 s de procesador la primera vez que se cargan:
        // se dejan para cuando el arranque ya pasó (mientras, GPU y VRAM muestran una raya).
        if (!prueba && desdeArranque.ElapsedMilliseconds < EsperaGpu) q[2] = q[3] = false;
        leyendoRecursos = true;
        try
        {
            var l = await Task.Run(() => Recursos.Leer(q[0], q[1], q[2], q[3], q[4], q[5]));
            recValores[0].Text = Recursos.Porcentaje(l.Cpu);
            recValores[1].Text = Recursos.Memoria(l.RamUsada, l.RamTotal);
            recValores[2].Text = Recursos.Porcentaje(l.Gpu);
            recValores[3].Text = Recursos.Memoria(l.VramUsada, l.VramTotal);
            recValores[4].Text = "\u2193 " + Recursos.Velocidad(l.Bajada) + "  \u2191 " + Recursos.Velocidad(l.Subida);
            recNombres[5].Text = l.Disco;
            recValores[5].Text = l.DiscoTotal == 0 ? "–" : Recursos.Libre(l.DiscoLibre);
            if (Recursos.GpuRecienCargada) { Recursos.GpuRecienCargada = false; Despues(4000, Barra.Adelgazar); }
            recursos.ToolTip = T.X("Uso de la PC. Clic para abrir el Administrador de tareas.", "PC usage. Click to open Task Manager.")
                + (l.RamTotal > 0 ? "\n" + T.X("RAM en uso: ", "RAM in use: ") + Math.Round(l.RamUsada * 100.0 / l.RamTotal) + "%" : "")
                + (l.DiscoTotal > 0 ? "\n" + l.Disco + " " + T.X("libre: ", "free: ") + Recursos.Libre(l.DiscoLibre) + T.X(" de ", " of ") + Recursos.Libre(l.DiscoTotal) : "");
        }
        catch (Exception ex) { Barra.Log("recursos: " + ex.Message); }
        finally { leyendoRecursos = false; }
    }

    void PonerSalida()
    {
        if (salida == null) return;
        if (!Cfg.SupAudio) { salida.Visibility = Visibility.Collapsed; return; }
        var l = Salidas.Lista();
        var actual = l.FirstOrDefault(d => d.Predeterminada);
        salida.Visibility = l.Count >= 2 ? Visibility.Visible : Visibility.Collapsed;
        if (actual == null) return;
        salidaG.Text = GlifoSalida(actual.Forma);
        salida.ToolTip = string.Format(T.X("Sale por: {0}\nClic: cambiar a {1}\nClic derecho: elegir", "Playing on: {0}\nClick: switch to {1}\nRight-click: choose"),
            actual.Nombre, Salidas.Siguiente(l) == null ? "—" : Salidas.Siguiente(l).Nombre);
    }

    public static string GlifoSalida(int forma)
    {
        // 3 = audífonos, 5 = diadema con micrófono; lo demás (altavoces, monitor, TV) es altavoz.
        return forma == 3 || forma == 5 ? "\uE7F6" : "\uE7F5";
    }

    void CambiarSalida()
    {
        var l = Salidas.Lista();
        var otra = Salidas.Siguiente(l);
        if (otra == null) return;
        if (!Salidas.Usar(otra.Id)) Barra.Log("no pude cambiar la salida de audio a " + otra.Nombre);
        PonerSalida(); PonerVolumen();
    }

    void MenuSalidas()
    {
        var ops = new List<KeyValuePair<string, Action>>();
        foreach (var d in Salidas.Lista())
        {
            var id = d.Id;
            ops.Add(new KeyValuePair<string, Action>((d.Predeterminada ? "✓  " : "     ") + d.Nombre, () => { Salidas.Usar(id); PonerSalida(); PonerVolumen(); }));
        }
        if (ops.Count > 0) dueño.Menu(ops);
    }

    // Escondida queda una franja de 2 px: no tiene sentido leer medidores ni música que nadie ve.
    // Al volver (mouse arriba o fin de pantalla completa) se leen enseguida.
    bool ALaVista { get { return Visibility == Visibility.Visible && !(Cfg.CenitEsconder && escondida); } }
    void AlVolverAVerse() { PonerRecursos(); if (Cfg.SupMusica) PonerMusica(); }

    // ---------------------------------------------------------------- música
    bool buscandoMusica;
    async void PonerMusica()
    {
        if (!Cfg.SupMusica || buscandoMusica || (!prueba && !ALaVista)) return;
        buscandoMusica = true;
        try
        {
            var m = await Musica.Ahora();
            if (m == null || string.IsNullOrEmpty(m.Titulo)) { musica.Visibility = Visibility.Collapsed; return; }
            musicaTexto.Text = string.IsNullOrEmpty(m.Artista) ? m.Titulo : m.Artista + " — " + m.Titulo;
            musicaPausa.Text = m.Suena ? "" : "";
            musica.ToolTip = (m.Suena ? T.X("Clic para pausar", "Click to pause") : T.X("Clic para seguir", "Click to play"));
            musica.Visibility = Cfg.SupMusica ? Visibility.Visible : Visibility.Collapsed;
        }
        catch { musica.Visibility = Visibility.Collapsed; }
        finally { buscandoMusica = false; }
    }
}

// La música o el video que suena (lo que Windows muestra con las teclas multimedia).
static class Musica
{
    public class Pista { public string Titulo, Artista; public bool Suena; }
    static Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager gestor;
    static bool sinSoporte;

    // Espera una operación de Windows (WinRT) sin AsTask, que en .NET Framework pide el Windows.winmd completo.
    static Task<T> Esperar<T>(Windows.Foundation.IAsyncOperation<T> op)
    {
        var tcs = new TaskCompletionSource<T>();
        op.Completed = (o, estado) =>
        {
            try
            {
                if (estado == Windows.Foundation.AsyncStatus.Completed) tcs.TrySetResult(o.GetResults());
                else tcs.TrySetException(new Exception("WinRT: " + estado));
            }
            catch (Exception ex) { tcs.TrySetException(ex); }
        };
        return tcs.Task;
    }

    static async Task<Windows.Media.Control.GlobalSystemMediaTransportControlsSession> Sesion()
    {
        if (sinSoporte) return null;
        try
        {
            if (gestor == null) gestor = await Esperar(Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            return gestor.GetCurrentSession();
        }
        catch (Exception ex) { sinSoporte = true; Barra.Log("música: no disponible (" + ex.Message + ")"); return null; }
    }

    public static async Task<Pista> Ahora()
    {
        var s = await Sesion();
        if (s == null) return null;
        var p = await Esperar(s.TryGetMediaPropertiesAsync());
        var info = s.GetPlaybackInfo();
        return new Pista
        {
            Titulo = p == null ? null : p.Title, Artista = p == null ? null : p.Artist,
            Suena = info != null && info.PlaybackStatus == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
        };
    }

    public static async void PausarOSeguir() { try { var s = await Sesion(); if (s != null) await Esperar(s.TryTogglePlayPauseAsync()); } catch { } }
    public static async void Siguiente() { try { var s = await Sesion(); if (s != null) await Esperar(s.TrySkipNextAsync()); } catch { } }
}

// Wi-Fi, cable o nada: la conexión que tiene puerta de enlace.
static class Red
{
    public static string Tipo()
    {
        string tipo = "nada";
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up) continue;
                if (n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                if (n.GetIPProperties().GatewayAddresses.Count == 0) continue;
                if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) return "wifi";
                tipo = "cable";
            }
        }
        catch { }
        return tipo;
    }
}

static class Bateria
{
    [StructLayout(LayoutKind.Sequential)]
    struct ESTADO { public byte Corriente, Bandera, Porcentaje, Ahorro; public int Restante, Completa; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out ESTADO e);

    public static bool Hay { get { int p; bool c; return Leer(out p, out c); } }

    public static bool Leer(out int pct, out bool cargando)
    {
        pct = 0; cargando = false;
        ESTADO e;
        if (!GetSystemPowerStatus(out e) || (e.Bandera & 128) != 0 || e.Bandera == 255 || e.Porcentaje > 100) return false;
        pct = e.Porcentaje;
        cargando = e.Corriente == 1;
        return true;
    }
}

// Las salidas de audio activas y cuál es la predeterminada. Para cambiarla se usa IPolicyConfig, la interfaz
// (sin documentar, pero estable desde Windows 7) que usa el propio panel de Sonido de Windows.
static class Salidas
{
    public class Salida { public string Id, Nombre; public int Forma; public bool Predeterminada; }
    public static string UltimoError;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flujo, int estado, out IMMDeviceCollection lista);
        [PreserveSig] int GetDefaultAudioEndpoint(int flujo, int papel, out IMMDevice disp);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int Item(uint i, out IMMDevice d);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int acceso, out IPropertyStore p);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int estado);
    }

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public int pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct PROPVARIANT { [FieldOffset(0)] public short vt; [FieldOffset(8)] public IntPtr p; [FieldOffset(8)] public int i; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
    }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigClient { }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
        [PreserveSig] int GetDeviceFormat(IntPtr a, int b, IntPtr c);
        [PreserveSig] int ResetDeviceFormat(IntPtr a);
        [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
        [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int GetPropertyValue(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetPropertyValue(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int papel);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
    }

    static readonly Guid PkeyNombre = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");      // PKEY_Device_FriendlyName (14)
    static readonly Guid PkeyForma = new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e");       // PKEY_AudioEndpoint_FormFactor (0)

    static PROPVARIANT Leer(IPropertyStore ps, Guid g, int pid)
    {
        var k = new PROPERTYKEY { fmtid = g, pid = pid };
        PROPVARIANT v;
        if (ps.GetValue(ref k, out v) != 0) v = new PROPVARIANT();
        return v;
    }

    public static List<Salida> Lista()
    {
        var r = new List<Salida>();
        try
        {
            bool soltar;
            var e = (IMMDeviceEnumerator)AvisosDeAudio.TomarEnumerador(out soltar);
            try
            {
                string pred = null;
                IMMDevice d0;
                if (e.GetDefaultAudioEndpoint(0, 1, out d0) == 0 && d0 != null) { d0.GetId(out pred); Marshal.ReleaseComObject(d0); }
                IMMDeviceCollection lista;
                int hr = e.EnumAudioEndpoints(0 /* eRender */, 1 /* ACTIVE */, out lista);
                if (hr != 0 || lista == null) { Barra.Log("salidas de audio: EnumAudioEndpoints " + hr.ToString("X")); return r; }
                try
                {
                    uint n;
                    lista.GetCount(out n);
                    for (uint i = 0; i < n; i++)
                    {
                        IMMDevice d;
                        if (lista.Item(i, out d) != 0 || d == null) continue;
                        try
                        {
                            var s = new Salida();
                            d.GetId(out s.Id);
                            IPropertyStore ps;
                            if (d.OpenPropertyStore(0 /* STGM_READ */, out ps) == 0 && ps != null)
                            {
                                var v = Leer(ps, PkeyNombre, 14);
                                if (v.vt == 31 /* VT_LPWSTR */) s.Nombre = Marshal.PtrToStringUni(v.p);
                                PropVariantClear(ref v);
                                var f = Leer(ps, PkeyForma, 0);
                                if (f.vt == 19 /* VT_UI4 */) s.Forma = f.i;
                                PropVariantClear(ref f);
                                Marshal.ReleaseComObject(ps);
                            }
                            if (string.IsNullOrEmpty(s.Nombre)) s.Nombre = T.X("Salida de audio", "Audio output");
                            s.Predeterminada = s.Id == pred;
                            r.Add(s);
                        }
                        finally { Marshal.ReleaseComObject(d); }
                    }
                }
                finally { Marshal.ReleaseComObject(lista); }
            }
            finally { if (soltar) Marshal.ReleaseComObject(e); }
        }
        catch (Exception ex) { UltimoError = ex.ToString(); Barra.Log("salidas de audio: " + ex.Message); }
        return r;
    }

    // La que sigue a la predeterminada (con dos, la otra).
    public static Salida Siguiente(List<Salida> l)
    {
        if (l.Count < 2) return null;
        int i = l.FindIndex(x => x.Predeterminada);
        if (i < 0) return l[0];
        Salida ahora = l[i];
        bool audif = EsAudifono(ahora.Forma);
        // Recuerda la última de cada tipo para volver a ella.
        if (audif) ultimoAudifono = ahora.Id; else ultimoAltavoz = ahora.Id;
        string quiero = audif ? ultimoAltavoz : ultimoAudifono;
        Salida s = l.Find(x => x.Id == quiero && x.Id != ahora.Id);
        if (s == null) s = l.Find(x => EsAudifono(x.Forma) != audif);
        if (s == null) s = l[(i + 1) % l.Count];
        return s;
    }

    static string ultimoAltavoz, ultimoAudifono;
    public static bool EsAudifono(int forma) { return forma == 3 || forma == 5; }

    // La hace predeterminada para todo: juegos y videos, música y llamadas.
    public static bool Usar(string id)
    {
        try
        {
            var p = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                bool ok = true;
                for (int papel = 0; papel < 3; papel++) ok &= p.SetDefaultEndpoint(id, papel) == 0;
                return ok;
            }
            finally { Marshal.ReleaseComObject(p); }
        }
        catch (Exception ex) { Barra.Log("salida de audio: " + ex.Message); return false; }
    }
}

// El volumen de la salida de audio de Windows (Core Audio).
static class Volumen
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flujo, int estado, out IntPtr lista);
        [PreserveSig] int GetDefaultAudioEndpoint(int flujo, int papel, out IMMDevice disp);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
        [PreserveSig] int GetChannelCount(out uint n);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float nivel, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float nivel);
        [PreserveSig] int SetChannelVolumeLevel(uint c, float db, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint c, float nivel, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint c, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint c, out float nivel);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mudo, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mudo);
    }

    static IAudioEndpointVolume Abrir()
    {
        bool soltar;
        var e = (IMMDeviceEnumerator)AvisosDeAudio.TomarEnumerador(out soltar);
        try
        {
            IMMDevice d;
            if (e.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out d) != 0 || d == null) return null;
            try
            {
                var iid = typeof(IAudioEndpointVolume).GUID;
                object o;
                if (d.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out o) != 0) return null;
                return o as IAudioEndpointVolume;
            }
            finally { Marshal.ReleaseComObject(d); }
        }
        finally { if (soltar) Marshal.ReleaseComObject(e); }
    }

    // Con los avisos andando, el control de volumen puede ser el mismo objeto que ellos tienen tomado: no se suelta.
    static void Soltar(IAudioEndpointVolume v) { if (!AvisosDeAudio.Activos) Marshal.ReleaseComObject(v); }

    public static bool Leer(out float nivel, out bool mudo)
    {
        nivel = 0; mudo = false;
        try
        {
            var v = Abrir();
            if (v == null) return false;
            try { return v.GetMasterVolumeLevelScalar(out nivel) == 0 && v.GetMute(out mudo) == 0; }
            finally { Soltar(v); }
        }
        catch { return false; }
    }

    public static void Cambiar(float delta)
    {
        try
        {
            var v = Abrir();
            if (v == null) return;
            try
            {
                float n;
                if (v.GetMasterVolumeLevelScalar(out n) != 0) return;
                var g = Guid.Empty;
                v.SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, n + delta)), ref g);
                if (delta > 0) v.SetMute(false, ref g);
            }
            finally { Soltar(v); }
        }
        catch { }
    }
}
