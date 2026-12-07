// El botón del portapapeles en Cenit y su panel: lo fijado arriba, lo reciente abajo (hasta 10).
// Clic en algo lo pega donde estabas escribiendo; el alfiler lo fija y la X lo quita.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class BarraSuperior
{
    Border portapapeles;
    TextBlock portapapelesG;
    Popup panelClip;
    StackPanel listaClip;
    IntPtr ventanaAntes;   // donde estabas escribiendo al abrir el panel: ahí se pega
    static bool clipCargado;

    public bool ClipAbierto { get { return panelClip != null && panelClip.IsOpen; } }

    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    void ConstruirPortapapeles()
    {
        portapapelesG = Glifo("");   // Paste
        portapapeles = Pieza(portapapelesG, AbrirPortapapeles);
        portapapeles.ToolTip = T.X("Portapapeles: lo último que copiaste", "Clipboard: what you copied last");
    }

    void EscucharPortapapeles()
    {
        if (!clipCargado) { clipCargado = true; Portapapeles.Cargar(); }
        AddClipboardFormatListener(hwnd);
        Portapapeles.Cambio += AlCambiarClip;
    }

    void DejarPortapapeles()
    {
        Portapapeles.Cambio -= AlCambiarClip;
        if (hwnd != IntPtr.Zero) RemoveClipboardFormatListener(hwnd);
        if (panelClip != null) panelClip.IsOpen = false;
    }

    void AlCambiarClip() { if (ClipAbierto) LlenarPortapapeles(); }

    // WM_CLIPBOARDUPDATE: se lee un poco después, cuando el otro programa ya soltó el portapapeles.
    void ClipCambio()
    {
        if (!Cfg.SupPortapapeles) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)Portapapeles.AlCambiar);
    }

    void AbrirPortapapeles()
    {
        if (ClipAbierto) { panelClip.IsOpen = false; return; }
        ventanaAntes = GetForegroundWindow();
        tEsconder.Stop();
        listaClip = new StackPanel();
        var scroll = new ScrollViewer { Content = listaClip, MaxHeight = 470, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var caja = new Border
        {
            Width = 360, Padding = new Thickness(10), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1),
            Background = Pal.TipFondo, BorderBrush = Pal.Borde, Child = scroll,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.4 }
        };
        TextElementFuente(caja);
        panelClip = new Popup
        {
            Child = new Border { Padding = new Thickness(10), Child = caja }, PlacementTarget = portapapeles, Placement = PlacementMode.Bottom,
            StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade, HorizontalOffset = -150
        };
        panelClip.Closed += (s, e) => { if (Cfg.CenitEsconder && !IsMouseOver) tEsconder.Start(); };
        LlenarPortapapeles();
        panelClip.IsOpen = true;
    }

    static void TextElementFuente(FrameworkElement e) { System.Windows.Documents.TextElement.SetFontFamily(e, new FontFamily("Segoe UI")); }

    void LlenarPortapapeles()
    {
        if (listaClip == null) return;
        listaClip.Children.Clear();
        var cabeza = new DockPanel { Margin = new Thickness(4, 0, 0, 6) };
        if (Portapapeles.Recientes.Any())
        {
            var borrar = BotonTexto(T.X("Borrar recientes", "Clear recent"), () => Portapapeles.BorrarRecientes());
            DockPanel.SetDock(borrar, Dock.Right);
            cabeza.Children.Add(borrar);
        }
        cabeza.Children.Add(new TextBlock { Text = T.X("Portapapeles", "Clipboard"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Pal.Texto, VerticalAlignment = VerticalAlignment.Center });
        listaClip.Children.Add(cabeza);

        if (!Cfg.SupPortapapeles) { Nota(T.X("El historial está apagado en Ajustes → Cenit.", "History is off in Settings → Cenit.")); return; }
        if (Portapapeles.Items.Count == 0)
        {
            Nota(T.X("Copia algo (Ctrl+C) y aparece aquí. Guarda las últimas 10 cosas; fija con el alfiler lo que no quieras perder.",
                     "Copy something (Ctrl+C) and it shows up here. It keeps the last 10 things; pin what you don't want to lose."));
            return;
        }
        var fijos = Portapapeles.Fijos.ToList();
        if (fijos.Count > 0)
        {
            Titulo(T.X("Fijados", "Pinned"));
            foreach (var r in fijos) listaClip.Children.Add(FilaClip(r));
        }
        var recientes = Portapapeles.Recientes.ToList();
        if (recientes.Count > 0)
        {
            Titulo(T.X("Recientes", "Recent"));
            foreach (var r in recientes) listaClip.Children.Add(FilaClip(r));
        }
    }

    void Titulo(string t)
    {
        listaClip.Children.Add(new TextBlock { Text = t, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Pal.Tenue, Margin = new Thickness(6, 8, 0, 4) });
    }

    void Nota(string t)
    {
        listaClip.Children.Add(new TextBlock { Text = t, FontSize = 12, Foreground = Pal.Tenue, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 6, 6, 8) });
    }

    Border BotonTexto(string texto, Action accion)
    {
        var b = new Border
        {
            Padding = new Thickness(8, 3, 8, 3), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = texto, FontSize = 11.5, Foreground = Pal.Tenue }
        };
        b.MouseEnter += (s, e) => b.Background = Pal.Resalte;
        b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
        b.MouseLeftButtonUp += (s, e) => { e.Handled = true; accion(); };
        return b;
    }

    Border BotonGlifo(string g, string ayuda, Brush color, Action accion)
    {
        var t = new TextBlock { Text = g, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12, Foreground = color, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = t, ToolTip = ayuda, Opacity = 0.75 };
        b.MouseEnter += (s, e) => { b.Background = Pal.Resalte; b.Opacity = 1; };
        b.MouseLeave += (s, e) => { b.Background = Brushes.Transparent; b.Opacity = 0.75; };
        b.MouseLeftButtonUp += (s, e) => { e.Handled = true; accion(); };
        return b;
    }

    FrameworkElement FilaClip(Recorte r)
    {
        // Lo que se copió: el texto (hasta 3 renglones), la imagen chiquita o los archivos.
        FrameworkElement vista;
        if (r.Tipo == "imagen" && r.Mini != null)
            vista = new Image { Source = r.Mini, MaxHeight = 70, MaxWidth = 260, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
        else
        {
            string t = r.Resumen ?? "";
            if (t.Length > 300) t = t.Substring(0, 300);
            t = t.Replace("\r\n", "\n").Replace('\t', ' ').Trim();
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (r.Tipo == "archivos")
                sp.Children.Add(new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13, Foreground = Pal.Texto, Margin = new Thickness(0, 1, 7, 0), VerticalAlignment = VerticalAlignment.Top });
            sp.Children.Add(new TextBlock { Text = t, FontSize = 12.5, Foreground = Pal.Texto, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 52, MaxWidth = 270 });
            vista = sp;
        }
        var cuando = new TextBlock { Text = Hace(r.Cuando), FontSize = 10.5, Foreground = Pal.Tenue, Margin = new Thickness(0, 3, 0, 0) };
        var izq = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        izq.Children.Add(vista);
        izq.Children.Add(cuando);

        var alfiler = BotonGlifo(r.Fijo ? "" : "", r.Fijo ? T.X("Desfijar", "Unpin") : T.X("Fijar (no se borra)", "Pin (won't be cleared)"),
            r.Fijo ? (Brush)new SolidColorBrush(Pal.Acento) : Pal.Texto, () =>
            {
                if (!Portapapeles.Fijar(r, !r.Fijo))
                    MessageBox.Show(string.Format(T.X("Ya tienes {0} fijados: desfija alguno primero.", "You already have {0} pinned: unpin one first."), Portapapeles.MaxFijos), "Lateral");
            });
        var quitar = BotonGlifo("", T.X("Quitar", "Remove"), Pal.Texto, () => Portapapeles.Quitar(r));
        var botones = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6, 0, 0, 0) };
        botones.Children.Add(alfiler);
        botones.Children.Add(quitar);

        var dp = new DockPanel();
        DockPanel.SetDock(botones, Dock.Right);
        dp.Children.Add(botones);
        dp.Children.Add(izq);
        var fila = new Border
        {
            Child = dp, Padding = new Thickness(8, 6, 4, 6), Margin = new Thickness(0, 1, 0, 1), CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent, Cursor = Cursors.Hand,
            ToolTip = T.X("Clic: pegar · Clic derecho: más opciones", "Click: paste · Right-click: more options")
        };
        fila.MouseEnter += (s, e) => fila.Background = Pal.Resalte;
        fila.MouseLeave += (s, e) => fila.Background = Brushes.Transparent;
        fila.MouseLeftButtonUp += (s, e) => { e.Handled = true; Pegar(r, true); };
        fila.MouseRightButtonUp += (s, e) =>
        {
            e.Handled = true;
            dueño.Menu(new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(T.X("Pegar", "Paste"), () => Pegar(r, true)),
                new KeyValuePair<string, Action>(T.X("Solo copiar", "Copy only"), () => Pegar(r, false)),
                new KeyValuePair<string, Action>(r.Fijo ? T.X("Desfijar", "Unpin") : T.X("Fijar", "Pin"), () => Portapapeles.Fijar(r, !r.Fijo)),
                new KeyValuePair<string, Action>(null, null),
                new KeyValuePair<string, Action>(T.X("Quitar", "Remove"), () => Portapapeles.Quitar(r))
            });
        };
        return fila;
    }

    static string Hace(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalSeconds < 60) return T.X("ahora", "just now");
        if (d.TotalMinutes < 60) return string.Format(T.X("hace {0} min", "{0} min ago"), (int)d.TotalMinutes);
        if (d.TotalHours < 24) return string.Format(T.X("hace {0} h", "{0} h ago"), (int)d.TotalHours);
        return t.ToString("d MMM", System.Globalization.CultureInfo.CurrentCulture);
    }

    // Lo pone en el portapapeles y, si se pide, lo pega (Ctrl+V) en la ventana donde estabas.
    void Pegar(Recorte r, bool pegar)
    {
        if (!Portapapeles.Copiar(r)) { MessageBox.Show(T.X("Otro programa tiene ocupado el portapapeles; prueba otra vez.", "Another program is using the clipboard; try again."), "Lateral"); return; }
        if (panelClip != null) panelClip.IsOpen = false;
        if (!pegar) return;
        var destino = ventanaAntes;
        Barra.Despues(120, () =>
        {
            if (destino != IntPtr.Zero && GetForegroundWindow() != destino) SetForegroundWindow(destino);
            Barra.Despues(60, () =>
            {
                const byte CTRL = 0x11, V = 0x56; const uint ARRIBA = 2;
                keybd_event(CTRL, 0, 0, UIntPtr.Zero);
                keybd_event(V, 0, 0, UIntPtr.Zero);
                keybd_event(V, 0, ARRIBA, UIntPtr.Zero);
                keybd_event(CTRL, 0, ARRIBA, UIntPtr.Zero);
            });
        });
    }
}
