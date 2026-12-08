// Carpetas en la barra: al abrir una, en vez del Explorador sale un panel junto a la barra con sus archivos
// (como las pilas del dock de Mac). Las subcarpetas se abren dentro del mismo panel, con «‹» para regresar,
// y «Abrir en el Explorador» lleva a la carpeta de siempre. Con un estilo Cristal el panel también es de vidrio.
// En Ajustes se puede volver al Explorador («Al abrir una carpeta»).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class Barra
{
    const int CarpetaCelda = 96, CarpetaIcono = 48, CarpetaMaximo = 200;

    Popup carpeta;
    Border carpetaCaja;
    WrapPanel carpetaLista;
    TextBlock carpetaTitulo, carpetaCuenta;
    int CarpetaColumnas { get { return Cfg.PanelColumnas; } }
    Border carpetaAtras, carpetaCerrar;
    WrapPanel carpetaOrden;
    ScrollViewer carpetaScroll;
    VidrioSuelto vidrioCarpeta;
    readonly Stack<string> pilaCarpeta = new Stack<string>();
    string carpetaActual;
    Elemento carpetaElemento, carpetaCerrada;
    DateTime carpetaCerradaEn;
    Rect carpetaBarra;      // la barra en pantalla (DIP) al abrir el panel
    double carpetaAncla;    // el centro del ícono a lo largo de la barra (DIP)

    // Para las pruebas.
    public bool CarpetaAbierta { get { return carpeta != null && carpeta.IsOpen; } }
    public string CarpetaActual { get { return carpetaActual; } }
    public int CarpetaElementos { get { return carpetaLista == null ? 0 : carpetaLista.Children.OfType<Border>().Count(); } }
    public bool CarpetaConVidrio { get { return vidrioCarpeta != null && vidrioCarpeta.Visible; } }

    static string RutaReal(Elemento e) { return Environment.ExpandEnvironmentVariables(e.Ruta ?? ""); }
    public static bool EsCarpeta(Elemento e) { return e != null && !e.Separador && Directory.Exists(RutaReal(e)); }

    public void AbrirCarpeta(Elemento e)
    {
        // El clic en el mismo ícono con el panel abierto lo cierra (el panel ya se cerró al apretar el botón).
        bool recien = carpetaCerrada == e && (DateTime.Now - carpetaCerradaEn).TotalMilliseconds < 400;
        bool mismo = CarpetaAbierta && carpetaElemento == e;
        CerrarSelector();
        CerrarCarpeta();
        if (recien || mismo) return;

        tEsconder.Stop();
        menuAbierto = true;
        carpetaElemento = e;
        pilaCarpeta.Clear();

        // Dónde va: pegado a la orilla de la barra, a la altura del ícono.
        carpetaBarra = EnPantalla(Caja);
        var boton = efectos.Where(x => x.El.Tag == e).Select(x => x.El).FirstOrDefault();
        var ri = boton != null ? EnPantalla(boton) : carpetaBarra;
        carpetaAncla = Horizontal ? ri.Left + ri.Width / 2 : ri.Top + ri.Height / 2;

        if (vidrioCarpeta == null) vidrioCarpeta = new VidrioSuelto();
        bool vidrio = Pal.Vidrio && vidrioCarpeta.Crear();
        var mon = ElegirMonitor();

        carpetaTitulo = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Pal.Texto, TextTrimming = TextTrimming.CharacterEllipsis };
        carpetaCuenta = new TextBlock { FontSize = 11, Foreground = Pal.Tenue, Margin = new Thickness(0, 1, 0, 0) };
        var nombre = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        nombre.Children.Add(carpetaTitulo);
        nombre.Children.Add(carpetaCuenta);
        var icono = new Image { Source = Estilos.Carpeta(Pal.Acento), Width = 28, Height = 28, Margin = new Thickness(2, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var titulo = new DockPanel { Margin = new Thickness(0, 0, 8, 0) };
        DockPanel.SetDock(icono, Dock.Left);
        titulo.Children.Add(icono);
        titulo.Children.Add(nombre);
        carpetaAtras = BotonPanel("‹", T.X("Regresar", "Back"), () => { if (pilaCarpeta.Count > 0) LlenarCarpeta(pilaCarpeta.Pop()); });
        ((TextBlock)carpetaAtras.Child).FontSize = 18;
        carpetaAtras.Padding = new Thickness(8, 0, 8, 2);
        var explorador = BotonPanel(T.X("Abrir en el Explorador", "Open in File Explorer"), null, () =>
        {
            string d = carpetaActual;
            CerrarCarpeta();
            try { Process.Start("explorer.exe", "\"" + d + "\""); } catch { }
            PedirEsconder();
        });
        carpetaCerrar = BotonPanel("", T.X("Cerrar", "Close"), CerrarCarpeta);
        var equis = (TextBlock)carpetaCerrar.Child;
        equis.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        equis.FontSize = 11;
        carpetaCerrar.Padding = new Thickness(9, 7, 9, 7);
        carpetaCerrar.Margin = new Thickness(4, 0, 0, 0);
        carpetaCerrar.MouseEnter += (s, ev) => { carpetaCerrar.Background = new SolidColorBrush(Color.FromRgb(0xE8, 0x3A, 0x4A)); equis.Foreground = Brushes.White; };
        carpetaCerrar.MouseLeave += (s, ev) => { carpetaCerrar.Background = Brushes.Transparent; equis.Foreground = Pal.Texto; };
        var cabeza = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = true };
        DockPanel.SetDock(carpetaAtras, Dock.Left);
        DockPanel.SetDock(carpetaCerrar, Dock.Right);
        DockPanel.SetDock(explorador, Dock.Right);
        cabeza.Children.Add(carpetaAtras);
        cabeza.Children.Add(carpetaCerrar);
        cabeza.Children.Add(explorador);
        cabeza.Children.Add(titulo);

        carpetaLista = new WrapPanel { Width = CarpetaColumnas * CarpetaCelda };
        carpetaScroll = new ScrollViewer
        {
            Content = carpetaLista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = Math.Max(200, mon.Trabajo.Height * 0.7)
        };
        carpetaScroll.Resources.Add(typeof(ScrollBar), BarraFina(Pal.Texto));
        var cuerpo = new DockPanel();
        DockPanel.SetDock(cabeza, Dock.Top);
        cuerpo.Children.Add(cabeza);
        var linea = new Border { Height = 1, Background = Pal.Tenue, Opacity = 0.3, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(linea, Dock.Top);
        cuerpo.Children.Add(linea);
        carpetaOrden = new WrapPanel { Margin = new Thickness(2, 0, 0, 6) };
        DockPanel.SetDock(carpetaOrden, Dock.Top);
        cuerpo.Children.Add(carpetaOrden);
        cuerpo.Children.Add(carpetaScroll);

        carpetaCaja = new Border
        {
            Child = cuerpo, Padding = new Thickness(12), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1),
            Background = vidrio ? Pal.Fondo : Pal.TipFondo,
            BorderBrush = vidrio ? (Brush)new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)) : Pal.Borde
        };
        TextElement.SetFontFamily(carpetaCaja, new FontFamily("Segoe UI"));
        var marco = new Border { Child = carpetaCaja };
        if (!vidrio)
        {
            // Sin vidrio, una sombra suave; necesita margen para no cortarse.
            marco.Padding = new Thickness(10);
            carpetaCaja.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.4 };
        }

        var pop = new Popup
        {
            Child = marco, Placement = PlacementMode.Absolute, StaysOpen = false, AllowsTransparency = true,
            PopupAnimation = vidrio ? PopupAnimation.None : PopupAnimation.Fade
        };
        carpeta = pop;
        pop.Closed += (s, ev) => FinCarpeta(pop);
        Emergentes.CerrarAlClicFuera(pop);
        carpetaCaja.SizeChanged += (s, ev) => { ColocarCarpeta(); };
        LlenarCarpeta(RutaReal(e));
        marco.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        ColocarCarpeta(marco.DesiredSize);
        pop.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)ColocarVidrioCarpeta);
    }

    public void CerrarCarpeta()
    {
        var pop = carpeta;
        if (pop == null) return;
        pop.IsOpen = false;
        FinCarpeta(pop);   // con la animación de salida, Closed llega después: el estado se limpia ya
    }

    void FinCarpeta(Popup pop)
    {
        if (carpeta != pop) return;
        carpeta = null;
        if (vidrioCarpeta != null) vidrioCarpeta.Quitar();
        carpetaCerrada = carpetaElemento; carpetaCerradaEn = DateTime.Now;
        carpetaActual = null;
        menuAbierto = false;
        PedirEsconder();
    }

    // Un elemento de la pantalla en DIP (con sus giros y el efecto muelle incluidos).
    Rect EnPantalla(FrameworkElement el)
    {
        var a = el.PointToScreen(new Point(0, 0));
        var b = el.PointToScreen(new Point(el.ActualWidth, el.ActualHeight));
        return new Rect(new Point(Math.Min(a.X, b.X) / escala, Math.Min(a.Y, b.Y) / escala), new Point(Math.Max(a.X, b.X) / escala, Math.Max(a.Y, b.Y) / escala));
    }

    void ColocarCarpeta() { if (carpeta != null && carpeta.Child != null) ColocarCarpeta(((FrameworkElement)carpeta.Child).RenderSize); }

    void ColocarCarpeta(Size s)
    {
        if (carpeta == null || s.Width < 1) return;
        const double hueco = 8;
        var b = carpetaBarra;
        double x, y;
        switch (Cfg.Lado)
        {
            case "izquierda": x = b.Right + hueco; y = carpetaAncla - s.Height / 2; break;
            case "abajo": y = b.Top - hueco - s.Height; x = carpetaAncla - s.Width / 2; break;
            case "arriba": y = b.Bottom + hueco; x = carpetaAncla - s.Width / 2; break;
            default: x = b.Left - hueco - s.Width; y = carpetaAncla - s.Height / 2; break;
        }
        var wa = ElegirMonitor().Trabajo;
        x = Math.Max(wa.Left + 4, Math.Min(x, wa.Right - s.Width - 4));
        y = Math.Max(wa.Top + 4, Math.Min(y, wa.Bottom - s.Height - 4));
        carpeta.HorizontalOffset = x;
        carpeta.VerticalOffset = y;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)ColocarVidrioCarpeta);
    }

    // El vidrio, justo debajo del panel y del tamaño del recuadro redondeado.
    void ColocarVidrioCarpeta()
    {
        if (carpeta == null || !carpeta.IsOpen || vidrioCarpeta == null || carpetaCaja == null) return;
        var src = PresentationSource.FromVisual(carpetaCaja) as HwndSource;
        if (src == null) return;
        Point a, b;
        try { a = carpetaCaja.PointToScreen(new Point(0, 0)); b = carpetaCaja.PointToScreen(new Point(carpetaCaja.ActualWidth, carpetaCaja.ActualHeight)); }
        catch { return; }
        vidrioCarpeta.Poner(src.Handle, (int)Math.Round(a.X), (int)Math.Round(a.Y), (int)Math.Round(b.X - a.X), (int)Math.Round(b.Y - a.Y), 16 * escala);
    }

    // Una barra de desplazamiento delgada del color del texto (la de Windows no combina con el panel).
    static Style BarraFina(Brush color)
    {
        var sc = color as SolidColorBrush;
        var c = sc != null ? sc.Color : Colors.White;
        string hex = string.Format("#70{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        const string ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
        try
        {
            return (Style)System.Windows.Markup.XamlReader.Parse(
                "<Style " + ns + " TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='" + hex + "' CornerRadius='2' Margin='2,0'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "</Track></ControlTemplate></Setter.Value></Setter></Style>");
        }
        catch { return new Style(typeof(ScrollBar)); }
    }

    Border BotonPanel(string texto, string ayuda, Action accion)
    {
        var b = new Border
        {
            Padding = new Thickness(10, 4, 10, 4), CornerRadius = new CornerRadius(8), Background = Brushes.Transparent, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = texto, Foreground = Pal.Texto, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }
        };
        if (ayuda != null) b.ToolTip = ayuda;
        b.MouseEnter += (s, e) => b.Background = Pal.Resalte;
        b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
        b.MouseLeftButtonUp += (s, e) => { e.Handled = true; accion(); };
        return b;
    }

    public void LlenarCarpeta(string dir)
    {
        carpetaActual = dir;
        string nombre = Path.GetFileName(dir.TrimEnd('\\'));
        carpetaTitulo.Text = string.IsNullOrEmpty(nombre) ? dir : nombre;
        carpetaTitulo.ToolTip = dir;
        carpetaAtras.Visibility = pilaCarpeta.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        PintarOrden();
        carpetaLista.Children.Clear();
        carpetaCuenta.Text = "";
        carpetaScroll.ScrollToTop();

        List<FileSystemInfo> todo;
        try
        {
            var ocultos = Cfg.PanelOcultos ? FileAttributes.System : FileAttributes.Hidden | FileAttributes.System;
            todo = OrdenarEntradas(new DirectoryInfo(dir).EnumerateFileSystemInfos().Where(f => (f.Attributes & ocultos) == 0), Cfg.PanelOrden, Cfg.PanelInverso, Cfg.PanelCarpetasPrimero);
        }
        catch (Exception ex)
        {
            Aviso(T.X("No se puede abrir esta carpeta.", "This folder can't be opened.") + "\n" + ex.Message);
            return;
        }
        int nc = todo.Count(f => f is DirectoryInfo), na = todo.Count - nc;
        var partes = new List<string>();
        if (nc > 0) partes.Add(nc == 1 ? T.X("1 carpeta", "1 folder") : string.Format(T.X("{0} carpetas", "{0} folders"), nc));
        if (na > 0) partes.Add(na == 1 ? T.X("1 archivo", "1 file") : string.Format(T.X("{0} archivos", "{0} files"), na));
        carpetaCuenta.Text = string.Join(" · ", partes);
        if (todo.Count == 0) { Aviso(T.X("Esta carpeta está vacía.", "This folder is empty.")); return; }
        foreach (var f in todo.Take(CarpetaMaximo)) carpetaLista.Children.Add(CeldaCarpeta(f, dir));
        if (todo.Count > CarpetaMaximo)
            Aviso(string.Format(T.X("…y {0} más. Ábrela en el Explorador para verlos todos.", "…and {0} more. Open it in File Explorer to see them all."), todo.Count - CarpetaMaximo));
    }

    // ---------------------------------------------------------------- el orden del panel
    // Cuatro criterios, cada uno con su sentido natural (A→Z, lo más nuevo, A→Z, lo más grande) y al revés con
    // un segundo clic; las carpetas van primero o mezcladas. Los nombres se comparan como el Explorador:
    // «Foto 2» antes que «Foto 10», sin distinguir mayúsculas y con los acentos en su lugar.
    // Ligero: la clave de cada nombre se calcula una sola vez (no en cada comparación).
    public static readonly string[] OrdenesDeCarpeta = { "nombre", "fecha", "tipo", "tamano" };
    public static string[] TextosDeOrden() { return new[] { T.X("Nombre", "Name"), T.X("Fecha", "Date"), T.X("Tipo", "Type"), T.X("Tamaño", "Size") }; }

    // Lo que dice el criterio elegido, según su sentido.
    public static string TextoDeOrden(string orden, bool inverso)
    {
        switch (orden)
        {
            case "fecha": return inverso ? T.X("Más viejo", "Oldest") : T.X("Más nuevo", "Newest");
            case "tipo": return inverso ? T.X("Tipo Z→A", "Type Z→A") : T.X("Tipo A→Z", "Type A→Z");
            case "tamano": return inverso ? T.X("Más chico", "Smallest") : T.X("Más grande", "Largest");
            default: return inverso ? T.X("Nombre Z→A", "Name Z→A") : T.X("Nombre A→Z", "Name A→Z");
        }
    }

    class Entrada { public FileSystemInfo F; public bool Dir; public System.Globalization.SortKey Nombre, Tipo; public long Tam, Fecha; }

    public static List<FileSystemInfo> OrdenarEntradas(IEnumerable<FileSystemInfo> entradas, string orden, bool inverso, bool carpetasPrimero)
    {
        var ci = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
        const System.Globalization.CompareOptions sinMayus = System.Globalization.CompareOptions.IgnoreCase;
        bool porTipo = orden == "tipo";
        var l = new List<Entrada>();
        foreach (var f in entradas)
        {
            // Lo que se lee aquí ya vino con la lista de la carpeta: no se vuelve a preguntar al disco.
            bool d = f is DirectoryInfo;
            l.Add(new Entrada
            {
                F = f, Dir = d, Nombre = ci.GetSortKey(ClaveNatural(f.Name), sinMayus),
                Tipo = porTipo ? ci.GetSortKey(d ? "" : f.Extension, sinMayus) : null,
                Tam = d ? -1 : ((FileInfo)f).Length, Fecha = f.LastWriteTimeUtc.Ticks
            });
        }
        l.Sort((a, b) =>
        {
            if (carpetasPrimero && a.Dir != b.Dir) return a.Dir ? -1 : 1;
            int c;
            switch (orden)
            {
                case "fecha": c = b.Fecha.CompareTo(a.Fecha); break;
                case "tamano": c = b.Tam.CompareTo(a.Tam); break;
                case "tipo": c = System.Globalization.SortKey.Compare(a.Tipo, b.Tipo); break;
                default: c = System.Globalization.SortKey.Compare(a.Nombre, b.Nombre); break;
            }
            if (c != 0) return inverso ? -c : c;
            return System.Globalization.SortKey.Compare(a.Nombre, b.Nombre);   // empate: por nombre, siempre A→Z
        });
        return l.Select(x => x.F).ToList();
    }

    // El nombre con cada número relleno de ceros a 20 cifras: así «2» queda antes que «10» al comparar texto.
    public static string ClaveNatural(string n)
    {
        var sb = new System.Text.StringBuilder(n.Length + 20);
        for (int i = 0; i < n.Length; )
        {
            if (n[i] < '0' || n[i] > '9') { sb.Append(n[i++]); continue; }
            int j = i;
            while (j < n.Length && n[j] >= '0' && n[j] <= '9') j++;
            int k = i;
            while (k < j - 1 && n[k] == '0') k++;   // sin los ceros de adelante: «007» y «7» valen lo mismo
            if (j - k < 20) sb.Append('0', 20 - (j - k));
            sb.Append(n, k, j - k);
            i = j;
        }
        return sb.ToString();
    }

    // La fila de orden, bajo el título: los cuatro criterios (el elegido dice su sentido; otro clic lo invierte)
    // y «Carpetas primero», que se prende y se apaga.
    void PintarOrden()
    {
        if (carpetaOrden == null) return;
        carpetaOrden.Children.Clear();
        carpetaOrden.Children.Add(new TextBlock { Text = T.X("Ordenar:", "Sort:"), Foreground = Pal.Tenue, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 2, 0) });
        var textos = TextosDeOrden();
        for (int i = 0; i < OrdenesDeCarpeta.Length; i++)
        {
            string v = OrdenesDeCarpeta[i];
            bool elegido = Cfg.PanelOrden == v;
            var b = Ficha(elegido ? TextoDeOrden(v, Cfg.PanelInverso) : textos[i], elegido, () => OrdenarCarpeta(v));
            if (elegido) b.ToolTip = T.X("Clic otra vez para invertir", "Click again to reverse");
            carpetaOrden.Children.Add(b);
        }
        var cp = Ficha((Cfg.PanelCarpetasPrimero ? "✓ " : "") + T.X("Carpetas primero", "Folders first"), Cfg.PanelCarpetasPrimero, () => CarpetasPrimero(!Cfg.PanelCarpetasPrimero));
        cp.Margin = new Thickness(6, 0, 0, 0);
        carpetaOrden.Children.Add(cp);
    }

    Border Ficha(string texto, bool encendida, Action alClic)
    {
        var b = new Border
        {
            Padding = new Thickness(7, 2, 7, 3), CornerRadius = new CornerRadius(7), Cursor = Cursors.Hand, Background = encendida ? Pal.Resalte : Brushes.Transparent,
            Child = new TextBlock { Text = texto, FontSize = 11, Foreground = encendida ? Pal.Texto : Pal.Tenue, FontWeight = encendida ? FontWeights.SemiBold : FontWeights.Normal }
        };
        if (!encendida)
        {
            b.MouseEnter += (s, e) => b.Background = Pal.Resalte;
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
        }
        b.MouseLeftButtonUp += (s, e) => { e.Handled = true; alClic(); };
        return b;
    }

    // Otro criterio: en su sentido natural. El mismo otra vez: al revés.
    public void OrdenarCarpeta(string orden)
    {
        if (Array.IndexOf(OrdenesDeCarpeta, orden) < 0) return;
        if (Cfg.PanelOrden == orden) Cfg.PanelInverso = !Cfg.PanelInverso;
        else { Cfg.PanelOrden = orden; Cfg.PanelInverso = false; }
        Reordenado();
    }

    public void CarpetasPrimero(bool si)
    {
        if (Cfg.PanelCarpetasPrimero == si) return;
        Cfg.PanelCarpetasPrimero = si;
        Reordenado();
    }

    void Reordenado()
    {
        tGuardar.Stop(); tGuardar.Start();
        if (carpetaActual != null) LlenarCarpeta(carpetaActual);   // vuelve arriba: lo primero del orden nuevo
        if (Ajustes != null) Ajustes.Rehacer();
    }

    void Aviso(string texto)
    {
        carpetaLista.Children.Add(new TextBlock
        {
            Text = texto, Foreground = Pal.Tenue, FontSize = 12, TextWrapping = TextWrapping.Wrap, Width = CarpetaColumnas * CarpetaCelda - 16,
            Margin = new Thickness(8, 10, 8, 10), TextAlignment = TextAlignment.Center
        });
    }

    // Deja que los nombres largos se partan en "_", "-", "." y entre minúscula y mayúscula, no a media palabra.
    static string Cortable(string n)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < n.Length; i++)
        {
            char c = n[i];
            if (i > 0 && char.IsUpper(c) && char.IsLower(n[i - 1])) sb.Append('\u200B');
            if (c == '.' && i > 0) sb.Append('\u200B');
            sb.Append(c);
            if (c == '_' || c == '-') sb.Append('\u200B');
        }
        return sb.ToString();
    }

    Border CeldaCarpeta(FileSystemInfo f, string dir)
    {
        bool esDir = f is DirectoryInfo;
        string ext = Path.GetExtension(f.Name).ToLowerInvariant();
        string nombre = !esDir && (ext == ".lnk" || ext == ".url") ? Path.GetFileNameWithoutExtension(f.Name) : f.Name;
        var img = new Image { Width = CarpetaIcono, Height = CarpetaIcono, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        string ruta = f.FullName;
        int px = (int)Math.Ceiling(CarpetaIcono * escala);
        // Las carpetas llevan el dibujo de Lateral; los íconos de los archivos llegan poco a poco, sin trabar el panel.
        if (esDir) img.Source = Estilos.Carpeta(Pal.Acento);
        else Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() => { if (carpetaActual == dir) img.Source = Iconos.Miniatura(ruta, px); }));
        var sp = new StackPanel();
        sp.Children.Add(img);
        sp.Children.Add(new TextBlock
        {
            Text = Cortable(nombre), FontSize = 11, Foreground = Pal.Texto, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = 30, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 5, 0, 0), LineHeight = 14.5, LineStackingStrategy = LineStackingStrategy.BlockLineHeight
        });
        var b = new Border
        {
            Width = CarpetaCelda - 6, Margin = new Thickness(3), Padding = new Thickness(4, 8, 4, 6), CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = sp, ToolTip = f.Name, Tag = ruta
        };
        b.MouseEnter += (s, e) => b.Background = Pal.Resalte;
        b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
        b.MouseRightButtonUp += (s, e) => { e.Handled = true; MenuArchivo(b, ruta); };

        // Arrastrar la celda fuera del panel copia el archivo (al escritorio, a otra carpeta, a un correo…).
        Point inicio = new Point();
        bool apretado = false, arrastro = false;
        b.MouseLeftButtonDown += (s, e) => { apretado = true; arrastro = false; inicio = e.GetPosition(b); };
        b.MouseMove += (s, e) =>
        {
            if (!apretado || e.LeftButton != MouseButtonState.Pressed) { apretado = false; return; }
            var d = e.GetPosition(b) - inicio;
            if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            apretado = false; arrastro = true;
            ArrastrarArchivo(b, ruta);
        };
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            apretado = false;
            if (arrastro) { arrastro = false; return; }
            if (esDir) { pilaCarpeta.Push(carpetaActual); LlenarCarpeta(ruta); return; }
            CerrarCarpeta();
            try { var url = Accesos.UrlDe(ruta); Process.Start(url != null ? new ProcessStartInfo(url) { UseShellExecute = true } : new ProcessStartInfo(ruta) { UseShellExecute = true, WorkingDirectory = dir }); }
            catch (Exception ex)
            {
                var w = ex as System.ComponentModel.Win32Exception;
                if (w == null || w.NativeErrorCode != 1223)
                    MessageBox.Show(string.Format(T.X("No pude abrir {0}:\n{1}", "Couldn't open {0}:\n{1}"), nombre, ex.Message), "Lateral");
            }
            PedirEsconder();
        };
        return b;
    }

    // Mientras sale el menú de Windows o se arrastra, el panel no se cierra al perder el mouse.
    void Sostener(Action accion)
    {
        var pop = carpeta;
        if (pop == null) return;
        pop.StaysOpen = true;
        try { accion(); }
        finally { if (carpeta == pop && pop.IsOpen) pop.StaysOpen = false; }
    }

    void ArrastrarArchivo(Border celda, string ruta)
    {
        var datos = new DataObject(DataFormats.FileDrop, new[] { ruta });
        Sostener(() =>
        {
            Topes.Ocupar();
            try { DragDrop.DoDragDrop(celda, datos, DragDropEffects.Copy); }
            catch (Exception ex) { Log("arrastrar desde carpeta: " + ex.Message); }
            finally { Topes.Soltar(); }
        });
        celda.Background = Brushes.Transparent;
    }

    void MenuArchivo(Border celda, string ruta)
    {
        var src = PresentationSource.FromVisual(celda) as HwndSource;
        string dir = carpetaActual, verbo = null;
        bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        Sostener(() => { verbo = MenuShell.Mostrar(src, ruta, shift); });
        celda.Background = Brushes.Transparent;
        if (verbo == null || carpeta == null || carpetaActual != dir) return;
        Log("menú de Windows en carpeta: " + (verbo == "" ? "(sin nombre)" : verbo));
        if (verbo == "rename") { Renombrar(celda, ruta); return; }
        // Eliminar, pegar, comprimir… cambian la carpeta: se vuelve a leer (otra vez un poco después, por lo que tarda).
        RefrescarCarpeta(400);
        RefrescarCarpeta(1500);
    }

    void RefrescarCarpeta(int ms)
    {
        string dir = carpetaActual;
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (s, e) =>
        {
            t.Stop();
            if (carpeta == null || carpetaActual != dir || !Directory.Exists(dir)) return;
            double y = carpetaScroll.VerticalOffset;
            LlenarCarpeta(dir);
            carpetaScroll.ScrollToVerticalOffset(y);
        };
        t.Start();
    }

    // «Cambiar nombre»: el nombre de la celda se vuelve un cuadro de texto; Enter guarda y Esc cancela.
    void Renombrar(Border celda, string ruta)
    {
        var sp = celda.Child as StackPanel;
        if (sp == null || sp.Children.Count < 2) return;
        var etiqueta = sp.Children[1];
        string viejo = Path.GetFileName(ruta);
        var caja = new TextBox
        {
            Text = viejo, FontSize = 11, Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap, MaxHeight = 46,
            Background = Pal.Fondo, Foreground = Pal.Texto, BorderBrush = new SolidColorBrush(Pal.Acento), CaretBrush = Pal.Texto, TextAlignment = TextAlignment.Center
        };
        sp.Children.RemoveAt(1);
        sp.Children.Add(caja);
        bool hecho = false;
        Action<bool> terminar = guardar =>
        {
            if (hecho) return;
            hecho = true;
            string nuevo = caja.Text.Trim();
            if (guardar && nuevo.Length > 0 && nuevo != viejo)
            {
                try
                {
                    string destino = Path.Combine(Path.GetDirectoryName(ruta), nuevo);
                    if (Directory.Exists(ruta)) Directory.Move(ruta, destino); else File.Move(ruta, destino);
                    Log("renombrado en carpeta");
                }
                catch (Exception ex) { MessageBox.Show(string.Format(T.X("No pude cambiar el nombre:\n{0}", "Couldn't rename it:\n{0}"), ex.Message), "Lateral"); }
            }
            RefrescarCarpeta(1);
        };
        caja.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; terminar(true); }
            else if (e.Key == Key.Escape) { e.Handled = true; terminar(false); }
        };
        caja.LostKeyboardFocus += (s, e) => terminar(true);
        caja.Loaded += (s, e) =>
        {
            // El panel no recibe el teclado solo: se le da el foco a su ventana.
            var src = PresentationSource.FromVisual(caja) as HwndSource;
            if (src != null) SetForegroundWindow(src.Handle);
            caja.Focus();
            Keyboard.Focus(caja);
            int punto = Directory.Exists(ruta) ? -1 : viejo.LastIndexOf('.');
            caja.Select(0, punto > 0 ? punto : viejo.Length);
        };
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
}
