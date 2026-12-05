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
        carpetaLista.Children.Clear();
        carpetaCuenta.Text = "";
        carpetaScroll.ScrollToTop();

        List<FileSystemInfo> todo;
        try
        {
            var ocultos = Cfg.PanelOcultos ? FileAttributes.System : FileAttributes.Hidden | FileAttributes.System;
            var lista = new DirectoryInfo(dir).EnumerateFileSystemInfos().Where(f => (f.Attributes & ocultos) == 0)
                .OrderBy(f => f is DirectoryInfo ? 0 : 1);
            // Las carpetas siempre primero; luego por nombre, por fecha (lo más nuevo arriba) o por tipo.
            if (Cfg.PanelOrden == "fecha") lista = lista.ThenByDescending(f => f.LastWriteTime);
            else if (Cfg.PanelOrden == "tipo") lista = lista.ThenBy(f => f.Extension, StringComparer.OrdinalIgnoreCase);
            todo = lista.ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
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
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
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
}
