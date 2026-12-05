// La ventana de Ajustes: un menú de secciones a la izquierda y, a la derecha, las opciones agrupadas en tarjetas.
// Lo que se elige viéndolo (el lado, la forma, el estilo) va en fichas con un dibujito; lo demás en filas con un
// interruptor, un deslizador o botones. Cada cambio se aplica al momento a la barra elegida.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

class VentanaAjustes : Window
{
    Barra b;          // la barra que se está ajustando (la elegida en «Barras» o arriba)
    Config cfg;
    ScrollViewer rollo;
    TextBlock estadoActualizar;
    public FrameworkElement Contenido;   // toda la ventana (para las pruebas)
    static string seccion = "apariencia";
    static readonly Dictionary<string, double> desplazado = new Dictionary<string, double>();

    static readonly Color CFondo = Color.FromRgb(0x23, 0x23, 0x26), CLado = Color.FromRgb(0x2B, 0x2B, 0x2F), CTarjeta = Color.FromRgb(0x2E, 0x2E, 0x32),
        CLinea = Color.FromRgb(0x3D, 0x3D, 0x43), CTexto = Color.FromRgb(0xF2, 0xF2, 0xF5), CTenue = Color.FromRgb(0x9A, 0x9A, 0xA3),
        CBoton = Color.FromRgb(0x3A, 0x3A, 0x40), CFicha = Color.FromRgb(0x36, 0x36, 0x3B), CAzul = Color.FromRgb(0x0A, 0x84, 0xFF),
        CVerde = Color.FromRgb(0x30, 0xD1, 0x58), CHundido = Color.FromRgb(0x1F, 0x1F, 0x22);
    static readonly string[] Colores = {
        "#6E82FF", "#3D7BFF", "#0072FF", "#20D5FF", "#00E5FF", "#28D7C4", "#00F5A0", "#30E06A", "#9BE22D", "#D4F03C", "#FFE620",
        "#FFC23D", "#FF9F0A", "#FF6A3D", "#FF3B30", "#FA1E4E", "#FF4F7B", "#FF4FA8", "#E040FB", "#C03BFF", "#8E5CFF", "#B9A6FF",
        "#FFB3C7", "#FFD6A5", "#A8E6CF", "#A0C4FF", "#C9CED8", "#FFFFFF" };

    // Secciones: clave, glifo de Segoe (Fluent/MDL2) y color del cuadrito.
    static readonly string[] Secciones = { "barras", "apariencia", "posicion", "apps", "general" };
    static readonly string[] Glifos = { "", "", "", "", "" };
    static readonly Color[] ColoresSeccion = { Color.FromRgb(0x0A, 0x84, 0xFF), Color.FromRgb(0xBF, 0x5A, 0xF2), Color.FromRgb(0xFF, 0x9F, 0x0A), Color.FromRgb(0x30, 0xD1, 0x58), Color.FromRgb(0x8E, 0x8E, 0x93) };

    public VentanaAjustes(Barra barra)
    {
        b = barra; cfg = barra.Cfg;
        Width = 900; Height = 680; MinWidth = 760; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(CFondo);
        Foreground = new SolidColorBrush(CTexto);
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        try { Icon = Estilos.DibujoIcono(64); } catch { }
        Estilos_();
        // Barra de título oscura, a juego (Windows 10 20H1+ y 11).
        SourceInitialized += (s, e) =>
        {
            int si = 1;
            try { Win.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref si, 4); } catch { }
        };
        Rehacer();
    }

    // Deslizadores y barras de desplazamiento finas, como las de Muelle.
    static ResourceDictionary piezas;

    static void Estilos_()
    {
        if (piezas != null) return;
        piezas = new ResourceDictionary();
        const string ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
        try
        {
            piezas.Add(typeof(Slider), System.Windows.Markup.XamlReader.Parse(
                "<Style " + ns + " TargetType='Slider'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>" +
                "<Grid Height='22' Background='Transparent'><Border Height='4' CornerRadius='2' Background='#4A4A52' VerticalAlignment='Center'/>" +
                "<Track x:Name='PART_Track'><Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'><RepeatButton.Template>" +
                "<ControlTemplate TargetType='RepeatButton'><Border Height='4' CornerRadius='2' Background='#0A84FF'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False'><RepeatButton.Template>" +
                "<ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Width='18' Height='18' Fill='White' Stroke='#40000000'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>"));
            piezas.Add(typeof(ScrollBar), System.Windows.Markup.XamlReader.Parse(
                "<Style " + ns + " TargetType='ScrollBar'><Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='4' Background='#50FFFFFF' Margin='2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "</Track></ControlTemplate></Setter.Value></Setter></Style>"));
        }
        catch { }   // sin estilos se ven los de Windows, nada más
    }

    // Cambia a otra barra.
    public void Elegir(Barra x)
    {
        if (x == null || x == b) return;
        b = x; cfg = x.Cfg;
        Rehacer();
    }

    // Abre una sección (barras, apariencia, posicion, apps o general).
    public void IrA(string s)
    {
        if (Array.IndexOf(Secciones, s) < 0 || s == seccion) return;
        if (rollo != null) desplazado[seccion] = rollo.VerticalOffset;
        seccion = s;
        Rehacer();
    }

    public string Seccion { get { return seccion; } }

    // Idioma, iniciar con Windows y actualizaciones son de todo Lateral: viven en la barra 1.
    Barra Primera { get { return Barra.Principal ?? b; } }

    static string NombreLado(string l)
    {
        switch (l)
        {
            case "izquierda": return T.X("Izquierda", "Left");
            case "arriba": return T.X("Arriba", "Top");
            case "abajo": return T.X("Abajo", "Bottom");
            default: return T.X("Derecha", "Right");
        }
    }

    static string NombreSeccion(string s)
    {
        switch (s)
        {
            case "barras": return T.X("Barras", "Bars");
            case "apariencia": return T.X("Apariencia", "Appearance");
            case "posicion": return T.X("Posición", "Position");
            case "apps": return "Apps";
            default: return "General";
        }
    }

    Color Acento { get { return Estilos.ColorDe(cfg.Acento, Color.FromRgb(0x6E, 0x82, 0xFF)); } }

    // Se rehace entera al cambiar una opción (así todo refleja el estado y el idioma actual).
    public void Rehacer()
    {
        Title = "Lateral — " + T.X("Ajustes", "Settings");
        double off = rollo != null ? rollo.VerticalOffset : (desplazado.ContainsKey(seccion) ? desplazado[seccion] : 0);
        var raiz = new Grid { Resources = piezas };
        raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        raiz.Children.Add(Menu());

        // Derecha: el título de la sección (y las barras, si hay varias) y las tarjetas.
        var der = new DockPanel();
        Grid.SetColumn(der, 1);
        var cabeza = new DockPanel { Margin = new Thickness(28, 22, 28, 10) };
        DockPanel.SetDock(cabeza, Dock.Top);
        bool deBarra = seccion == "apariencia" || seccion == "posicion" || seccion == "apps";
        if (deBarra && Barra.Todas.Count > 1)
        {
            var px = PildorasBarras();
            DockPanel.SetDock(px, Dock.Right);
            cabeza.Children.Add(px);
        }
        cabeza.Children.Add(new TextBlock { Text = NombreSeccion(seccion), FontSize = 22, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        der.Children.Add(cabeza);

        var pagina = new StackPanel { Margin = new Thickness(28, 0, 28, 28) };
        switch (seccion)
        {
            case "barras": PaginaBarras(pagina); break;
            case "posicion": PaginaPosicion(pagina); break;
            case "apps": PaginaApps(pagina); break;
            case "general": PaginaGeneral(pagina); break;
            default: PaginaApariencia(pagina); break;
        }
        rollo = new ScrollViewer { Content = pagina, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        der.Children.Add(rollo);
        raiz.Children.Add(der);
        Contenido = raiz;
        Content = raiz;
        rollo.ScrollToVerticalOffset(off);
    }

    // Para las vistas previas: la ventana entera en una sección, lista para dibujarse sin mostrarse.
    public FrameworkElement Captura(string s)
    {
        IrA(s);
        var r = (FrameworkElement)Content;
        Content = null;
        return r;
    }

    // ---------------------------------------------------------------- el menú de la izquierda
    FrameworkElement Menu()
    {
        var lado = new DockPanel { Background = new SolidColorBrush(CLado) };
        var cab = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 20, 12, 16) };
        cab.Children.Add(new Image { Source = Estilos.DibujoIcono(64), Width = 28, Height = 28, Margin = new Thickness(0, 0, 10, 0) });
        cab.Children.Add(new TextBlock { Text = "Lateral", FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        DockPanel.SetDock(cab, Dock.Top);
        lado.Children.Add(cab);

        // Abajo: el proyecto y la versión.
        var pie = new StackPanel { Margin = new Thickness(12, 0, 12, 14) };
        DockPanel.SetDock(pie, Dock.Bottom);
        var gh = new Border
        {
            CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 12), Cursor = Cursors.Hand,
            Background = new SolidColorBrush(CTarjeta), BorderBrush = new SolidColorBrush(CLinea), BorderThickness = new Thickness(1)
        };
        var ghg = new DockPanel();
        var estrella = new TextBlock { Text = "★", FontSize = 18, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xC2, 0x3D)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        DockPanel.SetDock(estrella, Dock.Left);
        ghg.Children.Add(estrella);
        var ght = new StackPanel();
        ght.Children.Add(new TextBlock { Text = T.X("Lateral en GitHub", "Lateral on GitHub"), FontWeight = FontWeights.SemiBold, FontSize = 12.5 });
        ght.Children.Add(new TextBlock { Text = T.X("Apóyala con una estrella", "Support it with a star"), Foreground = Tenue, FontSize = 11.5 });
        ghg.Children.Add(ght);
        gh.Child = ghg;
        gh.MouseLeftButtonUp += (s, e) => { try { Process.Start("https://github.com/amper217/Lateral"); } catch { } };
        pie.Children.Add(gh);
        var ver = new DockPanel { Margin = new Thickness(6, 0, 6, 0) };
        var vt = new TextBlock { Text = "v" + Actualizador.Actual.ToString(3), Foreground = Tenue, FontSize = 11.5 };
        DockPanel.SetDock(vt, Dock.Right);
        ver.Children.Add(vt);
        ver.Children.Add(new TextBlock { Text = "Lateral", Foreground = Tenue, FontSize = 11.5 });
        pie.Children.Add(ver);
        lado.Children.Add(pie);

        var lista = new StackPanel { Margin = new Thickness(10, 0, 10, 0) };
        for (int i = 0; i < Secciones.Length; i++)
        {
            string s = Secciones[i];
            bool sel = s == seccion;
            var cuadro = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 12, 0),
                Background = new LinearGradientBrush(Mas(ColoresSeccion[i], 40), ColoresSeccion[i], 90),
                Child = new TextBlock
                {
                    Text = Glifos[i], FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14, Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            var fila = new StackPanel { Orientation = Orientation.Horizontal };
            fila.Children.Add(cuadro);
            fila.Children.Add(new TextBlock { Text = NombreSeccion(s), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Foreground = sel ? Brushes.White : new SolidColorBrush(CTexto) });
            var it = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 1, 0, 1), Cursor = Cursors.Hand,
                Background = sel ? new SolidColorBrush(CAzul) : Brushes.Transparent, Child = fila
            };
            if (!sel)
            {
                it.MouseEnter += (o, e) => it.Background = new SolidColorBrush(Color.FromRgb(0x36, 0x36, 0x3B));
                it.MouseLeave += (o, e) => it.Background = Brushes.Transparent;
            }
            it.MouseLeftButtonUp += (o, e) => IrA(s);
            lista.Children.Add(it);
        }
        lado.Children.Add(lista);
        return lado;
    }

    static Color Mas(Color c, int n) { return Color.FromRgb((byte)Math.Min(255, c.R + n), (byte)Math.Min(255, c.G + n), (byte)Math.Min(255, c.B + n)); }

    // Con varias barras, arriba a la derecha se elige cuál se está ajustando.
    FrameworkElement PildorasBarras()
    {
        var w = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var caja = new Border { Background = new SolidColorBrush(CHundido), CornerRadius = new CornerRadius(9), Padding = new Thickness(2), Child = w, VerticalAlignment = VerticalAlignment.Center };
        foreach (var x in Ordenadas())
        {
            var bx = x;
            bool sel = bx == b;
            var p = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 5, 12, 5), Cursor = Cursors.Hand,
                Background = sel ? new SolidColorBrush(CAzul) : Brushes.Transparent,
                Child = new TextBlock { Text = TextoBarra(bx), FontSize = 12, Foreground = sel ? Brushes.White : new SolidColorBrush(CTexto) }
            };
            p.MouseLeftButtonUp += (s, e) => { if (bx == b) return; Elegir(bx); bx.Mostrar(true); };
            w.Children.Add(p);
        }
        return caja;
    }

    static string TextoBarra(Barra x) { return string.Format(T.X("Barra {0} · {1}", "Bar {0} · {1}"), x.Cfg.Numero, NombreLado(x.Cfg.Lado)); }

    List<Barra> Ordenadas()
    {
        var todas = new List<Barra>(Barra.Todas);
        if (!todas.Contains(b)) todas.Add(b);
        todas.Sort((x, y) => x.Cfg.Numero.CompareTo(y.Cfg.Numero));
        return todas;
    }

    // ---------------------------------------------------------------- Barras
    void PaginaBarras(StackPanel pg)
    {
        var todas = Ordenadas();
        var g = Grupo(pg, T.X("Tus barras", "Your bars"));
        var fichas = new WrapPanel { Margin = new Thickness(14, 14, 4, 4) };
        foreach (var x in todas)
        {
            var bx = x;
            var otras = new List<string>();
            foreach (var y in todas) if (y != bx) otras.Add(y.Cfg.Lado);
            fichas.Children.Add(Ficha(Pantalla(bx.Cfg.Lado, otras), TextoBarra(bx), bx == b, false, () => { if (bx == b) return; Elegir(bx); bx.Mostrar(true); }, 136));
        }
        if (todas.Count < Barra.MaxBarras)
        {
            var mas = new Grid { Width = 112, Height = 64 };
            mas.Children.Add(new Rectangle { RadiusX = 6, RadiusY = 6, Stroke = new SolidColorBrush(CTenue), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 } });
            mas.Children.Add(new TextBlock { Text = "+", FontSize = 30, Foreground = Tenue, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -4, 0, 0) });
            fichas.Children.Add(Ficha(mas, T.X("+ Añadir barra", "+ Add bar"), false, false, () =>
            {
                var nb = Barra.Nueva(b);
                if (nb == null) return;
                Elegir(nb);
                nb.Mostrar(true);
            }, 136));
        }
        g.Children.Add(fichas);
        Nota(pg, todas.Count < Barra.MaxBarras
            ? T.X("Cada barra tiene sus propias apps y ajustes. Una nueva se pone en la orilla libre (máximo 4, una por orilla).",
                  "Each bar has its own apps and settings. A new one goes on a free edge (up to 4, one per edge).")
            : T.X("Ya tienes las 4 barras, una por orilla.", "You have all 4 bars, one per edge."));

        var e = Grupo(pg, TextoBarra(b));
        Poner(e, Fila(T.X("Restablecer sus ajustes", "Reset its settings"), Restablecer(), T.X("Sus apps se quedan.", "Its apps stay.")));
        if (cfg.Numero > 1)
            Poner(e, Fila(T.X("Quitar la barra", "Remove the bar"), DosClics(T.X("Quitar esta barra", "Remove this bar"),
                T.X("¿Seguro? Clic otra vez", "Sure? Click again"), () =>
                {
                    var quitada = b;
                    var otra = Barra.Principal;
                    quitada.QuitarBarra();
                    if (otra != null && otra != quitada) { b = null; Elegir(otra); }
                }), T.X("Se borran esta barra y sus apps.", "This bar and its apps are deleted.")));
    }

    // ---------------------------------------------------------------- Apariencia
    void PaginaApariencia(StackPanel pg)
    {
        var g = Grupo(pg, T.X("Estilo", "Style"));
        var estilos = new WrapPanel { Margin = new Thickness(14, 14, 4, 4) };
        foreach (var es in Config.Estilos) estilos.Children.Add(FichaEstilo(es));
        g.Children.Add(estilos);
        if (Config.Corre(cfg.Estilo))
        {
            Poner(g, Fila(T.X("Velocidad del degradado", "Gradient speed"), Deslizador(2, 20, 22 - cfg.Velocidad, 1,
                v => string.Format(T.X("{0:0} s por vuelta", "{0:0} s per lap"), 22 - v), v => cfg.Velocidad = 22 - v)));
        }
        if (cfg.Estilo.StartsWith("cristal"))
            Poner(g, Fila(T.X("Difuminar lo de atrás", "Blur what's behind"), Interruptor(cfg.Difuminar, v => cfg.Difuminar = v),
                !Barra.VidrioPosible ? T.X("Necesita Windows 11: aquí el cristal se ve sólido.", "Needs Windows 11: here the glass looks solid.")
                : Barra.TransparenciaDeWindows() ? T.X("Vidrio de verdad: lo que hay detrás se ve borroso.", "Real glass: whatever is behind looks blurred.")
                    : T.X("Los efectos de transparencia de Windows están apagados: se ve sólido.", "Windows transparency effects are off: it looks solid.")));
        Poner(g, Fila(T.X("Opacidad del fondo", "Background opacity"), Deslizador(30, 100, cfg.Opacidad, 5, v => v + " %", v => cfg.Opacidad = (int)v)));

        var f = Grupo(pg, T.X("Forma y color", "Shape and color"));
        var formas = new WrapPanel { Margin = new Thickness(14, 14, 4, 4) };
        string[] nf = { T.X("En punta", "Angled"), T.X("Redondeada", "Rounded"), T.X("Recta", "Square") };
        for (int i = 0; i < Config.Formas.Length; i++)
        {
            string fo = Config.Formas[i];
            formas.Children.Add(Ficha(DibujoForma(fo), nf[i], fo == cfg.Forma, false, () => { cfg.Forma = fo; Cambio(); Rehacer(); }, 120));
        }
        f.Children.Add(formas);
        if (!Config.Corre(cfg.Estilo) && cfg.Estilo != "gx") Poner(f, Bloque(T.X("Color de acento", "Accent color"), SelectorColor()));

        var ic = Grupo(pg, T.X("Íconos", "Icons"));
        Poner(ic, Fila(T.X("Tamaño", "Size"), Deslizador(32, 72, cfg.Tamano, 4, v => v + " px", v => cfg.Tamano = (int)v)));
        Poner(ic, Fila(T.X("Ampliación", "Magnification"), Interruptor(cfg.Zoom, v => cfg.Zoom = v), T.X("Los íconos crecen al pasar el mouse.", "Icons grow under the mouse.")));
        Poner(ic, Fila(T.X("Nombres de las apps", "App names"), Opciones(new[] { "pasar", "siempre", "nunca" },
            new[] { T.X("Al pasar", "On hover"), T.X("Siempre", "Always"), T.X("Nunca", "Never") }, cfg.Nombres, v => cfg.Nombres = v)));
        if (Config.Corre(cfg.Estilo))
            Poner(ic, Fila(T.X("Animar el borde", "Animate the border"), Opciones(new[] { "siempre", "abierta", "nunca" },
                new[] { T.X("Siempre", "Always"), T.X("Solo abierta", "Only when open"), T.X("Nunca", "Never") }, cfg.Animar, v => cfg.Animar = v),
                SystemParameters.ClientAreaAnimation ? null : T.X("Las animaciones de Windows están apagadas: el borde no se mueve.", "Windows animations are off: the border stays still.")));
    }

    // ---------------------------------------------------------------- Posición
    void PaginaPosicion(StackPanel pg)
    {
        var g = Grupo(pg, T.X("Posición en la pantalla", "Position on screen"));
        var lados = new WrapPanel { Margin = new Thickness(14, 14, 4, 4) };
        foreach (var l in new[] { "izquierda", "abajo", "derecha", "arriba" })
        {
            string lv = l;
            bool ocupado = !Barra.LadoLibre(lv, b);
            lados.Children.Add(Ficha(Pantalla(lv, null), NombreLado(lv), lv == cfg.Lado, ocupado && lv != cfg.Lado, () => { cfg.Lado = lv; Cambio(); Rehacer(); }, 136));
        }
        g.Children.Add(lados);
        if (Barra.Todas.Count > 1) g.Children.Add(new TextBlock { Text = T.X("Las apagadas ya las usa otra barra.", "Dimmed ones are used by another bar."), Foreground = Tenue, FontSize = 11.5, Margin = new Thickness(16, 0, 16, 10) });
        bool hor = cfg.Lado == "arriba" || cfg.Lado == "abajo";
        Poner(g, Fila(T.X("Lugar en la orilla", "Place on the edge"), Opciones(new[] { "arriba", "centro", "abajo" },
            hor ? new[] { T.X("Izquierda", "Left"), T.X("Centrada", "Centered"), T.X("Derecha", "Right") } : new[] { T.X("Arriba", "Top"), T.X("Centrada", "Centered"), T.X("Abajo", "Bottom") },
            cfg.Altura, v => cfg.Altura = v)));
        var monVal = new List<string> { "principal", "mouse" };
        var monTxt = new List<string> { T.X("Principal", "Main"), T.X("Donde esté el mouse", "Where the mouse is") };
        int k = 1;
        foreach (var m in b.Monitores())
        {
            monVal.Add(m.Nombre);
            monTxt.Add(string.Format("{0} {1} ({2}×{3})", T.X("Monitor", "Display"), k++, m.Ancho, m.Alto));
        }
        Poner(g, Bloque(T.X("Monitor", "Display"), Opciones(monVal.ToArray(), monTxt.ToArray(), cfg.Monitor, v => cfg.Monitor = v)));

        var es = Grupo(pg, T.X("Esconderse", "Hiding"));
        Poner(es, Fila(T.X("Esconderse sola", "Auto-hide"), Interruptor(cfg.Esconder, v => cfg.Esconder = v),
            T.X("Se esconde a una franja en el borde y sale al pasar el mouse.", "Hides to a thin strip on the edge and slides out on hover.")));
        if (cfg.Esconder)
        {
            Poner(es, Fila(T.X("Espera para mostrarse", "Delay before showing"), Deslizador(0, 1000, cfg.RetrasoMostrar, 50, v => v + " ms", v => cfg.RetrasoMostrar = (int)v),
                T.X("Evita que se abra sin querer.", "Avoids opening it by accident.")));
            Poner(es, Fila(T.X("Espera para esconderse", "Delay before hiding"), Deslizador(200, 3000, cfg.RetrasoEsconder, 100, v => v + " ms", v => cfg.RetrasoEsconder = (int)v)));
        }
        Poner(es, Fila(T.X("Ocultarse con pantalla completa", "Hide in full screen"), Interruptor(cfg.OcultarJuegos, v => cfg.OcultarJuegos = v),
            T.X("Con juegos y videos en pantalla completa en su monitor.", "With games and videos in full screen on its display.")));
    }

    // ---------------------------------------------------------------- Apps
    void PaginaApps(StackPanel pg)
    {
        int n = 0;
        foreach (var e in b.Apps.Items) if (!e.Separador) n++;
        var g = Grupo(pg, string.Format(T.X("{0} apps en esta barra", "{0} apps on this bar"), n));
        var texto = new TextBlock
        {
            Text = T.X("Suelta archivos, carpetas o accesos sobre la barra para agregarlos y arrástralos para ordenarlos. Clic derecho en un ícono para cambiar su nombre o su ícono.",
                "Drop files, folders or shortcuts on the bar to add them and drag them to reorder. Right-click an icon to rename it or change its icon."),
            TextWrapping = TextWrapping.Wrap, Foreground = Tenue, Margin = new Thickness(16, 14, 16, 10)
        };
        g.Children.Add(texto);
        var botones = new WrapPanel { Margin = new Thickness(16, 0, 8, 8) };
        botones.Children.Add(Boton(T.X("Agregar app…", "Add app…"), () => { b.AgregarApp(b.Apps.Items.Count); Rehacer(); }));
        botones.Children.Add(Boton(T.X("Importar barra.txt…", "Import barra.txt…"), Importar));
        botones.Children.Add(Boton(T.X("Abrir carpeta de Lateral", "Open Lateral's folder"), () => { try { Process.Start("explorer.exe", "\"" + Barra.Dir.TrimEnd('\\') + "\""); } catch { } }));
        g.Children.Add(botones);

        var c = Grupo(pg, T.X("Carpetas", "Folders"));
        Poner(c, Fila(T.X("Al abrir una carpeta", "When opening a folder"), Opciones(new[] { "barra", "explorador" },
            new[] { T.X("Sus archivos junto a la barra", "Its files next to the bar"), T.X("El Explorador", "File Explorer") }, cfg.Carpetas, v => cfg.Carpetas = v)));
    }

    // ---------------------------------------------------------------- General
    void PaginaGeneral(StackPanel pg)
    {
        var pc = Primera.Cfg;
        var g = Grupo(pg, T.X("Lateral", "Lateral"));
        Poner(g, Fila(T.X("Idioma", "Language"), Opciones(new[] { "auto", "es", "en" }, new[] { T.X("Automático", "Automatic"), "Español", "English" }, pc.Idioma, v => pc.Idioma = v)));
        Poner(g, Fila(T.X("Iniciar con Windows", "Start with Windows"), Interruptor(ConWindows.Activo, v =>
        {
            try { ConWindows.Cambiar(v); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Lateral"); }
        })));
        var a = Grupo(pg, T.X("Actualizaciones", "Updates"));
        Poner(a, Fila(T.X("Actualizar sola", "Update automatically"), Interruptor(pc.Actualizar, v =>
        {
            pc.Actualizar = v;
            if (v) Dispatcher.BeginInvoke((Action)(() => { MostrarActualizacion("buscando"); Primera.RevisarActualizacion(true); }));
        }), T.X("Una vez al día busca en GitHub. Solo instala versiones firmadas por el autor.", "Once a day it checks GitHub. It only installs versions signed by the author.")));
        estadoActualizar = new TextBlock { Foreground = new SolidColorBrush(CAzul), Margin = new Thickness(16, 0, 16, 12), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        a.Children.Add(estadoActualizar);
        Nota(pg, "github.com/amper217/Lateral · MIT");
    }

    // Aplica el cambio a la barra elegida; lo general (idioma, actualizar) se guarda en la barra 1 y el idioma rehace todas.
    void Cambio()
    {
        string antes = T.Idioma;
        T.Idioma = Primera.Cfg.Idioma;
        b.CambiarAjustes();
        if (Primera != b) Primera.CambiarAjustes();
        if (T.Idioma != antes) foreach (var x in Barra.Todas.ToArray()) if (x != b && x != Primera) x.Aplicar();
    }

    // ---------------------------------------------------------------- piezas
    Brush Tenue { get { return new SolidColorBrush(CTenue); } }

    // Un título chico y una tarjeta; las filas se ponen con Poner (llevan una línea entre ellas).
    StackPanel Grupo(StackPanel pg, string titulo)
    {
        pg.Children.Add(new TextBlock { Text = titulo, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Tenue, Margin = new Thickness(4, pg.Children.Count == 0 ? 0 : 20, 0, 8) });
        var dentro = new StackPanel();
        pg.Children.Add(new Border { Background = new SolidColorBrush(CTarjeta), CornerRadius = new CornerRadius(12), Child = dentro, BorderBrush = new SolidColorBrush(CLinea), BorderThickness = new Thickness(1) });
        return dentro;
    }

    void Poner(StackPanel g, FrameworkElement fila)
    {
        if (g.Children.Count > 0) g.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(CLinea), Margin = new Thickness(16, 0, 0, 0) });
        g.Children.Add(fila);
    }

    void Nota(StackPanel pg, string t)
    {
        pg.Children.Add(new TextBlock { Text = t, Foreground = Tenue, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 8, 6, 0) });
    }

    // Etiqueta (y nota) a la izquierda, el control a la derecha.
    FrameworkElement Fila(string etiqueta, FrameworkElement control, string nota = null)
    {
        var g = new Grid { Margin = new Thickness(16, 10, 16, 10), MinHeight = 28 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var izq = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        izq.Children.Add(new TextBlock { Text = etiqueta, FontSize = 13.5, TextWrapping = TextWrapping.Wrap });
        if (nota != null) izq.Children.Add(new TextBlock { Text = nota, Foreground = Tenue, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        g.Children.Add(izq);
        control.VerticalAlignment = VerticalAlignment.Center;
        control.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        return g;
    }

    // Para controles anchos: la etiqueta arriba y el control debajo, a todo lo ancho.
    FrameworkElement Bloque(string etiqueta, FrameworkElement control)
    {
        var sp = new StackPanel { Margin = new Thickness(16, 10, 16, 10) };
        sp.Children.Add(new TextBlock { Text = etiqueta, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 8) });
        sp.Children.Add(control);
        return sp;
    }

    // Una ficha con dibujito y su nombre; la elegida va con borde azul y una palomita.
    Border Ficha(FrameworkElement dibujo, string texto, bool sel, bool apagado, Action alClic, double ancho)
    {
        var sp = new StackPanel();
        dibujo.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(dibujo);
        sp.Children.Add(new TextBlock
        {
            Text = texto, FontSize = 12.5, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal, TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 9, 0, 0)
        });
        var capas = new Grid();
        capas.Children.Add(sp);
        if (sel)
            capas.Children.Add(new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(CAzul), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -6, -2, 0),
                Child = new TextBlock { Text = "✓", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
        var f = new Border
        {
            Width = ancho, Padding = new Thickness(8, 12, 8, 10), Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(10), Child = capas,
            Background = new SolidColorBrush(sel ? Color.FromRgb(0x24, 0x34, 0x4C) : CFicha),
            BorderBrush = new SolidColorBrush(sel ? CAzul : Color.FromRgb(0x46, 0x46, 0x4D)), BorderThickness = new Thickness(sel ? 2 : 1)
        };
        if (apagado) { f.Opacity = 0.35; return f; }
        f.Cursor = Cursors.Hand;
        if (!sel)
        {
            f.MouseEnter += (s, e) => f.BorderBrush = new SolidColorBrush(Color.FromRgb(0x6A, 0x6A, 0x73));
            f.MouseLeave += (s, e) => f.BorderBrush = new SolidColorBrush(Color.FromRgb(0x46, 0x46, 0x4D));
        }
        f.MouseLeftButtonUp += (s, e) => alClic();
        return f;
    }

    // Una pantallita con la barra en su orilla (y las otras barras, tenues).
    static FrameworkElement Pantalla(string lado, List<string> otras)
    {
        var g = new Grid { Width = 112, Height = 64 };
        g.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = new LinearGradientBrush(Color.FromRgb(0x1A, 0x22, 0x36), Color.FromRgb(0x3E, 0x26, 0x4C), 35) });
        var menu = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6, 4, 0, 0) };
        for (int i = 0; i < 3; i++) menu.Children.Add(new Ellipse { Width = 3, Height = 3, Fill = new SolidColorBrush(Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF)), Margin = new Thickness(0, 0, 2, 0) });
        g.Children.Add(menu);
        g.Children.Add(new Border
        {
            Width = 46, Height = 24, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromRgb(0x2C, 0x2F, 0x3B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(0.6)
        });
        if (otras != null) foreach (var o in otras) g.Children.Add(MiniBarra(o, true));
        g.Children.Add(MiniBarra(lado, false));
        return new Border { CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = g };
    }

    static FrameworkElement MiniBarra(string lado, bool tenue)
    {
        bool vertical = lado == "izquierda" || lado == "derecha";
        var sp = new StackPanel { Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal };
        foreach (var c in new[] { "#0A84FF", "#FF9F0A", "#BF5AF2", "#30D158", "#FF375F" })
            sp.Children.Add(new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(1), Background = new SolidColorBrush(Estilos.ColorDe(c, Colors.Gray)) });
        var d = new Border
        {
            Child = sp, Padding = new Thickness(2), CornerRadius = new CornerRadius(3), Opacity = tenue ? 0.3 : 1,
            Background = new SolidColorBrush(Color.FromArgb(0xD0, 0x1C, 0x1C, 0x1E)), BorderBrush = new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(0.6)
        };
        switch (lado)
        {
            case "izquierda": d.HorizontalAlignment = HorizontalAlignment.Left; d.VerticalAlignment = VerticalAlignment.Center; d.Margin = new Thickness(3, 6, 0, 0); break;
            case "derecha": d.HorizontalAlignment = HorizontalAlignment.Right; d.VerticalAlignment = VerticalAlignment.Center; d.Margin = new Thickness(0, 6, 3, 0); break;
            case "arriba": d.HorizontalAlignment = HorizontalAlignment.Center; d.VerticalAlignment = VerticalAlignment.Top; d.Margin = new Thickness(0, 10, 0, 0); break;
            default: d.HorizontalAlignment = HorizontalAlignment.Center; d.VerticalAlignment = VerticalAlignment.Bottom; d.Margin = new Thickness(0, 0, 0, 3); break;
        }
        return d;
    }

    // El contorno de la forma, de pie como una barra.
    static FrameworkElement DibujoForma(string forma)
    {
        var p = new Path
        {
            Data = Estilos.Forma(forma, 1, 1, 34, 70), Stroke = new SolidColorBrush(Color.FromArgb(0xD0, 0xFF, 0xFF, 0xFF)), StrokeThickness = 1.5,
            Fill = new LinearGradientBrush(Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF), 90)
        };
        return new Canvas { Width = 36, Height = 72, Children = { p } };
    }

    // Una barrita de muestra con el estilo, sobre un "escritorio" para que se note la transparencia.
    Border FichaEstilo(string estilo)
    {
        var c = cfg.Copia();
        c.Estilo = estilo;
        var pal = Estilos.Hacer(c, new TranslateTransform(0, 0.12));
        var mini = new Grid { Width = 84, Height = 200 };
        var decor = new Canvas();
        Estilos.Dibujar(decor, 84, 200, c, pal, false);
        mini.Children.Add(decor);
        var iconos = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var col in new[] { "#FF2D55", "#30E06A", "#20D5FF" })
            iconos.Children.Add(new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 5, 0, 5), Background = new SolidColorBrush(Estilos.ColorDe(col, Colors.Gray)) });
        mini.Children.Add(iconos);
        string[] nombres = { "Gamer RGB", "Aurora", T.X("Atardecer", "Sunset"), T.X("Océano", "Ocean"), "Gamer GX", T.X("Neón", "Neon"), T.X("Oscuro", "Dark"), T.X("Claro", "Light"),
            T.X("Cristal", "Glass"), T.X("Cristal oscuro", "Smoked glass"), T.X("Cristal blanco", "Frosted glass") };
        var fondo = new Border
        {
            Width = 72, Height = 96, CornerRadius = new CornerRadius(6),
            Background = new LinearGradientBrush(Color.FromRgb(0x2A, 0x4A, 0x75), Color.FromRgb(0x7B, 0x4A, 0x7E), 30),
            Child = new Viewbox { Width = 34, Height = 82, Child = mini }
        };
        return Ficha(fondo, nombres[Array.IndexOf(Config.Estilos, estilo)], estilo == cfg.Estilo, false, () => { cfg.Estilo = estilo; Cambio(); Rehacer(); }, 104);
    }

    // Botones juntos (control segmentado): el elegido va en azul.
    FrameworkElement Opciones(string[] valores, string[] textos, string actual, Action<string> alElegir, Func<string, bool> apagado = null)
    {
        var w = new WrapPanel();
        for (int i = 0; i < valores.Length; i++)
        {
            string v = valores[i];
            bool sel = v == actual;
            var p = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 5, 12, 5),
                Background = sel ? new SolidColorBrush(CAzul) : Brushes.Transparent,
                Child = new TextBlock { Text = textos[i], FontSize = 12.5, Foreground = sel ? Brushes.White : new SolidColorBrush(CTexto) }
            };
            if (!sel && apagado != null && apagado(v)) { p.Opacity = 0.35; w.Children.Add(p); continue; }
            p.Cursor = Cursors.Hand;
            if (!sel)
            {
                p.MouseEnter += (s, e) => p.Background = new SolidColorBrush(CBoton);
                p.MouseLeave += (s, e) => p.Background = Brushes.Transparent;
            }
            p.MouseLeftButtonUp += (s, e) => { if (v == actual) return; alElegir(v); Cambio(); Rehacer(); };
            w.Children.Add(p);
        }
        return new Border { Background = new SolidColorBrush(CHundido), CornerRadius = new CornerRadius(9), Padding = new Thickness(2), Child = w };
    }

    FrameworkElement Deslizador(double min, double max, double valor, double paso, Func<int, string> texto, Action<double> alCambiar)
    {
        var g = new StackPanel { Orientation = Orientation.Horizontal };
        var s = new Slider
        {
            Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, valor)), Width = 200, TickFrequency = paso, IsSnapToTickEnabled = true,
            IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center, Focusable = false
        };
        var t = new TextBlock { Text = texto((int)Math.Round(s.Value)), Foreground = Tenue, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MinWidth = 78, TextAlignment = TextAlignment.Right };
        s.ValueChanged += (o, e) => { t.Text = texto((int)Math.Round(e.NewValue)); alCambiar(Math.Round(e.NewValue)); Cambio(); };
        g.Children.Add(s); g.Children.Add(t);
        return g;
    }

    FrameworkElement Interruptor(bool valor, Action<bool> alCambiar)
    {
        var bola = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Brushes.White, HorizontalAlignment = valor ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(2),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Opacity = 0.3 }
        };
        var p = new Border
        {
            Width = 44, Height = 24, CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand,
            Background = new SolidColorBrush(valor ? CVerde : Color.FromRgb(0x4A, 0x4A, 0x52)), Child = bola
        };
        p.MouseLeftButtonUp += (s, e) => { alCambiar(!valor); Cambio(); Rehacer(); };
        return p;
    }

    Border Boton(string texto, Action alClic)
    {
        var bt = new Border
        {
            CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand,
            Background = new SolidColorBrush(CBoton), Child = new TextBlock { Text = texto }
        };
        bt.MouseEnter += (s, e) => bt.Background = new SolidColorBrush(Color.FromRgb(0x48, 0x48, 0x50));
        bt.MouseLeave += (s, e) => bt.Background = new SolidColorBrush(CBoton);
        if (alClic != null) bt.MouseLeftButtonUp += (s, e) => alClic();
        return bt;
    }

    FrameworkElement SelectorColor()
    {
        var w = new WrapPanel();
        foreach (var hex in Colores)
        {
            string h = hex;
            bool sel = string.Equals(h, cfg.Acento, StringComparison.OrdinalIgnoreCase);
            var m = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 3, 7, 3), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Estilos.ColorDe(h, Colors.Gray)), BorderBrush = Brushes.White, BorderThickness = new Thickness(sel ? 2.5 : 0)
            };
            m.MouseLeftButtonUp += (s, e) => { cfg.Acento = h; Cambio(); Rehacer(); };
            w.Children.Add(m);
        }
        var tb = new TextBox
        {
            Text = cfg.Acento, Width = 84, Margin = new Thickness(4, 3, 0, 3), Padding = new Thickness(6, 3, 6, 3), VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(CHundido), Foreground = new SolidColorBrush(CTexto), BorderBrush = new SolidColorBrush(CLinea), CaretBrush = Brushes.White,
            ToolTip = T.X("Cualquier color: #RRGGBB", "Any color: #RRGGBB")
        };
        Action aplicar = () =>
        {
            string v = tb.Text.Trim();
            if (!v.StartsWith("#")) v = "#" + v;
            if (Config.EsColor(v) && !string.Equals(v, cfg.Acento, StringComparison.OrdinalIgnoreCase)) { cfg.Acento = v.ToUpperInvariant(); Cambio(); Rehacer(); }
        };
        tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) aplicar(); };
        tb.LostFocus += (s, e) => aplicar();
        w.Children.Add(tb);
        return w;
    }

    // Restablecer pide dos clics: el primero solo pregunta. Si la barra tenía una orilla que otra no usa, la conserva.
    FrameworkElement Restablecer()
    {
        return DosClics(T.X("Restablecer ajustes", "Reset settings"), T.X("¿Seguro? Clic otra vez", "Sure? Click again"), () =>
        {
            string lado = cfg.Lado;
            cfg.Restablecer();
            if (cfg.Numero > 1 || !Barra.LadoLibre(cfg.Lado, b)) cfg.Lado = lado;
            Cambio();
            Rehacer();
        });
    }

    FrameworkElement DosClics(string texto, string pregunta, Action accion)
    {
        var t = new TextBlock { Text = texto };
        var bt = Boton("", null);
        bt.Child = t;
        bt.Margin = new Thickness(0);
        bool pregunto = false;
        var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        tm.Tick += (s, e) => { tm.Stop(); pregunto = false; t.Text = texto; t.Foreground = new SolidColorBrush(CTexto); };
        bt.MouseLeftButtonUp += (s, e) =>
        {
            if (!pregunto)
            {
                pregunto = true;
                t.Text = pregunta;
                t.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x80, 0x80));
                tm.Start();
                return;
            }
            tm.Stop();
            accion();
        };
        return bt;
    }

    void Importar()
    {
        var d = new OpenFileDialog { Title = T.X("Importar la barra.txt de tu barra anterior", "Import barra.txt from your previous bar"), Filter = "barra.txt|barra.txt|" + T.X("Textos", "Text files") + "|*.txt" };
        if (d.ShowDialog(this) != true) return;
        try
        {
            int n = b.Apps.Importar(d.FileName, cfg);
            b.GuardarApps();
            Cambio();
            Rehacer();
            MessageBox.Show(this, string.Format(T.X("Listo: importé {0} apps con sus íconos.", "Done: imported {0} apps with their icons."), n), "Lateral");
        }
        catch (Exception ex) { MessageBox.Show(this, T.X("No pude importarla: ", "Couldn't import it: ") + ex.Message, "Lateral"); }
    }

    public void MostrarActualizacion(string res)
    {
        if (estadoActualizar == null) return;
        string t;
        if (res == "buscando") t = T.X("Buscando una versión nueva…", "Looking for a new version…");
        else if (res.StartsWith("al día")) t = T.X("Estás al día.", "You're up to date.");
        else if (res.StartsWith("lista la")) t = T.X("Hay versión nueva: se instala cuando la barra se esconda.", "There's a new version: it installs when the bar hides.");
        else if (res.StartsWith("solo se actualiza")) t = T.X("Solo se actualiza la copia instalada (Lateral.exe).", "Only the installed copy (Lateral.exe) updates itself.");
        else if (res.StartsWith("error")) t = T.X("No pude revisar. ¿Hay internet?", "Couldn't check. Are you online?");
        else t = T.X("No hay una versión firmada nueva.", "No new signed version.");
        estadoActualizar.Text = t;
        estadoActualizar.Visibility = Visibility.Visible;
    }
}
