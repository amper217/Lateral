// La ventana de Ajustes, con la cara de Lateral: un riel a la izquierda con la forma de la barra (sus esquinas en
// punta), las opciones a la derecha en tarjetas cortadas igual.
// El color de los detalles es el acento de la barra que se ajusta. Cada cambio se aplica al momento.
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
    Barra b;          // la barra que se está ajustando
    Config cfg;
    ScrollViewer rollo;
    TextBlock estadoActualizar;
    public FrameworkElement Contenido;   // toda la ventana (para las pruebas)
    static string seccion = "apariencia";
    static readonly Dictionary<string, double> desplazado = new Dictionary<string, double>();

    static readonly Color CFondo = Color.FromRgb(0x0F, 0x11, 0x16), CRiel = Color.FromRgb(0x14, 0x17, 0x1F), CTarjeta = Color.FromRgb(0x17, 0x1A, 0x23),
        CTrazo = Color.FromRgb(0x27, 0x2B, 0x38), CTexto = Color.FromRgb(0xE8, 0xEB, 0xF2), CTenue = Color.FromRgb(0x80, 0x88, 0x9D),
        CFicha = Color.FromRgb(0x1C, 0x20, 0x2A), CBoton = Color.FromRgb(0x1F, 0x23, 0x2F), CApagado = Color.FromRgb(0x2A, 0x2F, 0x3C);
    static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");
    static readonly string[] Colores = {
        "#6E82FF", "#3D7BFF", "#0072FF", "#20D5FF", "#00E5FF", "#28D7C4", "#00F5A0", "#30E06A", "#9BE22D", "#D4F03C", "#FFE620",
        "#FFC23D", "#FF9F0A", "#FF6A3D", "#FF3B30", "#FA1E4E", "#FF4F7B", "#FF4FA8", "#E040FB", "#C03BFF", "#8E5CFF", "#B9A6FF",
        "#FFB3C7", "#FFD6A5", "#A8E6CF", "#A0C4FF", "#C9CED8", "#FFFFFF", "#000000" };

    static readonly string[] Secciones = { "barras", "cenit", "apariencia", "posicion", "apps", "general" };
    static readonly string[] Glifos = { "", "\uE706", "", "", "", "" };

    public VentanaAjustes(Barra barra)
    {
        b = barra; cfg = barra.Cfg;
        Width = 860; Height = 700; MinWidth = 720; MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(CFondo);
        Foreground = new SolidColorBrush(CTexto);
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        try { Icon = Estilos.DibujoIcono(64); } catch { }
        SourceInitialized += (s, e) =>
        {
            int si = 1;   // barra de título oscura (Windows 10 20H1+ y 11)
            try { Win.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref si, 4); } catch { }
        };
        Rehacer();
    }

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
        rollo = null;
        Rehacer();
    }

    public string Seccion { get { return seccion; } }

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
            case "cenit": return "Cenit";
            case "apariencia": return T.X("Apariencia", "Look");
            case "posicion": return T.X("Posición", "Position");
            case "apps": return "Apps";
            default: return "General";
        }
    }

    // Cada sección con un título que dice para qué es.
    static string TituloSeccion(string s, out string sub)
    {
        switch (s)
        {
            case "barras": sub = T.X("Hasta cuatro, una por orilla. Cada una con sus apps.", "Up to four, one per edge. Each with its own apps."); return T.X("Tus barras", "Your bars");
            case "cenit": sub = T.X("Una sola, arriba de la pantalla: la app de enfrente, el uso de la PC, la música y la hora.", "Just one, at the top of the screen: the app in front, PC usage, music and the time."); return "Cenit";
            case "posicion": sub = T.X("En qué orilla vive, en qué monitor y cuándo se esconde.", "Which edge it lives on, which display and when it hides."); return T.X("Dónde vive", "Where it lives");
            case "apps": sub = T.X("Lo que lleva y cómo se abren las carpetas.", "What it carries and how folders open."); return T.X("Qué lleva", "What it carries");
            case "general": sub = T.X("Idioma, arranque, actualizaciones y consumo de todo Lateral.", "Language, startup, updates and resource use for all of Lateral."); return T.X("Todo Lateral", "All of Lateral");
            default: sub = T.X("Estilo, forma, color e íconos.", "Style, shape, color and icons."); return T.X("Cómo se ve", "How it looks");
        }
    }

    // El acento de la barra; si es muy oscuro para leerse sobre el fondo, uno violeta.
    Color A
    {
        get
        {
            var c = Estilos.ColorDe(cfg.Acento, Color.FromRgb(0x8E, 0x5C, 0xFF));
            double l = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
            return l < 0.3 ? Color.FromRgb(0x8E, 0x5C, 0xFF) : c;
        }
    }

    SolidColorBrush Pincel(Color c, byte alfa = 255) { return new SolidColorBrush(Color.FromArgb(alfa, c.R, c.G, c.B)); }
    Brush Tenue { get { return new SolidColorBrush(CTenue); } }

    public void Rehacer()
    {
        Title = "Lateral — " + T.X("Ajustes", "Settings");
        double off = rollo != null ? rollo.VerticalOffset : (desplazado.ContainsKey(seccion) ? desplazado[seccion] : 0);
        var raiz = new Grid { Resources = Piezas() };
        raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        raiz.Children.Add(Riel());

        // Centro: un resplandor del acento arriba a la izquierda, el título y las tarjetas.
        var centro = new Grid();
        Grid.SetColumn(centro, 1);
        centro.Children.Add(new Border
        {
            Background = new RadialGradientBrush(Color.FromArgb(0x26, A.R, A.G, A.B), Color.FromArgb(0, A.R, A.G, A.B))
            { Center = new Point(0.05, 0), GradientOrigin = new Point(0.05, 0), RadiusX = 0.8, RadiusY = 0.55 },
            IsHitTestVisible = false
        });
        var der = new DockPanel();
        var cabeza = new StackPanel { Margin = new Thickness(36, 28, 36, 14) };
        DockPanel.SetDock(cabeza, Dock.Top);
        int n = Array.IndexOf(Secciones, seccion) + 1;
        cabeza.Children.Add(new TextBlock { Text = n.ToString("00") + "  /  " + NombreSeccion(seccion).ToUpperInvariant(), FontFamily = Mono, FontSize = 11.5, Foreground = Pincel(A) });
        string sub;
        cabeza.Children.Add(new TextBlock { Text = TituloSeccion(seccion, out sub), FontSize = 28, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 2) });
        cabeza.Children.Add(new TextBlock { Text = sub, Foreground = Tenue, FontSize = 13 });
        // Con varias barras, aquí se elige cuál se ajusta.
        var todas = Ordenadas();
        if (todas.Count > 1 && seccion != "general" && seccion != "cenit")
        {
            var w = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
            foreach (var x in todas)
            {
                var bx = x;
                bool sel = bx == b;
                var chip = new Border
                {
                    Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand,
                    Background = sel ? Pincel(A, 0x30) : new SolidColorBrush(CBoton), BorderBrush = sel ? Pincel(A) : new SolidColorBrush(CTrazo), BorderThickness = new Thickness(1),
                    Child = new TextBlock { Text = TextoBarra(bx), FontSize = 12 }
                };
                chip.MouseLeftButtonUp += (o, e) => { if (bx == b) return; Elegir(bx); bx.Mostrar(true); };
                w.Children.Add(chip);
            }
            cabeza.Children.Add(w);
        }
        der.Children.Add(cabeza);
        var pagina = new StackPanel { Margin = new Thickness(36, 4, 36, 32) };
        switch (seccion)
        {
            case "barras": PaginaBarras(pagina); break;
            case "cenit": PaginaCenit(pagina); break;
            case "posicion": PaginaPosicion(pagina); break;
            case "apps": PaginaApps(pagina); break;
            case "general": PaginaGeneral(pagina); break;
            default: PaginaApariencia(pagina); break;
        }
        rollo = new ScrollViewer { Content = pagina, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        der.Children.Add(rollo);
        centro.Children.Add(der);
        raiz.Children.Add(centro);

        Contenido = raiz;
        Content = raiz;
        rollo.ScrollToVerticalOffset(off);
    }

    // Para las vistas previas del README: la ventana entera en una sección, sin mostrarse.
    public FrameworkElement Captura(string s)
    {
        IrA(s);
        var r = (FrameworkElement)Content;
        Content = null;
        return r;
    }

    // Deslizador con un rombo del acento y barras de desplazamiento finas.
    ResourceDictionary Piezas()
    {
        var d = new ResourceDictionary();
        string ac = string.Format("#{0:X2}{1:X2}{2:X2}", A.R, A.G, A.B);
        const string ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
        try
        {
            d.Add(typeof(Slider), System.Windows.Markup.XamlReader.Parse(
                "<Style " + ns + " TargetType='Slider'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>" +
                "<Grid Height='22' Background='Transparent'><Border Height='2' Background='#2E3342' VerticalAlignment='Center'/>" +
                "<Track x:Name='PART_Track'><Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'><RepeatButton.Template>" +
                "<ControlTemplate TargetType='RepeatButton'><Border Height='2' Background='" + ac + "'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False'><RepeatButton.Template>" +
                "<ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Grid Width='18' Height='18' Background='Transparent'>" +
                "<Rectangle Width='11' Height='11' Fill='" + ac + "' Stroke='White' StrokeThickness='1.5' RenderTransformOrigin='0.5,0.5'><Rectangle.RenderTransform><RotateTransform Angle='45'/></Rectangle.RenderTransform></Rectangle>" +
                "</Grid></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>"));
            d.Add(typeof(ScrollBar), System.Windows.Markup.XamlReader.Parse(
                "<Style " + ns + " TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#3A4050' Margin='2,0'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "</Track></ControlTemplate></Setter.Value></Setter></Style>"));
        }
        catch { }
        return d;
    }

    // ---------------------------------------------------------------- formas cortadas
    // Un fondo con las esquinas en punta de Lateral (grande arriba a la izquierda y abajo a la derecha) que se
    // redibuja con el tamaño. El Path va en un Canvas para no estorbar al acomodo.
    static Grid Cortada(UIElement contenido, Brush relleno, Brush trazo, double grande, double chico, double grosor = 1)
    {
        var g = new Grid();
        var p = new Path { Fill = relleno, Stroke = trazo, StrokeThickness = grosor };
        var lienzo = new Canvas();
        lienzo.Children.Add(p);
        g.Children.Add(lienzo);
        g.Children.Add(contenido);
        g.Tag = p;
        g.SizeChanged += (s, e) =>
        {
            double h = grosor / 2, w = e.NewSize.Width - grosor, al = e.NewSize.Height - grosor;
            if (w > 1 && al > 1) p.Data = Estilos.Chaflan(h, h, w, al, Math.Min(grande, Math.Min(w, al) / 2), Math.Min(chico, Math.Min(w, al) / 2));
        };
        return g;
    }

    // ---------------------------------------------------------------- el riel de la izquierda
    FrameworkElement Riel()
    {
        var lista = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        for (int i = 0; i < Secciones.Length; i++)
        {
            string s = Secciones[i];
            bool sel = s == seccion;
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = Glifos[i], FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 19,
                Foreground = sel ? Pincel(A) : new SolidColorBrush(CTexto), HorizontalAlignment = HorizontalAlignment.Center
            });
            sp.Children.Add(new TextBlock
            {
                Text = NombreSeccion(s), FontSize = 10.5, Margin = new Thickness(0, 5, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = sel ? new SolidColorBrush(CTexto) : Tenue, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal
            });
            var capa = new Grid();
            var fondo = Cortada(sp, sel ? Pincel(A, 0x22) : Brushes.Transparent, sel ? Pincel(A, 0x90) : Brushes.Transparent, 9, 4);
            capa.Children.Add(fondo);
            if (sel) capa.Children.Add(new Rectangle { Width = 3, Height = 24, Fill = Pincel(A), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-9, 0, 0, 0) });
            var it = new Border { Width = 72, Height = 64, Margin = new Thickness(0, 3, 0, 3), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = capa };
            if (!sel)
            {
                var pth = (Path)fondo.Tag;
                it.MouseEnter += (o, e) => pth.Fill = new SolidColorBrush(CFicha);
                it.MouseLeave += (o, e) => pth.Fill = Brushes.Transparent;
            }
            it.MouseLeftButtonUp += (o, e) => IrA(s);
            lista.Children.Add(it);
        }
        var riel = new DockPanel { Background = new SolidColorBrush(CRiel) };
        var logo = new Image { Source = Estilos.DibujoIcono(64), Width = 30, Height = 30, Margin = new Thickness(0, 22, 0, 18) };
        DockPanel.SetDock(logo, Dock.Top);
        riel.Children.Add(logo);
        var ver = new TextBlock { Text = "v" + Actualizador.Actual.ToString(3), FontFamily = Mono, FontSize = 10.5, Foreground = Tenue, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) };
        DockPanel.SetDock(ver, Dock.Bottom);
        riel.Children.Add(ver);
        riel.Children.Add(lista);
        // Una línea fina del lado del contenido.
        var g = new Grid();
        g.Children.Add(riel);
        g.Children.Add(new Border { Width = 1, Background = new SolidColorBrush(CTrazo), HorizontalAlignment = HorizontalAlignment.Right });
        return g;
    }

    static string NombreEstilo(string e)
    {
        string[] nombres = { "Gamer RGB", "Aurora", T.X("Atardecer", "Sunset"), T.X("Océano", "Ocean"), "Gamer GX", T.X("Neón", "Neon"), T.X("Oscuro", "Dark"), T.X("Claro", "Light"),
            T.X("Cristal", "Glass"), T.X("Cristal oscuro", "Smoked glass"), T.X("Cristal blanco", "Frosted glass"),
            T.X("Madera", "Wood"), T.X("Agua", "Water"), "Metal", T.X("Tierra", "Earth"), "Lava", T.X("Hielo", "Ice") };
        int i = Array.IndexOf(Config.Estilos, e);
        return i >= 0 ? nombres[i] : e;
    }

    static string NombreForma(string f)
    {
        return f == "redondeada" ? T.X("Redondeada", "Rounded") : f == "recta" ? T.X("Recta", "Square") : T.X("En punta", "Angled");
    }

    static string TextoBarra(Barra x) { return string.Format(T.X("Barra {0} · {1}", "Bar {0} · {1}"), x.Cfg.Numero, NombreLado(x.Cfg.Lado)); }

    List<Barra> Ordenadas()
    {
        var todas = new List<Barra>(Barra.Todas);
        if (!todas.Contains(b)) todas.Add(b);
        todas.Sort((x, y) => x.Cfg.Numero.CompareTo(y.Cfg.Numero));
        return todas;
    }

    // ---------------------------------------------------------------- 01 Barras
    void PaginaBarras(StackPanel pg)
    {
        var todas = Ordenadas();
        var g = Grupo(pg, T.X("Tus barras", "Your bars"));
        var fichas = new WrapPanel { Margin = new Thickness(16, 16, 6, 6) };
        foreach (var x in todas)
        {
            var bx = x;
            var otras = new List<string>();
            foreach (var y in todas) if (y != bx) otras.Add(y.Cfg.Lado);
            fichas.Children.Add(Ficha(Pantalla(bx.Cfg.Lado, otras), TextoBarra(bx), bx == b, false, () => { if (bx == b) return; Elegir(bx); bx.Mostrar(true); }, 140));
        }
        if (todas.Count < Barra.MaxBarras)
        {
            var mas = new Grid { Width = 112, Height = 64 };
            mas.Children.Add(new Rectangle { Stroke = Pincel(A, 0xA0), StrokeThickness = 1.2, StrokeDashArray = new DoubleCollection { 4, 3 } });
            mas.Children.Add(new TextBlock { Text = "+", FontSize = 28, Foreground = Pincel(A), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -4, 0, 0) });
            fichas.Children.Add(Ficha(mas, T.X("+ Añadir barra", "+ Add bar"), false, false, () =>
            {
                var nb = Barra.Nueva(b);
                if (nb == null) return;
                Elegir(nb);
                nb.Mostrar(true);
            }, 140));
        }
        g.Children.Add(fichas);
        Nota(pg, todas.Count < Barra.MaxBarras
            ? T.X("Cada barra tiene sus propias apps y ajustes. Una nueva se pone en la orilla libre.", "Each bar has its own apps and settings. A new one goes on a free edge.")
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

    // ---------------------------------------------------------------- 02 Cenit (la barra de arriba; hay una sola)
    void PaginaCenit(StackPanel pg)
    {
        var pc = Primera.Cfg;
        var g = Grupo(pg, "Cenit");
        Poner(g, Fila(T.X("Mostrar Cenit", "Show Cenit"), Interruptor(pc.Superior, v => pc.Superior = v),
            T.X("Arriba de la pantalla, en el monitor principal. Aparta su espacio y se esconde con los juegos en pantalla completa (la tecla Windows la trae).",
                "At the top of the main display. It reserves its space and hides with full-screen games (the Windows key brings it back).")));
        Poner(g, Fila(T.X("Esconderse sola", "Auto-hide"), Interruptor(pc.CenitEsconder, v => pc.CenitEsconder = v),
            T.X("Queda una franja finita arriba; sale al llevar el mouse a la orilla. Así no aparta espacio.", "Leaves a thin strip at the top; it slides out when the mouse reaches the edge. It doesn't reserve space then.")));

        // Temas: los que guardaste. Clic para ponerlo; la × lo borra.
        var te = Grupo(pg, T.X("Temas", "Themes"));
        var fichas = new WrapPanel { Margin = new Thickness(16, 14, 6, 4) };
        var propios = TemasCenit.Propios();
        if (propios.Count == 0)
            fichas.Children.Add(new TextBlock { Text = T.X("Aún no tienes temas. Deja Cenit como te guste y guárdalo con un nombre.", "No themes yet. Set Cenit up the way you like and save it with a name."), Foreground = Tenue, FontSize = 12, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap });
        foreach (var tm in propios)
        {
            var tema = tm;
            bool mio = true;
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = tema.Key, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });
            var chip = new Border
            {
                Padding = new Thickness(12, 6, mio ? 6 : 12, 6), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(CBoton), BorderBrush = new SolidColorBrush(CTrazo), BorderThickness = new Thickness(1), Child = sp,
                ToolTip = T.X("Ponerle este tema a Cenit", "Apply this theme to Cenit")
            };
            chip.MouseEnter += (o, e) => chip.BorderBrush = Pincel(A);
            chip.MouseLeave += (o, e) => chip.BorderBrush = new SolidColorBrush(CTrazo);
            chip.MouseLeftButtonUp += (o, e) => { if (e.Handled) return; pc.PonerTemaCenit(tema.Value); Cambio(); Rehacer(); };
            if (mio)
            {
                var x = new TextBlock { Text = "  ×", FontSize = 13, Foreground = Tenue, VerticalAlignment = VerticalAlignment.Center, ToolTip = T.X("Borrar este tema", "Delete this theme") };
                x.MouseLeftButtonUp += (o, e) => { e.Handled = true; TemasCenit.Borrar(tema.Key); Rehacer(); };
                sp.Children.Add(x);
            }
            fichas.Children.Add(chip);
        }
        te.Children.Add(fichas);
        var nombreTema = new TextBox
        {
            Width = 170, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(CFondo), Foreground = new SolidColorBrush(CTexto), BorderBrush = new SolidColorBrush(CTrazo), CaretBrush = Brushes.White,
            ToolTip = T.X("Nombre del tema", "Theme name")
        };
        var acciones = new WrapPanel();
        acciones.Children.Add(nombreTema);
        acciones.Children.Add(Boton(T.X("Guardar como tema", "Save as theme"), () =>
        {
            if (TemasCenit.Limpiar(nombreTema.Text).Length == 0) { nombreTema.Focus(); return; }
            TemasCenit.Guardar(nombreTema.Text, pc.TemaCenit()); Rehacer();
        }));
        acciones.Children.Add(Boton(T.X("Copiar para otra PC", "Copy for another PC"), () =>
        {
            string n = TemasCenit.Limpiar(nombreTema.Text);
            try { Clipboard.SetText(TemasCenit.ParaCopiar(n.Length > 0 ? n : T.X("Mi Cenit", "My Cenit"), pc.TemaCenit())); } catch { }
        }));
        acciones.Children.Add(Boton(T.X("Pegar tema", "Paste theme"), () =>
        {
            string n, datos;
            string t = null;
            try { if (Clipboard.ContainsText()) t = Clipboard.GetText(); } catch { }
            if (!TemasCenit.DeTexto(t, out n, out datos)) { MessageBox.Show(T.X("No hay un tema de Cenit copiado.", "There's no Cenit theme copied."), "Lateral"); return; }
            TemasCenit.Guardar(n, datos); pc.PonerTemaCenit(datos); Cambio(); Rehacer();
        }));
        Poner(te, Bloque(T.X("Tu tema", "Your theme"), acciones));

        var co = Grupo(pg, T.X("Colores", "Colors"));
        var estTxt = new List<string>();
        foreach (var e in Config.Estilos) estTxt.Add(NombreEstilo(e));
        Poner(co, Bloque(T.X("Estilo", "Style"), Opciones(Config.Estilos, estTxt.ToArray(), pc.CenitEstilo == "barra" ? pc.Estilo : pc.CenitEstilo, v =>
        {
            // Un estilo nuevo se ve completo: el fondo, las letras y la línea vuelven a los suyos.
            pc.CenitEstilo = v; pc.CenitFondo = ""; pc.CenitTexto = ""; pc.CenitLinea = "";
        })));
        Poner(co, Bloque(T.X("Color de fondo", "Background color"), SelectorColor(() => pc.CenitFondo, v => pc.CenitFondo = v, T.X("Del estilo", "Style's"))));
        Poner(co, Fila(T.X("Transparencia", "Transparency"), Deslizador(0, 90, pc.CenitTransparencia, 5, v => v + " %", v => pc.CenitTransparencia = (int)v),
            T.X("Con más transparencia se ve más lo de atrás.", "More transparency shows more of what's behind.")));
        Poner(co, Bloque(T.X("Color de las letras", "Text color"), SelectorColor(() => pc.CenitTexto, v => pc.CenitTexto = v, T.X("Automático", "Automatic"))));
        Poner(co, Bloque(T.X("Color de la línea", "Line color"), SelectorColor(() => pc.CenitLinea, v => pc.CenitLinea = v, T.X("Del estilo", "Style's"))));

        var fo = Grupo(pg, T.X("Forma", "Shape"));
        Poner(fo, Fila(T.X("Flotante", "Floating"), Interruptor(pc.CenitIsla, v => pc.CenitIsla = v),
            T.X("Separada de las orillas, con esquinas redondeadas y sombra.", "Away from the edges, with rounded corners and a shadow.")));
        if (pc.CenitIsla) Poner(fo, Fila(T.X("Esquinas", "Corners"), Deslizador(0, 16, pc.CenitRadio, 1, v => v + " px", v => pc.CenitRadio = (int)v)));
        Poner(fo, Fila(T.X("Alto", "Height"), Deslizador(22, 44, pc.CenitAlto, 1, v => v + " px", v => pc.CenitAlto = (int)v)));
        Poner(fo, Fila(T.X("Grosor de la línea", "Line thickness"), Deslizador(0, 4, pc.CenitLineaGrosor, 1, v => v == 0 ? T.X("sin línea", "no line") : v + " px", v => pc.CenitLineaGrosor = (int)v)));
        Poner(fo, Fila(T.X("Lugar de la línea", "Line position"), Opciones(new[] { "abajo", "arriba" }, new[] { T.X("Abajo", "Bottom"), T.X("Arriba", "Top") }, pc.CenitLineaLugar, v => pc.CenitLineaLugar = v)));

        var le = Grupo(pg, T.X("Letra", "Text"));
        Poner(le, Bloque(T.X("Tipo de letra", "Font"), Opciones(Config.Fuentes, new[] { "Segoe UI", "Segoe UI Variable", "Bahnschrift", "Cascadia Mono", "Consolas", "Georgia" }, pc.CenitFuente, v => pc.CenitFuente = v)));
        Poner(le, Fila(T.X("Tamaño", "Size"), Deslizador(10, 16, pc.CenitLetra, 1, v => v + " pt", v => pc.CenitLetra = (int)v)));
        Poner(le, Fila(T.X("Negritas", "Bold"), Interruptor(pc.CenitNegritas, v => pc.CenitNegritas = v)));

        var m = Grupo(pg, T.X("Qué muestra", "What it shows"));
        Poner(m, Fila(T.X("Nombre de la app de enfrente", "Name of the app in front"), Interruptor(pc.SupApp, v => pc.SupApp = v)));
        Poner(m, Fila(T.X("Música que suena", "Music playing"), Interruptor(pc.SupMusica, v => pc.SupMusica = v), T.X("Clic para pausar o seguir; la flecha pasa a la siguiente.", "Click to pause or play; the arrow skips to the next one.")));
        Poner(m, Fila(T.X("Íconos ocultos", "Hidden icons"), Interruptor(pc.SupOcultos, v => pc.SupOcultos = v), T.X("La flecha abre los íconos de la bandeja de Windows (Discord, Steam…).", "The arrow opens the Windows tray icons (Discord, Steam…).")));
        Poner(m, Fila(T.X("Portapapeles", "Clipboard"), Interruptor(pc.SupPortapapeles, v => pc.SupPortapapeles = v), T.X("Guarda lo último que copias (hasta 10) y lo que fijes. Lo privado de los administradores de contraseñas no se guarda.", "Keeps the last things you copy (up to 10) and whatever you pin. Private items from password managers are skipped.")));
        Poner(m, Fila(T.X("Cambiar audífonos y altavoz", "Switch headphones and speaker"), Interruptor(pc.SupAudio, v => pc.SupAudio = v), T.X("Un clic pasa el sonido a la otra salida; clic derecho para elegir entre todas.", "One click moves the sound to the other output; right-click to choose among all.")));
        Poner(m, Fila(T.X("Red, volumen y batería", "Network, volume and battery"), Interruptor(pc.SupSistema, v => pc.SupSistema = v), T.X("Clic para los ajustes rápidos de Windows; la rueda del mouse sobre el volumen lo sube o lo baja.", "Click for Windows quick settings; the mouse wheel over the volume turns it up or down.")));
        Poner(m, Fila(T.X("Fecha", "Date"), Interruptor(pc.SupFecha, v => pc.SupFecha = v), T.X("Clic en la hora para el calendario y las notificaciones.", "Click the time for the calendar and notifications.")));
        if (pc.SupFecha)
        {
            var hoy = DateTime.Now;
            var fechas = new string[Config.FormatosFecha.Length];
            for (int i = 0; i < fechas.Length; i++)
            {
                var cf = new Config(System.IO.Path.GetTempPath()) { SupFecha = true, CenitFecha = Config.FormatosFecha[i] };
                string h = BarraSuperior.Hora(hoy, cf);
                fechas[i] = h.Substring(0, h.IndexOf("   ", StringComparison.Ordinal));
            }
            Poner(m, Fila(T.X("Cómo se ve la fecha", "Date format"), Opciones(Config.FormatosFecha, fechas, pc.CenitFecha, v => pc.CenitFecha = v)));
        }
        Poner(m, Fila(T.X("Reloj de 24 horas", "24-hour clock"), Interruptor(pc.Sup24, v => pc.Sup24 = v)));
        Poner(m, Fila(T.X("Segundos", "Seconds"), Interruptor(pc.SupSegundos, v => pc.SupSegundos = v)));

        var u = Grupo(pg, T.X("Uso de la PC", "PC usage"));
        Poner(u, Fila(T.X("Uso de la CPU", "CPU usage"), Interruptor(pc.SupCpu, v => pc.SupCpu = v), T.X("Clic en el uso de la PC para abrir el Administrador de tareas.", "Click the PC usage to open Task Manager.")));
        Poner(u, Fila(T.X("RAM en uso", "RAM in use"), Interruptor(pc.SupRam, v => pc.SupRam = v)));
        Poner(u, Fila(T.X("Uso de la GPU", "GPU usage"), Interruptor(pc.SupGpu, v => pc.SupGpu = v)));
        Poner(u, Fila(T.X("Memoria de video (VRAM)", "Video memory (VRAM)"), Interruptor(pc.SupVram, v => pc.SupVram = v)));
        Poner(u, Fila(T.X("Velocidad de la red", "Network speed"), Interruptor(pc.SupVel, v => pc.SupVel = v), T.X("Bajada y subida en este momento.", "Download and upload right now.")));
        Poner(u, Fila(T.X("Espacio libre en el disco", "Free disk space"), Interruptor(pc.SupDisco, v => pc.SupDisco = v), T.X("El disco donde está Windows.", "The drive Windows is on.")));

        var d = Grupo(pg, T.X("Dónde va cada cosa", "Where each part goes"));
        var lug = new[] { T.X("Izquierda", "Left"), T.X("Centro", "Center"), T.X("Derecha", "Right") };
        Poner(d, Fila(T.X("App de enfrente", "App in front"), Opciones(Config.Lugares, lug, pc.LugarApp, v => pc.LugarApp = v)));
        Poner(d, Fila(T.X("Uso de la PC", "PC usage"), Opciones(Config.Lugares, lug, pc.LugarUso, v => pc.LugarUso = v)));
        Poner(d, Fila(T.X("Música", "Music"), Opciones(Config.Lugares, lug, pc.LugarMusica, v => pc.LugarMusica = v)));
        Poner(d, Fila(T.X("Íconos, audio, red y batería", "Icons, audio, network and battery"), Opciones(Config.Lugares, lug, pc.LugarBandeja, v => pc.LugarBandeja = v)));
        Poner(d, Fila(T.X("Fecha y hora", "Date and time"), Opciones(Config.Lugares, lug, pc.LugarReloj, v => pc.LugarReloj = v)));
        Nota(pg, T.X("Si algo choca con otra app que dibuja en la esquina (como las estadísticas de NVIDIA), muévelo al centro.",
            "If something clashes with another app drawing in the corner (like NVIDIA's statistics), move it to the center."));
    }

    // ---------------------------------------------------------------- 03 Apariencia
    void PaginaApariencia(StackPanel pg)
    {
        var g = Grupo(pg, T.X("Estilo", "Style"));
        var estilos = new WrapPanel { Margin = new Thickness(16, 16, 6, 6) };
        foreach (var es in Config.Estilos) estilos.Children.Add(FichaEstilo(es));
        g.Children.Add(estilos);
        if (Config.Corre(cfg.Estilo))
        {
            Poner(g, Fila(T.X("Velocidad del degradado", "Gradient speed"), Deslizador(2, 20, 22 - cfg.Velocidad, 1,
                v => string.Format(T.X("{0:0} s por vuelta", "{0:0} s per lap"), 22 - v), v => cfg.Velocidad = 22 - v)));
            Poner(g, Fila(T.X("Animar el borde", "Animate the border"), Opciones(new[] { "siempre", "abierta", "nunca" },
                new[] { T.X("Siempre", "Always"), T.X("Solo abierta", "Only when open"), T.X("Nunca", "Never") }, cfg.Animar, v => cfg.Animar = v),
                SystemParameters.ClientAreaAnimation ? null : T.X("Las animaciones de Windows están apagadas: el borde no se mueve.", "Windows animations are off: the border stays still.")));
        }
        if (cfg.Estilo.StartsWith("cristal"))
            Poner(g, Fila(T.X("Difuminar lo de atrás", "Blur what's behind"), Interruptor(cfg.Difuminar, v => cfg.Difuminar = v),
                !Barra.VidrioPosible ? T.X("Necesita Windows 11: aquí el cristal se ve sólido.", "Needs Windows 11: here the glass looks solid.")
                : Barra.TransparenciaDeWindows() ? T.X("Vidrio de verdad: lo que hay detrás se ve borroso.", "Real glass: whatever is behind looks blurred.")
                    : T.X("Los efectos de transparencia de Windows están apagados: se ve sólido.", "Windows transparency effects are off: it looks solid.")));
        if (!Materiales.Es(cfg.Estilo))
            Poner(g, Fila(T.X("Opacidad del fondo", "Background opacity"), Deslizador(30, 100, cfg.Opacidad, 5, v => v + " %", v => cfg.Opacidad = (int)v)));

        var f = Grupo(pg, T.X("Forma y color", "Shape and color"));
        var formas = new WrapPanel { Margin = new Thickness(16, 16, 6, 6) };
        foreach (var fo in Config.Formas)
        {
            string fv = fo;
            formas.Children.Add(Ficha(DibujoForma(fv), NombreForma(fv), fv == cfg.Forma, false, () => { cfg.Forma = fv; Cambio(); Rehacer(); }, 112));
        }
        f.Children.Add(formas);
        Poner(f, Fila(T.X("Grosor del borde", "Border thickness"), Deslizador(0, 6, cfg.Borde, 1, v => v == 0 ? T.X("del estilo", "style's") : v + " px", v => cfg.Borde = v)));
        if (!Config.Corre(cfg.Estilo) && cfg.Estilo != "gx" && !Materiales.Es(cfg.Estilo)) Poner(f, Bloque(T.X("Color de acento", "Accent color"), SelectorColor()));

        var st = Grupo(pg, "Sticker");
        Poner(st, Fila(T.X("Mostrar un sticker", "Show a sticker"), Interruptor(cfg.Sticker != "", v => cfg.Sticker = v ? Stickers.Nombres[0] : ""),
            T.X("Una criatura que se asoma por la orilla de la barra. Puede quedar encima de otras ventanas.",
                "A creature peeking over the edge of the bar. It may sit on top of other windows.")));
        if (cfg.Sticker != "" && cfg.Lado == "arriba")
            Nota(pg, T.X("En la barra de arriba no sale el sticker: no tiene orilla donde asomarse.", "The sticker doesn't show on a top bar: there's no edge to peek over."));
        if (cfg.Sticker != "")
        {
            Poner(st, Fila(T.X("Dibujo", "Art"), Opciones(Stickers.Versiones, new[] { T.X("Ilustrado", "Illustrated"), "Pixel art" }, cfg.StickerVersion, v => cfg.StickerVersion = v)));
            var lista = new WrapPanel { Margin = new Thickness(16, 16, 6, 6) };
            foreach (var n in Stickers.Nombres)
            {
                string nv = n;
                var im = new Image { Source = Stickers.Imagen(nv, cfg.StickerVersion), Width = 64, Height = 64, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
                lista.Children.Add(Ficha(im, Stickers.Texto(nv), nv == cfg.Sticker, false, () => { cfg.Sticker = nv; Cambio(); Rehacer(); }, 100));
            }
            st.Children.Add(lista);
        }

        var ic = Grupo(pg, T.X("Íconos", "Icons"));
        Poner(ic, Fila(T.X("Tamaño", "Size"), Deslizador(32, 72, cfg.Tamano, 4, v => v + " px", v => cfg.Tamano = (int)v)));
        Poner(ic, Fila(T.X("Zoom al pasar el mouse", "Zoom on hover"), Interruptor(cfg.Zoom, v => cfg.Zoom = v), T.X("El ícono crece y sus vecinos lo acompañan.", "The icon grows and its neighbors follow.")));
        Poner(ic, Fila(T.X("Separación entre íconos", "Space between icons"), Deslizador(0, 20, cfg.Separacion, 1, v => v + " px", v => cfg.Separacion = (int)v)));
        Poner(ic, Fila(T.X("Al abrir una app", "When opening an app"), Opciones(new[] { "rebote", "brillo", "nada" },
            new[] { T.X("Rebote", "Bounce"), T.X("Destello", "Flash"), T.X("Nada", "None") }, cfg.Animacion, v => cfg.Animacion = v)));
        Poner(ic, Fila(T.X("Si no caben todos", "If they don't all fit"), Opciones(new[] { "achicar", "desplazar" },
            new[] { T.X("Se achican", "They shrink"), T.X("Se desplazan", "They scroll") }, cfg.Desborde, v => cfg.Desborde = v),
            cfg.Desborde == "achicar" ? T.X("Los íconos se hacen más chicos hasta caber en la orilla.", "Icons get smaller until they fit on the edge.")
                : T.X("Se quedan de su tamaño y se recorren con la rueda del mouse.", "They keep their size and scroll with the mouse wheel.")));
        Poner(ic, Fila(T.X("Nombres de las apps", "App names"), Opciones(new[] { "pasar", "siempre", "nunca" },
            new[] { T.X("Al pasar", "On hover"), T.X("Siempre", "Always"), T.X("Nunca", "Never") }, cfg.Nombres, v => cfg.Nombres = v)));
    }

    // ---------------------------------------------------------------- 03 Posición
    void PaginaPosicion(StackPanel pg)
    {
        var g = Grupo(pg, T.X("Orilla", "Edge"));
        var lados = new WrapPanel { Margin = new Thickness(16, 16, 6, 6) };
        foreach (var l in new[] { "izquierda", "abajo", "derecha", "arriba" })
        {
            string lv = l;
            bool ocupado = !Barra.LadoLibre(lv, b);
            lados.Children.Add(Ficha(Pantalla(lv, null), NombreLado(lv), lv == cfg.Lado, ocupado && lv != cfg.Lado, () => { cfg.Lado = lv; Cambio(); Rehacer(); }, 140));
        }
        g.Children.Add(lados);
        if (Barra.Todas.Count > 1) g.Children.Add(new TextBlock { Text = T.X("Las apagadas ya las usa otra barra.", "Dimmed ones are used by another bar."), Foreground = Tenue, FontSize = 11.5, Margin = new Thickness(18, 0, 18, 12) });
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
            monTxt.Add(string.Format("{0} {1} · {2}×{3}", T.X("Monitor", "Display"), k++, m.Ancho, m.Alto));
        }
        Poner(g, Bloque(T.X("Monitor", "Display"), Opciones(monVal.ToArray(), monTxt.ToArray(), cfg.Monitor, v => cfg.Monitor = v)));

        var es = Grupo(pg, T.X("Esconderse", "Hiding"));
        Poner(es, Fila(T.X("Esconderse sola", "Auto-hide"), Interruptor(cfg.Esconder, v => cfg.Esconder = v),
            T.X("Se esconde a una franja en el borde y sale al pasar el mouse.", "Hides to a thin strip on the edge and slides out on hover.")));
        if (!cfg.Esconder)
            Poner(es, Fila(T.X("Apartar su espacio", "Reserve its space"), Interruptor(cfg.Reservar, v => cfg.Reservar = v),
                T.X("Como la barra de tareas: las ventanas maximizadas no la tapan y lo que se acomoda en la orilla de la pantalla queda encima de ella.", "Like the taskbar: maximized windows don't cover it, and anything that sits on the screen edge stays above it.")));
        if (cfg.Esconder)
        {
            Poner(es, Fila(T.X("Espera para mostrarse", "Delay before showing"), Deslizador(0, 1000, cfg.RetrasoMostrar, 50, v => v + " ms", v => cfg.RetrasoMostrar = (int)v),
                T.X("Evita que se abra sin querer.", "Avoids opening it by accident.")));
            Poner(es, Fila(T.X("Espera para esconderse", "Delay before hiding"), Deslizador(200, 3000, cfg.RetrasoEsconder, 100, v => v + " ms", v => cfg.RetrasoEsconder = (int)v)));
        }
        var atajos = new string[Barra.Atajos.Length];
        for (int i = 0; i < atajos.Length; i++) atajos[i] = Barra.NombreAtajo(Barra.Atajos[i]);
        var pc = Primera.Cfg;
        Poner(es, Bloque(T.X("Atajo para mostrar u ocultar", "Shortcut to show or hide"), Opciones(Barra.Atajos, atajos, pc.Atajo, v => pc.Atajo = v)));
        if (Barra.AtajoError != null && pc.Atajo != "nada")
            es.Children.Add(new TextBlock { Text = Barra.AtajoError, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x80, 0x80)), FontSize = 11.5, Margin = new Thickness(18, 0, 18, 12), TextWrapping = TextWrapping.Wrap });
        Poner(es, Fila(T.X("Ocultarse con pantalla completa", "Hide in full screen"), Interruptor(cfg.OcultarJuegos, v => cfg.OcultarJuegos = v),
            T.X("Con juegos y videos en pantalla completa en su monitor.", "With games and videos in full screen on its display.")));
    }

    // ---------------------------------------------------------------- 04 Apps
    void PaginaApps(StackPanel pg)
    {
        int n = 0;
        foreach (var e in b.Apps.Items) if (!e.Separador) n++;
        var g = Grupo(pg, string.Format(T.X("{0} apps en esta barra", "{0} apps on this bar"), n));
        g.Children.Add(new TextBlock
        {
            Text = T.X("Suelta archivos, carpetas o accesos sobre la barra para agregarlos y arrástralos para ordenarlos. Clic derecho en un ícono para cambiar su nombre o su ícono.",
                "Drop files, folders or shortcuts on the bar to add them and drag them to reorder. Right-click an icon to rename it or change its icon."),
            TextWrapping = TextWrapping.Wrap, Foreground = Tenue, Margin = new Thickness(18, 16, 18, 12)
        });
        var botones = new WrapPanel { Margin = new Thickness(18, 0, 8, 10) };
        botones.Children.Add(Boton(T.X("Agregar app…", "Add app…"), () => { b.AgregarApp(b.Apps.Items.Count); Rehacer(); }));
        botones.Children.Add(Boton(T.X("Importar barra.txt…", "Import barra.txt…"), Importar));
        botones.Children.Add(Boton(T.X("Exportar barra.txt…", "Export barra.txt…"), Exportar));
        botones.Children.Add(Boton(T.X("Abrir carpeta de Lateral", "Open Lateral's folder"), () => { try { Process.Start("explorer.exe", "\"" + Barra.Dir.TrimEnd('\\') + "\""); } catch { } }));
        g.Children.Add(botones);
        Poner(g, Fila(T.X("Quitar del escritorio lo que sueltes", "Remove what you drop from the desktop"), Interruptor(cfg.QuitarDelEscritorio, v => cfg.QuitarDelEscritorio = v),
            T.X("Un acceso que arrastras del escritorio a la barra se guarda en Lateral y deja de verse en el escritorio. Si lo quitas de la barra, vuelve.",
                "A shortcut you drag from the desktop to the bar is kept in Lateral and no longer shows on the desktop. Remove it from the bar and it comes back.")));

        var ab = Grupo(pg, T.X("Apps abiertas", "Open apps"));
        Poner(ab, Fila(T.X("Puntito en las apps abiertas", "Dot on open apps"), Interruptor(cfg.Indicador, v => cfg.Indicador = v), T.X("Como en un dock: sabes qué está abierto.", "Like a dock: you see what's open.")));
        Poner(ab, Fila(T.X("Mostrar las que no están en la barra", "Show the ones not on the bar"), Interruptor(cfg.Abiertas, v => cfg.Abiertas = v),
            T.X("Como la barra de tareas: cada programa abierto sale al final con su ícono. Clic derecho para fijarlo.", "Like the taskbar: every open program shows up at the end with its icon. Right-click to pin it.")));
        if (cfg.Abiertas)
        {
            // Dónde van: al final, o antes de alguno de los últimos grupos (los grupos los separan los separadores).
            var items = b.Apps.Items;
            var seps = new List<int>();
            for (int i = 0; i < items.Count; i++) if (items[i].Separador) seps.Add(i);
            var valores = new List<string> { "0" };
            var textos = new List<string> { T.X("Al final", "At the end") };
            for (int k = seps.Count; k >= 1; k--)
            {
                int desde = seps[seps.Count - k] + 1;
                var nombres = new List<string>();
                for (int i = desde; i < items.Count && !items[i].Separador && nombres.Count < 2; i++) nombres.Add(items[i].Nombre);
                if (nombres.Count == 0) continue;
                valores.Add(k.ToString());
                textos.Add(T.X("Antes de ", "Before ") + string.Join(", ", nombres) + (k > 1 ? "…" : ""));
            }
            string actual = Math.Min(cfg.AbiertasLugar, seps.Count).ToString();
            Poner(ab, Fila(T.X("Dónde van", "Where they go"), Opciones(valores.ToArray(), textos.ToArray(), actual, v => cfg.AbiertasLugar = int.Parse(v)),
                seps.Count == 0 ? T.X("Pon un separador entre tus apps (clic derecho en un ícono > Agregar separador) para dejarlas en medio de dos grupos.", "Add a separator between your apps (right-click an icon > Add separator) to place them between two groups.")
                    : T.X("Los separadores dividen tu barra en grupos: las apps abiertas pueden ir entre ellos.", "Separators split your bar into groups: open apps can go between them.")));
        }
        Poner(ab, Fila(T.X("Vista de sus ventanas", "Preview its windows"), Interruptor(cfg.VistaVentanas, v => cfg.VistaVentanas = v),
            T.X("Al pasar el mouse por una app abierta, una vista en vivo de cada ventana: clic para ir a ella, ✕ para cerrarla.", "Hover an open app to see a live preview of each window: click to go to it, ✕ to close it.")));
        Poner(ab, Fila(T.X("Clic en una app abierta", "Click on an open app"), Opciones(new[] { "traer", "nueva" },
            new[] { T.X("Trae su ventana", "Brings its window"), T.X("Abre otra", "Opens another") }, cfg.AlClic, v => cfg.AlClic = v),
            cfg.AlClic == "traer" ? T.X("Si ya está enfrente, se minimiza; con varias ventanas, pasa a la siguiente.", "If it's already in front, it minimizes; with several windows, it moves to the next.") : null));

        var pl = Grupo(pg, T.X("Pilas", "Stacks"));
        pl.Children.Add(new TextBlock
        {
            Text = T.X("Una pila junta varias apps en un solo ícono que se abre como el panel de una carpeta. Suelta apps sobre ella o usa «Mover a la pila» en el clic derecho de una app.",
                "A stack groups several apps in one icon that opens like a folder's panel. Drop apps on it or use \"Move to stack\" in an app's right-click menu."),
            TextWrapping = TextWrapping.Wrap, Foreground = Tenue, Margin = new Thickness(18, 16, 18, 10)
        });
        var bp = new WrapPanel { Margin = new Thickness(18, 0, 8, 10) };
        bp.Children.Add(Boton(T.X("+ Nueva pila", "+ New stack"), () =>
        {
            string nom = Pedir.Texto(T.X("Nueva pila", "New stack"), T.X("¿Cómo se llama la pila?", "Name the stack:"), T.X("Pila", "Stack"));
            if (nom != null) { b.NuevaPila(nom); Rehacer(); }
        }));
        pl.Children.Add(bp);

        // Accesos que no son un archivo cualquiera: la Papelera, PowerShell y los del sistema.
        var es = Grupo(pg, T.X("Accesos especiales", "Special shortcuts"));
        var fichas = new WrapPanel { Margin = new Thickness(16, 16, 6, 6) };
        for (int k = 0; k < Lista.Especiales.Length; k++)
        {
            string que = Lista.Especiales[k];
            bool ya = b.Apps.Tiene(que);
            FrameworkElement dibujo;
            if (que == "papelera") dibujo = new Image { Source = Estilos.Papelera(A, false), Width = 44, Height = 44 };
            else if (que == "panel") dibujo = new Image { Source = IconoDe(Lista.RutaPanel), Width = 40, Height = 40, Margin = new Thickness(2) };
            else if (que != "powershell" && que != "powershell_admin") dibujo = new Image { Source = Especial.Dibujo("lateral:" + que, A), Width = 44, Height = 44 };
            else
            {
                var g2 = new Grid { Width = 44, Height = 44 };
                g2.Children.Add(new Image { Source = IconoPowerShell(), Width = 40, Height = 40 });
                if (que == "powershell_admin")
                    g2.Children.Add(new Border
                    {
                        Width = 18, Height = 18, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xC2, 0x3D)),
                        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                        Child = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                    });
                dibujo = g2;
            }
            string nombre = Lista.NombreEspecial(que);
            fichas.Children.Add(Ficha(dibujo, ya ? nombre + " ✓" : nombre, false, ya, () =>
            {
                b.Apps.Agregar(b.Apps.CrearEspecial(que), b.Apps.Items.Count);
                b.GuardarApps();
                b.Aplicar();
                Rehacer();
            }, 132));
        }
        es.Children.Add(fichas);
        es.Children.Add(new TextBlock
        {
            Text = T.X("La Papelera se abre con clic y se vacía con clic derecho. Apagar y Reiniciar preguntan antes. Cualquier app puede abrirse siempre como administrador: clic derecho en su ícono.",
                "The Recycle Bin opens with a click and empties with a right-click. Shut down and Restart ask first. Any app can always open as administrator: right-click its icon."),
            Foreground = Tenue, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 0, 18, 14)
        });

        // Carpetas (o archivos) por su ruta o soltándolas aquí mismo.
        var ag = Grupo(pg, T.X("Agregar carpetas", "Add folders"));
        var zona = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 22), IsHitTestVisible = false };
        zona.Children.Add(new TextBlock { Text = "\uE8B7", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 26, Foreground = Pincel(A), HorizontalAlignment = HorizontalAlignment.Center });
        zona.Children.Add(new TextBlock { Text = T.X("Suelta aquí carpetas o archivos", "Drop folders or files here"), FontSize = 13.5, Margin = new Thickness(0, 8, 0, 2), HorizontalAlignment = HorizontalAlignment.Center });
        zona.Children.Add(new TextBlock { Text = T.X("Se agregan al final de la barra.", "They're added to the end of the bar."), Foreground = Tenue, FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center });
        var marcoZona = new Grid { Margin = new Thickness(18, 16, 18, 8), AllowDrop = true, Background = Pincel(A, 0x0C) };
        var raya = new Rectangle { Stroke = Pincel(A, 0x90), StrokeThickness = 1.2, StrokeDashArray = new DoubleCollection { 4, 3 } };
        marcoZona.Children.Add(raya);
        marcoZona.Children.Add(zona);
        marcoZona.DragEnter += (o, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { marcoZona.Background = Pincel(A, 0x26); raya.Stroke = Pincel(A); } };
        marcoZona.DragLeave += (o, e) => { marcoZona.Background = Pincel(A, 0x0C); raya.Stroke = Pincel(A, 0x90); };
        marcoZona.DragOver += (o, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        marcoZona.Drop += (o, e) =>
        {
            var archivos = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (archivos == null || archivos.Length == 0) return;
            b.AgregarArchivos(archivos, b.Apps.Items.Count);
            avisoRuta = string.Format(T.X("Agregué {0} a la barra.", "Added {0} to the bar."), archivos.Length == 1 ? System.IO.Path.GetFileName(archivos[0].TrimEnd('\\')) : archivos.Length.ToString());
            Rehacer();
        };
        ag.Children.Add(marcoZona);
        var filaRuta = new DockPanel { Margin = new Thickness(18, 6, 18, 6) };
        var agregar = Boton(T.X("Agregar", "Add"), null);
        agregar.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(agregar, Dock.Right);
        filaRuta.Children.Add(agregar);
        var ruta = new TextBox
        {
            Padding = new Thickness(8, 6, 8, 6), VerticalContentAlignment = VerticalAlignment.Center, FontFamily = Mono, FontSize = 12.5, Tag = "ruta",
            Background = new SolidColorBrush(CFondo), Foreground = new SolidColorBrush(CTexto), BorderBrush = new SolidColorBrush(CTrazo), CaretBrush = Brushes.White,
            ToolTip = T.X("Por ejemplo C:\\Users\\tú\\Documentos o %USERPROFILE%\\Descargas", "For example C:\\Users\\you\\Documents or %USERPROFILE%\\Downloads")
        };
        filaRuta.Children.Add(ruta);
        ag.Children.Add(new TextBlock { Text = T.X("O escribe o pega la ruta:", "Or type or paste the path:"), Margin = new Thickness(18, 8, 18, 0), FontSize = 13.5 });
        ag.Children.Add(filaRuta);
        var aviso = new TextBlock { Margin = new Thickness(18, 0, 18, 14), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        if (avisoRuta != null) { aviso.Text = avisoRuta; aviso.Foreground = Pincel(A); avisoRuta = null; }
        else aviso.Visibility = Visibility.Collapsed;
        ag.Children.Add(aviso);
        Action conRuta = () =>
        {
            string error = AgregarRuta(ruta.Text);
            if (error == null) { Rehacer(); return; }
            aviso.Text = error;
            aviso.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x80, 0x80));
            aviso.Visibility = Visibility.Visible;
        };
        agregar.MouseLeftButtonUp += (o, e) => conRuta();
        ruta.KeyDown += (o, e) => { if (e.Key == Key.Enter) conRuta(); };

        var c = Grupo(pg, T.X("Carpetas", "Folders"));
        Poner(c, Fila(T.X("Al abrir una carpeta", "When opening a folder"), Opciones(new[] { "barra", "explorador" },
            new[] { T.X("Sus archivos junto a la barra", "Its files next to the bar"), T.X("El Explorador", "File Explorer") }, cfg.Carpetas, v => cfg.Carpetas = v)));
        if (cfg.Carpetas == "barra")
        {
            Poner(c, Fila(T.X("Columnas del panel", "Panel columns"), Deslizador(3, 6, cfg.PanelColumnas, 1, v => v.ToString(), v => cfg.PanelColumnas = (int)v)));
            Poner(c, Fila(T.X("Ordenar por", "Sort by"), Opciones(Barra.OrdenesDeCarpeta, Barra.TextosDeOrden(), cfg.PanelOrden, v => { cfg.PanelOrden = v; cfg.PanelInverso = false; }),
                T.X("También se cambia en el propio panel; ahí un segundo clic lo invierte.", "You can also change it in the panel itself; a second click there reverses it.")));
            Poner(c, Fila(T.X("Al revés", "Reversed"), Interruptor(cfg.PanelInverso, v => cfg.PanelInverso = v), Barra.TextoDeOrden(cfg.PanelOrden, cfg.PanelInverso)));
            Poner(c, Fila(T.X("Carpetas primero", "Folders first"), Interruptor(cfg.PanelCarpetasPrimero, v => cfg.PanelCarpetasPrimero = v),
                T.X("Apagado, carpetas y archivos van mezclados en el mismo orden.", "Off, folders and files are mixed in the same order.")));
            Poner(c, Fila(T.X("Mostrar archivos ocultos", "Show hidden files"), Interruptor(cfg.PanelOcultos, v => cfg.PanelOcultos = v)));
        }
    }

    // ---------------------------------------------------------------- 05 General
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
        Poner(g, Fila(T.X("Ícono junto al reloj", "Icon next to the clock"), Interruptor(pc.IconoBandeja, v => { pc.IconoBandeja = v; IconoBandeja.Aplicar(v); }),
            T.X("Clic para abrir Ajustes; clic derecho para mostrar u ocultar, buscar actualización, reiniciar o cerrar Lateral.", "Click to open Settings; right-click to show or hide, check for updates, restart or quit Lateral.")));
        Poner(g, Fila(T.X("Ocultar la barra de tareas de Windows", "Hide the Windows taskbar"), Interruptor(pc.OcultarTareas, v => pc.OcultarTareas = v),
            T.X("Mientras Lateral esté abierta. Al salir vuelve como estaba.", "While Lateral is open. It comes back as it was when you quit.")));
        var a = Grupo(pg, T.X("Actualizaciones", "Updates"));
        Poner(a, Fila(T.X("Actualizar sola", "Update automatically"), Interruptor(pc.Actualizar, v =>
        {
            pc.Actualizar = v;
            if (v) Dispatcher.BeginInvoke((Action)(() => { MostrarActualizacion("buscando"); Primera.RevisarActualizacion(true); }));
        }), T.X("Una vez al día busca una versión nueva. Solo instala versiones firmadas por el autor.", "Once a day it looks for a new version. It only installs versions signed by the author.")));
        var buscar = Boton(T.X("Buscar actualización", "Check for updates"), () =>
        {
            MostrarActualizacion("buscando");
            Primera.BuscarActualizacionAhora();
        });
        buscar.Margin = new Thickness(0);
        Poner(a, Fila(T.X("Buscar ahora", "Check now"), buscar, UltimaBusqueda(pc)));
        estadoActualizar = new TextBlock { Foreground = Pincel(A), Margin = new Thickness(18, 0, 18, 12), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        a.Children.Add(estadoActualizar);

        // Los topes de consumo (Topes.cs): automáticos según la PC, o a mano. Cada cambio se aplica al momento.
        var co = Grupo(pg, T.X("Consumo", "Resource use"));
        Poner(co, Fila(T.X("Limitar el consumo", "Limit resource use"), Interruptor(pc.ConTopes, v => { pc.ConTopes = v; Topes.Aplicar(pc); }),
            T.X("Lateral nunca gasta más de lo que diga aquí. Lo que abres desde ella no se limita.", "Lateral never uses more than what's set here. Apps you open from it aren't limited.")));
        if (!pc.ConTopes) return;
        int nuc = Environment.ProcessorCount;
        long ram = Topes.RamDeLaPC();
        var rec = Topes.Recomendado(ram, nuc);
        Func<double, string> nucleos = n => n.ToString("0.#") + " " + (n == 1 ? T.X("núcleo", "core") : T.X("núcleos", "cores"));
        Poner(co, Fila(T.X("Límites", "Limits"), Opciones(new[] { "auto", "mano" }, new[] { T.X("Automáticos", "Automatic"), T.X("A mano", "Manual") }, pc.TopesAMano ? "mano" : "auto", v =>
        {
            pc.TopesAMano = v == "mano";
            // A mano se empieza desde lo recomendado para esta PC (lo que ya se había tocado se respeta).
            if (pc.TopeMemoria < 0) pc.TopeMemoria = rec.MemoriaMB;
            if (pc.TopeProcesador < 0) pc.TopeProcesador = rec.Decimas;
            if (pc.VigiaMemoria < 0) pc.VigiaMemoria = rec.VigiaMB;
            if (pc.VigiaProcesador < 0) pc.VigiaProcesador = rec.VigiaPct;
            Topes.Aplicar(pc);
        }), string.Format(T.X("Lo recomendado para esta PC ({0} GB de memoria, {1} núcleos lógicos): {2} MB en reposo y {3} como máximo; se reinicia sola si pasa de {4} MB o si en reposo gasta más de {5}.",
            "Recommended for this PC ({0} GB of memory, {1} logical cores): {2} MB at rest and {3} at most; it restarts itself over {4} MB, or if it uses more than {5} at rest."),
            Math.Round(ram / 1024.0), nuc, rec.MemoriaMB, nucleos(rec.Nucleos), rec.VigiaMB, nucleos(rec.VigiaPct / 100.0))));
        if (!pc.TopesAMano) return;
        string sinTope = T.X("sin tope", "no cap"), nunca = T.X("nunca", "never");
        Poner(co, Fila(T.X("Modo eficiencia en reposo", "Efficiency mode at rest"), Interruptor(pc.TopeEficiencia, v => { pc.TopeEficiencia = v; Topes.Aplicar(pc); }),
            T.X("Cuando no la tocas, Windows le baja la velocidad y la pasa a los núcleos de bajo consumo. Despierta al instante.", "When you're not touching it, Windows slows it down and moves it to the low-power cores. It wakes instantly.")));
        Poner(co, Fila(T.X("Memoria física en reposo", "Physical memory at rest"), Deslizador(60, 320, pc.TopeMemoria == 0 ? 320 : pc.TopeMemoria, 20,
            v => v >= 320 ? sinTope : v + " MB", v => { pc.TopeMemoria = v >= 320 ? 0 : (int)v; Topes.Aplicar(pc); }),
            T.X("Lo más que puede tener en la RAM cuando no la tocas; el resto pasa al archivo de paginación. Muy bajo, tarda en despertar.", "The most it may keep in RAM when you're not touching it; the rest goes to the page file. Too low and it's slow to wake.")));
        int tope = Math.Min(2 * nuc, 32);
        Poner(co, Fila(T.X("Procesador como máximo", "CPU at most"), Deslizador(1, tope + 1, pc.TopeProcesador == 0 ? tope + 1 : pc.TopeProcesador / 5, 1,
            v => v > tope ? sinTope : nucleos(v / 2.0), v => { pc.TopeProcesador = v > tope ? 0 : (int)v * 5; Topes.Aplicar(pc); }),
            string.Format(T.X("De los {0} núcleos lógicos de esta PC. Es un tope duro: muy bajo, la barra se traba cuando lo alcanza.", "Out of this PC's {0} logical cores. It's a hard cap: too low and the bar stutters when it hits it."), nuc)));
        Poner(co, Fila(T.X("Reiniciarse si la memoria pasa de", "Restart if memory goes over"), Deslizador(100, 650, pc.VigiaMemoria == 0 ? 650 : pc.VigiaMemoria, 50,
            v => v >= 650 ? nunca : v + " MB", v => { pc.VigiaMemoria = v >= 650 ? 0 : (int)v; Topes.Aplicar(pc); }),
            T.X("Cinco minutos seguidos por encima es una fuga. Se reinicia sola en reposo, como mucho cada seis horas; solo se pierde lo copiado sin fijar.", "Five minutes in a row above it means a leak. It restarts itself at rest, every six hours at most; only unpinned clipboard items are lost.")));
        Poner(co, Fila(T.X("Reiniciarse si en reposo gasta más de", "Restart if at rest it uses more than"), Deslizador(1, 11, pc.VigiaProcesador == 0 ? 11 : pc.VigiaProcesador / 10, 1,
            v => v > 10 ? nunca : nucleos(v / 10.0), v => { pc.VigiaProcesador = v > 10 ? 0 : (int)v * 10; Topes.Aplicar(pc); }),
            T.X("Tres minutos seguidos, sin contar el borde animado.", "Three minutes in a row, not counting the animated border.")));
    }

    // El ícono de PowerShell sacado del programa (una vez).
    static ImageSource iconoPowerShell;
    static readonly Dictionary<string, ImageSource> iconosDe = new Dictionary<string, ImageSource>();
    static ImageSource IconoDe(string ruta)
    {
        ImageSource r;
        if (iconosDe.TryGetValue(ruta, out r)) return r;
        try { r = global::Iconos.Extraer(ruta); } catch { }
        iconosDe[ruta] = r;
        return r;
    }

    static ImageSource IconoPowerShell()
    {
        if (iconoPowerShell == null)
        {
            try { iconoPowerShell = global::Iconos.Extraer(Lista.RutaPowerShell); } catch { }
            if (iconoPowerShell == null) iconoPowerShell = Estilos.Letra("P", Estilos.Hacer(new Config(Barra.Dir), new TranslateTransform()));
        }
        return iconoPowerShell;
    }

    string avisoRuta;   // lo que se dice tras agregar (sobrevive a Rehacer)

    // Agrega una carpeta o archivo por su ruta. Devuelve null si salió bien o el motivo si no.
    public string AgregarRuta(string texto)
    {
        string r = (texto ?? "").Trim().Trim('"').Trim();
        if (r.Length == 0) return T.X("Escribe la ruta de una carpeta.", "Type the path of a folder.");
        string real = Environment.ExpandEnvironmentVariables(r);
        if (!System.IO.Directory.Exists(real) && !System.IO.File.Exists(real)) return T.X("No encuentro esa ruta: ", "Can't find that path: ") + r;
        if (real.Length > 3) real = real.TrimEnd('\\');
        b.AgregarArchivos(new[] { real }, b.Apps.Items.Count);
        string nombre = System.IO.Path.GetFileName(real);
        avisoRuta = string.Format(T.X("Agregué «{0}» a la barra.", "Added \"{0}\" to the bar."), nombre.Length > 0 ? nombre : real);
        return null;
    }

    void Cambio()
    {
        string antes = T.Idioma;
        T.Idioma = Primera.Cfg.Idioma;
        b.CambiarAjustes();
        if (Primera != b) Primera.CambiarAjustes();
        if (T.Idioma != antes) foreach (var x in Barra.Todas.ToArray()) if (x != b && x != Primera) x.Aplicar();
    }

    // ---------------------------------------------------------------- piezas
    // Rótulo en letra de máquina con una rayita del acento.
    FrameworkElement Rotulo(string t)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new Rectangle { Width = 14, Height = 2, Fill = Pincel(A), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        sp.Children.Add(new TextBlock { Text = t.ToUpperInvariant(), FontFamily = Mono, FontSize = 11, Foreground = Tenue });
        return sp;
    }

    // Un rótulo y una tarjeta en punta; las filas se ponen con Poner (llevan una línea entre ellas).
    StackPanel Grupo(StackPanel pg, string titulo)
    {
        var r = Rotulo(titulo);
        r.Margin = new Thickness(2, pg.Children.Count == 0 ? 6 : 26, 0, 10);
        pg.Children.Add(r);
        var dentro = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
        pg.Children.Add(Cortada(dentro, new SolidColorBrush(CTarjeta), new SolidColorBrush(CTrazo), 14, 6));
        return dentro;
    }

    void Poner(StackPanel g, FrameworkElement fila)
    {
        if (g.Children.Count > 0) g.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(CTrazo), Margin = new Thickness(18, 0, 18, 0) });
        g.Children.Add(fila);
    }

    void Nota(StackPanel pg, string t)
    {
        pg.Children.Add(new TextBlock { Text = t, Foreground = Tenue, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 10, 4, 0) });
    }

    FrameworkElement Fila(string etiqueta, FrameworkElement control, string nota = null)
    {
        var g = new Grid { Margin = new Thickness(18, 12, 18, 12), MinHeight = 28 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var izq = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
        izq.Children.Add(new TextBlock { Text = etiqueta, FontSize = 13.5, TextWrapping = TextWrapping.Wrap });
        if (nota != null) izq.Children.Add(new TextBlock { Text = nota, Foreground = Tenue, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
        g.Children.Add(izq);
        control.VerticalAlignment = VerticalAlignment.Center;
        control.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        return g;
    }

    FrameworkElement Bloque(string etiqueta, FrameworkElement control)
    {
        var sp = new StackPanel { Margin = new Thickness(18, 12, 18, 12) };
        sp.Children.Add(new TextBlock { Text = etiqueta, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 10) });
        sp.Children.Add(control);
        return sp;
    }

    // Una ficha en punta con dibujito; la elegida se enciende con el acento y lleva una rayita bajo el nombre.
    Border Ficha(FrameworkElement dibujo, string texto, bool sel, bool apagado, Action alClic, double ancho)
    {
        var sp = new StackPanel { Margin = new Thickness(8, 12, 8, 10) };
        dibujo.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(dibujo);
        sp.Children.Add(new TextBlock
        {
            Text = texto, FontSize = 12.5, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal, TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 9, 0, 0),
            Foreground = sel ? new SolidColorBrush(CTexto) : new SolidColorBrush(Color.FromRgb(0xC4, 0xC9, 0xD6))
        });
        sp.Children.Add(new Rectangle { Width = 18, Height = 2, Fill = sel ? Pincel(A) : Brushes.Transparent, Margin = new Thickness(0, 5, 0, 0) });
        var fondo = Cortada(sp, sel ? Pincel(A, 0x1E) : new SolidColorBrush(CFicha), sel ? Pincel(A) : new SolidColorBrush(CTrazo), 12, 5, sel ? 1.5 : 1);
        var f = new Border { Width = ancho, Margin = new Thickness(0, 0, 10, 10), Background = Brushes.Transparent, Child = fondo };
        if (apagado) { f.Opacity = 0.3; return f; }
        f.Cursor = Cursors.Hand;
        if (!sel)
        {
            var pth = (Path)fondo.Tag;
            f.MouseEnter += (s, e) => pth.Stroke = Pincel(A, 0x90);
            f.MouseLeave += (s, e) => pth.Stroke = new SolidColorBrush(CTrazo);
        }
        f.MouseLeftButtonUp += (s, e) => alClic();
        return f;
    }

    // Una pantallita con la barra en su orilla (y las otras barras, tenues).
    FrameworkElement Pantalla(string lado, List<string> otras)
    {
        var g = new Grid { Width = 112, Height = 64 };
        g.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromRgb(0x1A, 0x22, 0x36), Color.FromRgb(0x3E, 0x26, 0x4C), 35) });
        g.Children.Add(new Border
        {
            Width = 46, Height = 24, Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2E, 0x3B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(0.6)
        });
        if (otras != null) foreach (var o in otras) g.Children.Add(MiniBarra(o, true));
        g.Children.Add(MiniBarra(lado, false));
        g.Clip = Estilos.Chaflan(0, 0, 112, 64, 8, 3);
        return g;
    }

    FrameworkElement MiniBarra(string lado, bool tenue)
    {
        bool vertical = lado == "izquierda" || lado == "derecha";
        var sp = new StackPanel { Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal };
        foreach (var c in new[] { "#FF4F7B", "#FFC23D", "#30E06A", "#20D5FF", "#8E5CFF" })
            sp.Children.Add(new Border { Width = 6, Height = 6, Margin = new Thickness(1), Background = new SolidColorBrush(Estilos.ColorDe(c, Colors.Gray)) });
        var d = new Border
        {
            Child = sp, Padding = new Thickness(2), Opacity = tenue ? 0.3 : 1,
            Background = new SolidColorBrush(Color.FromArgb(0xD0, 0x12, 0x14, 0x1B)), BorderBrush = tenue ? new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)) : Pincel(A), BorderThickness = new Thickness(1)
        };
        switch (lado)
        {
            case "izquierda": d.HorizontalAlignment = HorizontalAlignment.Left; d.VerticalAlignment = VerticalAlignment.Center; d.Margin = new Thickness(3, 0, 0, 0); break;
            case "derecha": d.HorizontalAlignment = HorizontalAlignment.Right; d.VerticalAlignment = VerticalAlignment.Center; d.Margin = new Thickness(0, 0, 3, 0); break;
            case "arriba": d.HorizontalAlignment = HorizontalAlignment.Center; d.VerticalAlignment = VerticalAlignment.Top; d.Margin = new Thickness(0, 3, 0, 0); break;
            default: d.HorizontalAlignment = HorizontalAlignment.Center; d.VerticalAlignment = VerticalAlignment.Bottom; d.Margin = new Thickness(0, 0, 0, 3); break;
        }
        return d;
    }

    FrameworkElement DibujoForma(string forma)
    {
        var p = new Path
        {
            Data = Estilos.Forma(forma, 1, 1, 34, 70), Stroke = Pincel(A), StrokeThickness = 1.5,
            Fill = new LinearGradientBrush(Color.FromArgb(0x50, A.R, A.G, A.B), Color.FromArgb(0x10, A.R, A.G, A.B), 90)
        };
        return new Canvas { Width = 36, Height = 72, Children = { p } };
    }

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
        var fondo = new Grid { Width = 72, Height = 92 };
        fondo.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromRgb(0x2A, 0x4A, 0x75), Color.FromRgb(0x7B, 0x4A, 0x7E), 30) });
        fondo.Children.Add(new Viewbox { Width = 34, Height = 80, Child = mini });
        fondo.Clip = Estilos.Chaflan(0, 0, 72, 92, 8, 3);
        return Ficha(fondo, NombreEstilo(estilo), estilo == cfg.Estilo, false, () => { cfg.Estilo = estilo; Cambio(); Rehacer(); }, 100);
    }

    // Opciones como pestañas: la elegida en blanco con una raya del acento debajo.
    FrameworkElement Opciones(string[] valores, string[] textos, string actual, Action<string> alElegir, Func<string, bool> apagado = null)
    {
        var w = new WrapPanel();
        for (int i = 0; i < valores.Length; i++)
        {
            string v = valores[i];
            bool sel = v == actual;
            var t = new TextBlock { Text = textos[i], FontSize = 12.5, Foreground = sel ? new SolidColorBrush(CTexto) : Tenue, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal };
            var p = new Border
            {
                Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(2, 0, 2, 0), Background = Brushes.Transparent, Child = t,
                BorderBrush = sel ? Pincel(A) : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2)
            };
            if (!sel && apagado != null && apagado(v)) { p.Opacity = 0.35; w.Children.Add(p); continue; }
            p.Cursor = Cursors.Hand;
            if (!sel)
            {
                p.MouseEnter += (s, e) => { t.Foreground = new SolidColorBrush(CTexto); p.BorderBrush = Pincel(A, 0x50); };
                p.MouseLeave += (s, e) => { t.Foreground = Tenue; p.BorderBrush = Brushes.Transparent; };
            }
            p.MouseLeftButtonUp += (s, e) => { if (v == actual) return; alElegir(v); Cambio(); Rehacer(); };
            w.Children.Add(p);
        }
        return w;
    }

    FrameworkElement Deslizador(double min, double max, double valor, double paso, Func<int, string> texto, Action<double> alCambiar)
    {
        var g = new StackPanel { Orientation = Orientation.Horizontal };
        var s = new Slider
        {
            Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, valor)), Width = 200, TickFrequency = paso, IsSnapToTickEnabled = true,
            IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center, Focusable = false
        };
        var t = new TextBlock { Text = texto((int)Math.Round(s.Value)), FontFamily = Mono, FontSize = 12, Foreground = Tenue, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MinWidth = 86, TextAlignment = TextAlignment.Right };
        s.ValueChanged += (o, e) => { t.Text = texto((int)Math.Round(e.NewValue)); alCambiar(Math.Round(e.NewValue)); Cambio(); };
        g.Children.Add(s); g.Children.Add(t);
        return g;
    }

    // Interruptor rectangular: encendido es del acento.
    FrameworkElement Interruptor(bool valor, Action<bool> alCambiar)
    {
        var bola = new Border
        {
            Width = 16, Height = 16, CornerRadius = new CornerRadius(2), Background = valor ? Brushes.White : new SolidColorBrush(CTenue),
            HorizontalAlignment = valor ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(3)
        };
        var p = new Border
        {
            Width = 44, Height = 22, CornerRadius = new CornerRadius(3), Cursor = Cursors.Hand,
            Background = valor ? Pincel(A) : new SolidColorBrush(CApagado), Child = bola
        };
        p.MouseLeftButtonUp += (s, e) => { alCambiar(!valor); Cambio(); Rehacer(); };
        return p;
    }

    Border Boton(string texto, Action alClic)
    {
        var bt = new Border
        {
            Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand,
            Background = new SolidColorBrush(CBoton), BorderBrush = new SolidColorBrush(CTrazo), BorderThickness = new Thickness(1), Child = new TextBlock { Text = texto }
        };
        bt.MouseEnter += (s, e) => bt.BorderBrush = Pincel(A);
        bt.MouseLeave += (s, e) => bt.BorderBrush = new SolidColorBrush(CTrazo);
        if (alClic != null) bt.MouseLeftButtonUp += (s, e) => alClic();
        return bt;
    }

    FrameworkElement SelectorColor() { return SelectorColor(() => cfg.Acento, v => cfg.Acento = v, null); }

    // Rombos de colores y un cuadro para cualquier #RRGGBB. Con "delEstilo", una ficha más que deja el color del estilo ("").
    FrameworkElement SelectorColor(Func<string> leer, Action<string> poner, string delEstilo)
    {
        var w = new WrapPanel();
        if (delEstilo != null)
        {
            bool selE = leer() == "";
            var chip = new Border
            {
                Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 2, 8, 2), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                Background = selE ? Pincel(A, 0x30) : new SolidColorBrush(CBoton), BorderBrush = selE ? Pincel(A) : new SolidColorBrush(CTrazo), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = delEstilo, FontSize = 12 }
            };
            chip.MouseLeftButtonUp += (s, e) => { if (leer() == "") return; poner(""); Cambio(); Rehacer(); };
            w.Children.Add(chip);
        }
        foreach (var hex in Colores)
        {
            string h = hex;
            bool sel = string.Equals(h, leer(), StringComparison.OrdinalIgnoreCase);
            var col = Estilos.ColorDe(h, Colors.Gray);
            // Rombos de color: el elegido con un marco blanco.
            bool oscuro = (0.299 * col.R + 0.587 * col.G + 0.114 * col.B) / 255 < 0.2;   // el negro con un filo gris para que se vea
            var rombo = new Rectangle { Width = 15, Height = 15, Fill = new SolidColorBrush(col), Stroke = sel ? Brushes.White : oscuro ? new SolidColorBrush(Color.FromRgb(0x70, 0x76, 0x88)) : null, StrokeThickness = sel ? 2 : 1, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(45) };
            var m = new Border { Width = 26, Height = 26, Margin = new Thickness(0, 2, 4, 2), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = rombo, ToolTip = h };
            m.MouseLeftButtonUp += (s, e) => { poner(h); Cambio(); Rehacer(); };
            w.Children.Add(m);
        }
        var tb = new TextBox
        {
            Text = leer(), Width = 84, Margin = new Thickness(6, 2, 0, 2), Padding = new Thickness(6, 3, 6, 3), VerticalContentAlignment = VerticalAlignment.Center, FontFamily = Mono,
            Background = new SolidColorBrush(CFondo), Foreground = new SolidColorBrush(CTexto), BorderBrush = new SolidColorBrush(CTrazo), CaretBrush = Brushes.White,
            ToolTip = T.X("Cualquier color: #RRGGBB", "Any color: #RRGGBB")
        };
        Action aplicar = () =>
        {
            string v = tb.Text.Trim();
            if (!v.StartsWith("#")) v = "#" + v;
            if (Config.EsColor(v) && !string.Equals(v, leer(), StringComparison.OrdinalIgnoreCase)) { poner(v.ToUpperInvariant()); Cambio(); Rehacer(); }
        };
        tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) aplicar(); };
        tb.LostFocus += (s, e) => aplicar();
        w.Children.Add(tb);
        return w;
    }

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

    static string UltimaBusqueda(Config pc)
    {
        if (pc.UltimaBusqueda.Year < 2000) return T.X("Aún no ha buscado.", "It hasn't checked yet.");
        var d = pc.UltimaBusqueda;
        string cuando = d.Date == DateTime.Today ? T.X("hoy", "today") : d.Date == DateTime.Today.AddDays(-1) ? T.X("ayer", "yesterday") : d.ToString("d");
        return string.Format(T.X("Última búsqueda: {0} a las {1}.", "Last checked: {0} at {1}."), cuando, d.ToString("HH:mm"));
    }

    void Exportar()
    {
        var d = new SaveFileDialog
        {
            Title = T.X("Exportar las apps de esta barra", "Export this bar's apps"), FileName = "barra.txt", DefaultExt = ".txt",
            Filter = T.X("Textos", "Text files") + "|*.txt"
        };
        if (d.ShowDialog(this) != true) return;
        try
        {
            int n = b.Apps.Exportar(d.FileName);
            MessageBox.Show(this, string.Format(T.X("Listo: exporté {0} apps. Sus íconos quedaron en la carpeta {1}, junto al archivo; llévate los dos.",
                "Done: exported {0} apps. Their icons are in the {1} folder next to the file; take both with you."), n, System.IO.Path.GetFileNameWithoutExtension(d.FileName) + "_iconos"), "Lateral");
        }
        catch (Exception ex) { MessageBox.Show(this, T.X("No pude exportarla: ", "Couldn't export it: ") + ex.Message, "Lateral"); }
    }

    public void MostrarActualizacion(string res)
    {
        if (estadoActualizar == null) return;
        string t;
        if (res == "buscando") t = T.X("Buscando una versión nueva…", "Looking for a new version…");
        else if (res.StartsWith("al día")) t = T.X("Estás al día.", "You're up to date.");
        else if (res.StartsWith("lista la")) t = T.X("Hay versión nueva: se instala cuando la barra se esconda.", "There's a new version: it installs when the bar hides.");
        else if (res.StartsWith("solo se actualiza")) t = T.X("Solo se actualiza la copia instalada (Lateral.exe).", "Only the installed copy (Lateral.exe) updates itself.");
        else if (res.StartsWith("hay versión nueva: ")) t = string.Format(T.X("Salió la {0}. Esta copia no se actualiza sola: baja el instalador de la página de Lateral.",
            "Version {0} is out. This copy doesn't update itself: get the installer from Lateral's page."), res.Substring(19));
        else if (res.StartsWith("error")) t = T.X("No pude revisar. ¿Hay internet?", "Couldn't check. Are you online?");
        else t = T.X("No hay una versión firmada nueva.", "No new signed version.");
        estadoActualizar.Text = t;
        estadoActualizar.Visibility = Visibility.Visible;
    }
}
