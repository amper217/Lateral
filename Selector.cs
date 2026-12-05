// Lateral: el selector de ventanas. Al pasar el mouse por una app abierta sale un panel con una vista en vivo
// de cada una de sus ventanas: clic para ir a ella, la ✕ para cerrarla. Las vistas las dibuja Windows (DWM).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// Las vistas en vivo de Windows: se registran sobre una ventana nuestra y DWM las pinta encima.
static class Miniatura
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct PROPS
    {
        public uint dwFlags; public RECT rcDestination; public RECT rcSource; public byte opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
        [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
    }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr destino, IntPtr fuente, out IntPtr mini);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr mini);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr mini, ref PROPS p);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr mini, out SIZE s);

    public static IntPtr Registrar(IntPtr destino, IntPtr fuente)
    {
        IntPtr m;
        try { return DwmRegisterThumbnail(destino, fuente, out m) == 0 ? m : IntPtr.Zero; }
        catch { return IntPtr.Zero; }
    }

    public static void Quitar(IntPtr m) { if (m != IntPtr.Zero) try { DwmUnregisterThumbnail(m); } catch { } }

    public static Size Tamaño(IntPtr m)
    {
        SIZE s;
        return m != IntPtr.Zero && DwmQueryThumbnailSourceSize(m, out s) == 0 && s.cx > 0 && s.cy > 0 ? new Size(s.cx, s.cy) : Size.Empty;
    }

    // La vista dentro de "r" (píxeles de nuestra ventana), centrada y sin deformarse ni agrandarse.
    public static bool Poner(IntPtr m, Rect r, bool visible)
    {
        if (m == IntPtr.Zero) return false;
        var s = Tamaño(m);
        Rect d = r;
        if (!s.IsEmpty)
        {
            double k = Math.Min(1, Math.Min(r.Width / s.Width, r.Height / s.Height));
            double w = s.Width * k, h = s.Height * k;
            d = new Rect(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        }
        var p = new PROPS
        {
            dwFlags = 0x1 | 0x4 | 0x8 | 0x10,   // destino, opacidad, visible, toda la ventana (no solo el área cliente)
            rcDestination = new RECT { Left = (int)Math.Round(d.Left), Top = (int)Math.Round(d.Top), Right = (int)Math.Round(d.Right), Bottom = (int)Math.Round(d.Bottom) },
            opacity = 255, fVisible = visible, fSourceClientAreaOnly = false
        };
        return DwmUpdateThumbnailProperties(m, ref p) == 0;
    }
}

partial class Barra
{
    const double VistaAncho = 208, VistaAlto = 128;

    Popup selector;
    Border selectorCaja;
    Elemento selectorDe, selectorPendiente;
    FrameworkElement selectorBoton;
    VidrioSuelto vidrioSelector;
    bool selectorListo;
    readonly DispatcherTimer tSelector = new DispatcherTimer(), tCerrarSelector = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
    // Cada vista: su recuadro en el panel, la ventana que muestra y el registro en DWM.
    class Vista { public Border Area; public FrameworkElement Respaldo; public IntPtr Ventana, Mini; public bool Viva; }
    readonly List<Vista> vistas = new List<Vista>();

    // Para las pruebas.
    public bool SelectorAbierto { get { return selector != null && selector.IsOpen; } }
    public int SelectorTarjetas { get { return vistas.Count; } }
    public int SelectorVivas { get { return vistas.Count(v => v.Viva); } }
    bool MouseEnSelector { get { return selectorCaja != null && SelectorAbierto && selectorCaja.IsMouseOver; } }

    void PrepararSelector()
    {
        if (selectorListo) return;
        selectorListo = true;
        tSelector.Tick += (s, e) =>
        {
            tSelector.Stop();
            if (selectorBoton != null && selectorBoton.IsMouseOver && selectorPendiente != null) MostrarSelector(selectorPendiente, selectorBoton);
        };
        tCerrarSelector.Tick += (s, e) =>
        {
            tCerrarSelector.Stop();
            if (MouseEnSelector || (selectorBoton != null && selectorBoton.IsMouseOver && selectorDe != null)) return;
            CerrarSelector();
            if (!IsMouseOver) PedirEsconder();
        };
    }

    // Se engancha en cada ícono de la barra.
    void SelectorEnIcono(Border b, Elemento e)
    {
        PrepararSelector();
        b.MouseEnter += (s, ev) => PasarSobre(b, e);
        b.MouseLeave += (s, ev) =>
        {
            if (selectorPendiente == e && !SelectorAbierto) tSelector.Stop();
            if (SelectorAbierto) CerrarSelectorLuego();
        };
        b.ToolTipOpening += (s, ev) => { if (SelectorAbierto) ev.Handled = true; };
    }

    void PasarSobre(FrameworkElement b, Elemento e)
    {
        if (!Cfg.VistaVentanas || arrastrando || menuAbierto || vista) return;
        if (Ventanas.ExeDe(e) == null) { if (SelectorAbierto) CerrarSelectorLuego(); return; }
        tCerrarSelector.Stop();
        if (SelectorAbierto && selectorDe == e) return;
        selectorPendiente = e; selectorBoton = b;
        // La primera vez espera un poco (no salta con solo cruzar la barra); ya abierto, cambia de app al instante.
        tSelector.Interval = TimeSpan.FromMilliseconds(SelectorAbierto ? 90 : 450);
        tSelector.Stop();
        tSelector.Start();
    }

    void CerrarSelectorLuego()
    {
        PrepararSelector();
        tCerrarSelector.Stop();
        tCerrarSelector.Start();
    }

    public void MostrarSelector(Elemento e, FrameworkElement boton)
    {
        PrepararSelector();
        string exe = Ventanas.ExeDe(e);
        List<IntPtr> lista = null;
        if (exe != null) { try { Ventanas.Abiertas().TryGetValue(exe, out lista); } catch { } }
        CerrarSelector();
        if (lista == null || lista.Count == 0) return;
        tEsconder.Stop();
        selectorDe = e; selectorBoton = boton;
        if (boton.ToolTip is ToolTip) ((ToolTip)boton.ToolTip).IsOpen = false;

        if (vidrioSelector == null) vidrioSelector = new VidrioSuelto();
        bool vidrio = Pal.Vidrio && vidrioSelector.Crear();
        var mon = ElegirMonitor().Trabajo;

        // Arriba: el ícono, el nombre de la app y cuántas ventanas tiene.
        var cabeza = new DockPanel { Margin = new Thickness(6, 2, 6, 8) };
        var fuente = IconoDelBoton(boton);
        if (fuente != null)
        {
            var ic = new Image { Source = fuente, Width = 20, Height = 20, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(ic, Dock.Left);
            cabeza.Children.Add(ic);
        }
        var cuenta = new TextBlock
        {
            Text = lista.Count == 1 ? T.X("1 ventana", "1 window") : string.Format(T.X("{0} ventanas", "{0} windows"), lista.Count),
            FontSize = 11, Foreground = Pal.Tenue, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0)
        };
        DockPanel.SetDock(cuenta, Dock.Right);
        cabeza.Children.Add(cuenta);
        cabeza.Children.Add(new TextBlock { Text = e.Nombre, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Pal.Texto, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });

        // Las tarjetas van en el sentido de la barra y saltan de línea si no caben en la pantalla.
        var tarjetas = new WrapPanel { Orientation = Horizontal ? Orientation.Horizontal : Orientation.Vertical };
        if (Horizontal) tarjetas.MaxWidth = Math.Max(VistaAncho + 40, mon.Width - 60);
        else tarjetas.MaxHeight = Math.Max(VistaAlto + 80, mon.Height - 100);
        foreach (var h in lista.Take(16)) tarjetas.Children.Add(Tarjeta(h, fuente));

        var cuerpo = new StackPanel();
        cuerpo.Children.Add(cabeza);
        cuerpo.Children.Add(tarjetas);
        selectorCaja = new Border
        {
            Child = cuerpo, Padding = new Thickness(8), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1),
            Background = vidrio ? Pal.Fondo : Pal.TipFondo,
            BorderBrush = vidrio ? (Brush)new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)) : Pal.Borde
        };
        TextElement.SetFontFamily(selectorCaja, new FontFamily("Segoe UI"));
        selectorCaja.MouseEnter += (s, ev) => tCerrarSelector.Stop();
        selectorCaja.MouseLeave += (s, ev) => CerrarSelectorLuego();
        var marco = new Border { Child = selectorCaja };
        if (!vidrio)
        {
            marco.Padding = new Thickness(10);
            selectorCaja.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.4 };
        }

        var pop = new Popup { Child = marco, Placement = PlacementMode.Absolute, StaysOpen = true, AllowsTransparency = true, PopupAnimation = PopupAnimation.None };
        selector = pop;
        marco.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var tam = marco.DesiredSize;

        // Pegado a la orilla de la barra, centrado en el ícono, sin salirse de la pantalla.
        var bar = EnPantalla(Caja);
        var ri = EnPantalla(boton);
        const double hueco = 8;
        double x, y;
        switch (Cfg.Lado)
        {
            case "izquierda": x = bar.Right + hueco; y = ri.Top + ri.Height / 2 - tam.Height / 2; break;
            case "abajo": y = bar.Top - hueco - tam.Height; x = ri.Left + ri.Width / 2 - tam.Width / 2; break;
            case "arriba": y = bar.Bottom + hueco; x = ri.Left + ri.Width / 2 - tam.Width / 2; break;
            default: x = bar.Left - hueco - tam.Width; y = ri.Top + ri.Height / 2 - tam.Height / 2; break;
        }
        pop.HorizontalOffset = Math.Max(mon.Left + 4, Math.Min(x, mon.Right - tam.Width - 4));
        pop.VerticalOffset = Math.Max(mon.Top + 4, Math.Min(y, mon.Bottom - tam.Height - 4));
        pop.IsOpen = true;
        marco.UpdateLayout();
        PonerVistas();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)PonerVistas);
    }

    Border Tarjeta(IntPtr h, ImageSource icono)
    {
        string texto = Ventanas.Titulo(h);
        var titulo = new TextBlock
        {
            Text = texto, FontSize = 12, Foreground = Pal.Texto, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 4, 0), ToolTip = texto
        };
        var equis = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 9, Foreground = Pal.Texto };
        var cerrar = new Border
        {
            Child = equis, Padding = new Thickness(7, 5, 7, 5), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent,
            Cursor = Cursors.Hand, Opacity = 0, ToolTip = T.X("Cerrar ventana", "Close window"), VerticalAlignment = VerticalAlignment.Center
        };
        cerrar.MouseEnter += (s, ev) => { cerrar.Background = new SolidColorBrush(Color.FromRgb(0xE8, 0x3A, 0x4A)); equis.Foreground = Brushes.White; };
        cerrar.MouseLeave += (s, ev) => { cerrar.Background = Brushes.Transparent; equis.Foreground = Pal.Texto; };
        cerrar.MouseLeftButtonDown += (s, ev) => ev.Handled = true;
        cerrar.MouseLeftButtonUp += (s, ev) => { ev.Handled = true; CerrarVentanaDelSelector(h); };
        var cabeza = new DockPanel { Margin = new Thickness(0, 0, 0, 6), Width = VistaAncho };
        DockPanel.SetDock(cerrar, Dock.Right);
        cabeza.Children.Add(cerrar);
        cabeza.Children.Add(titulo);

        // Si Windows no puede dibujar la vista (una ventana minimizada), se ve el ícono de la app.
        var respaldo = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        if (icono != null) respaldo.Children.Add(new Image { Source = icono, Width = 44, Height = 44, Opacity = 0.9 });
        respaldo.Children.Add(new TextBlock
        {
            Text = Ventanas.Minimizada(h) ? T.X("Minimizada", "Minimized") : "", FontSize = 11, Foreground = Pal.Tenue,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0)
        });
        var area = new Border
        {
            Width = VistaAncho, Height = VistaAlto, CornerRadius = new CornerRadius(8), Child = respaldo,
            Background = new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0))
        };
        vistas.Add(new Vista { Area = area, Respaldo = respaldo, Ventana = h });

        var acento = new SolidColorBrush(Color.FromArgb(0xB0, Pal.Acento.R, Pal.Acento.G, Pal.Acento.B));
        var cuerpo = new StackPanel();
        cuerpo.Children.Add(cabeza);
        cuerpo.Children.Add(area);
        var t = new Border
        {
            Child = cuerpo, Padding = new Thickness(8), Margin = new Thickness(3), CornerRadius = new CornerRadius(12),
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1.5), Cursor = Cursors.Hand, Tag = h
        };
        t.MouseEnter += (s, ev) => { t.Background = Pal.Resalte; t.BorderBrush = acento; cerrar.Opacity = 1; };
        t.MouseLeave += (s, ev) => { t.Background = Brushes.Transparent; t.BorderBrush = Brushes.Transparent; cerrar.Opacity = 0; };
        t.MouseLeftButtonUp += (s, ev) =>
        {
            if (ev.Handled) return;
            ev.Handled = true;
            CerrarSelector();
            Ventanas.Activar(h);
            PedirEsconder();
        };
        return t;
    }

    // Registra las vistas en DWM (una vez) y las acomoda sobre su recuadro.
    void PonerVistas()
    {
        if (!SelectorAbierto || selectorCaja == null) return;
        var src = PresentationSource.FromVisual(selectorCaja) as HwndSource;
        if (src == null || src.CompositionTarget == null) return;
        var px = src.CompositionTarget.TransformToDevice;
        foreach (var v in vistas)
        {
            if (v.Mini == IntPtr.Zero) v.Mini = Miniatura.Registrar(src.Handle, v.Ventana);
            if (v.Mini == IntPtr.Zero) { v.Viva = false; v.Respaldo.Visibility = Visibility.Visible; continue; }
            var tam = Miniatura.Tamaño(v.Mini);
            // Una ventana minimizada solo deja ver su barra de título: mejor el ícono.
            bool util = !tam.IsEmpty && !(Ventanas.Minimizada(v.Ventana) && (tam.Width < 200 || tam.Height < 100));
            Rect r;
            try
            {
                var t = v.Area.TransformToAncestor(src.RootVisual);
                r = new Rect(px.Transform(t.Transform(new Point(3, 3))), px.Transform(t.Transform(new Point(v.Area.ActualWidth - 3, v.Area.ActualHeight - 3))));
            }
            catch { continue; }
            v.Viva = Miniatura.Poner(v.Mini, r, util) && util;
            v.Respaldo.Visibility = v.Viva ? Visibility.Hidden : Visibility.Visible;
        }
        if (vidrioSelector != null)
        {
            try
            {
                var a = selectorCaja.PointToScreen(new Point(0, 0));
                var b = selectorCaja.PointToScreen(new Point(selectorCaja.ActualWidth, selectorCaja.ActualHeight));
                vidrioSelector.Poner(src.Handle, (int)Math.Round(a.X), (int)Math.Round(a.Y), (int)Math.Round(b.X - a.X), (int)Math.Round(b.Y - a.Y), 16 * escala);
            }
            catch { }
        }
    }

    void CerrarVentanaDelSelector(IntPtr h)
    {
        Ventanas.Cerrar(h);
        var e = selectorDe; var b = selectorBoton;
        // La app puede preguntar si guardar: se vuelve a mirar en un momento.
        Despues(500, () =>
        {
            if (selectorDe != e || e == null || b == null) return;
            if (MouseEnSelector || b.IsMouseOver) MostrarSelector(e, b);
            else { CerrarSelector(); if (!IsMouseOver) PedirEsconder(); }
        });
    }

    public void CerrarSelector()
    {
        tSelector.Stop(); tCerrarSelector.Stop();
        foreach (var v in vistas) Miniatura.Quitar(v.Mini);
        vistas.Clear();
        if (selector != null) { selector.IsOpen = false; selector = null; }
        if (vidrioSelector != null) vidrioSelector.Quitar();
        selectorCaja = null;
        selectorDe = null;
    }

    static ImageSource IconoDelBoton(DependencyObject d)
    {
        if (d == null) return null;
        var img = d as Image;
        if (img != null && img.Source != null) return img.Source;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var r = IconoDelBoton(VisualTreeHelper.GetChild(d, i));
            if (r != null) return r;
        }
        return null;
    }
}
