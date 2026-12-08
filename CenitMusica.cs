// La música en Cenit: en la barra solo el título (corto, para que no se monte sobre lo del centro) y el botón de pausa.
// Clic en la pieza abre el reproductor: portada, título completo, artista, álbum, de qué app viene, la barra de avance
// y anterior / pausa / siguiente, aleatorio y repetir (los que la app permita).
// Mientras el panel está cerrado no se lee nada de esto: solo el título cada 3 s, como antes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class BarraSuperior
{
    public const double AnchoMusica = 170;   // el título en la barra; el resto, con «…» y completo en el reproductor

    Popup panelRepro;
    DispatcherTimer tRepro;
    bool leyendoRepro;
    string portadaDe;            // la canción cuya portada se ve
    IntPtr ventanaRepro;         // la ventana de la app que suena (clic en su nombre la trae)
    Musica.Pista pistaRepro;
    Border reproPortada, reproPortadaVacia, bAnterior, bPausa, bSiguiente, bAleatorio, bRepetir, reproAvance, reproLleno, reproCabeza;
    TextBlock reproTitulo, reproArtista, reproAlbum, reproApp, reproPos, reproDur, gPausa, gRepetir;
    Image reproAppIcono;
    FrameworkElement reproLineaAvance;

    public double MusicaAncho { get { return musicaTexto.MaxWidth; } }
    public bool RelojReproAndando { get { return tRepro != null && tRepro.IsEnabled; } }
    public bool ReproAbierto { get { return panelRepro != null && panelRepro.IsOpen; } }

    const string GAnterior = "", GSiguiente = "", GPlay = "", GPausa = "",
        GAleatorio = "", GRepetirTodo = "", GRepetirUna = "", GNota = "";

    public void AbrirReproductor()
    {
        if (ReproAbierto) { panelRepro.IsOpen = false; return; }
        tEsconder.Stop();
        var caja = ArmarReproductor();
        const double ancho = AnchoRepro;
        panelRepro = new Popup
        {
            Child = new Border { Padding = new Thickness(10), Child = caja }, PlacementTarget = musica, Placement = PlacementMode.Bottom,
            StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade,
            HorizontalOffset = (musica.ActualWidth - ancho) / 2 - 10   // centrado debajo de la música
        };
        var este = panelRepro;
        panelRepro.Closed += (s, e) =>
        {
            // Cerrado no queda nada andando ni guardado: ni el reloj, ni la portada.
            if (tRepro != null) tRepro.Stop();
            if (panelRepro == este) { panelRepro = null; pistaRepro = null; portadaDe = null; ventanaRepro = IntPtr.Zero; reproPortada.Background = null; }
            if (Cfg.CenitEsconder && !IsMouseOver) tEsconder.Start();
        };
        if (tRepro == null)
        {
            tRepro = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            tRepro.Tick += (s, e) => LlenarReproductor();
        }
        Emergentes.CerrarAlClicFuera(panelRepro);
        portadaDe = null;
        LlenarReproductor();
        panelRepro.IsOpen = true;
        tRepro.Start();
    }

    const double AnchoRepro = 340;

    // El panel, sin abrirlo: lo usan el reproductor y la vista previa.
    public FrameworkElement ArmarReproductor()
    {
        const double ancho = AnchoRepro;
        var fuente = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        // De qué app viene (clic: la trae al frente).
        reproAppIcono = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(reproAppIcono, BitmapScalingMode.HighQuality);
        reproApp = new TextBlock { FontSize = 11.5, Foreground = Pal.Tenue, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var cab = new StackPanel { Orientation = Orientation.Horizontal };
        cab.Children.Add(reproAppIcono); cab.Children.Add(reproApp);
        reproCabeza = new Border { Child = cab, Padding = new Thickness(6, 3, 8, 3), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
        reproCabeza.MouseEnter += (s, e) => { if (ventanaRepro != IntPtr.Zero) reproCabeza.Background = Pal.Resalte; };
        reproCabeza.MouseLeave += (s, e) => reproCabeza.Background = Brushes.Transparent;
        reproCabeza.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            if (ventanaRepro == IntPtr.Zero) return;
            panelRepro.IsOpen = false;
            Ventanas.Activar(ventanaRepro);
        };

        // Portada (o una nota si la app no manda imagen) y los nombres completos.
        reproPortadaVacia = new Border
        {
            Width = 84, Height = 84, CornerRadius = new CornerRadius(10), Background = Pal.Resalte,
            Child = new TextBlock { Text = GNota, FontFamily = fuente, FontSize = 30, Foreground = Pal.Tenue, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        reproPortada = new Border { Width = 84, Height = 84, CornerRadius = new CornerRadius(10), Visibility = Visibility.Collapsed };
        var portada = new Grid { VerticalAlignment = VerticalAlignment.Top };
        portada.Children.Add(reproPortadaVacia); portada.Children.Add(reproPortada);
        reproTitulo = new TextBlock { FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Pal.Texto, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 60 };
        reproArtista = new TextBlock { FontSize = 12.5, Foreground = Pal.Texto, Opacity = 0.85, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) };
        reproAlbum = new TextBlock { FontSize = 11.5, Foreground = Pal.Tenue, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
        var nombres = new StackPanel { Margin = new Thickness(12, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        nombres.Children.Add(reproTitulo); nombres.Children.Add(reproArtista); nombres.Children.Add(reproAlbum);
        var arriba = new DockPanel();
        DockPanel.SetDock(portada, Dock.Left);
        arriba.Children.Add(portada); arriba.Children.Add(nombres);

        // La barra de avance: clic en ella salta a ese punto (si la app lo permite).
        reproLleno = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Pal.Acento), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        var riel = new Grid { Height = 4, VerticalAlignment = VerticalAlignment.Center };
        riel.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = Pal.Resalte });
        riel.Children.Add(reproLleno);
        reproAvance = new Border { Height = 14, Background = Brushes.Transparent, Child = riel };
        reproAvance.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            var p = pistaRepro;
            if (p == null || !p.PuedeBuscar || p.Duracion.Ticks <= 0 || reproAvance.ActualWidth <= 0) return;
            double f = Math.Max(0, Math.Min(1, e.GetPosition(reproAvance).X / reproAvance.ActualWidth));
            Musica.IrA(p, TimeSpan.FromTicks((long)(p.Duracion.Ticks * f)));
            Despues(300, LlenarReproductor);
        };
        reproPos = new TextBlock { FontSize = 10.5, Foreground = Pal.Tenue };
        reproDur = new TextBlock { FontSize = 10.5, Foreground = Pal.Tenue, HorizontalAlignment = HorizontalAlignment.Right };
        var tiempos = new Grid();
        tiempos.Children.Add(reproPos); tiempos.Children.Add(reproDur);
        var avance = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        avance.Children.Add(reproAvance); avance.Children.Add(tiempos);
        reproLineaAvance = avance;

        // Los botones: aleatorio · anterior · pausa · siguiente · repetir.
        bAleatorio = BotonRepro(GAleatorio, T.X("Aleatorio", "Shuffle"), 30, () => { var p = pistaRepro; if (p != null) Musica.Aleatorio(!p.Aleatorio); });
        bAnterior = BotonRepro(GAnterior, T.X("Anterior", "Previous"), 36, () => Musica.Anterior());
        bPausa = BotonRepro(GPausa, T.X("Pausar o seguir", "Play or pause"), 42, () => Musica.PausarOSeguir());
        gPausa = (TextBlock)bPausa.Child;
        gPausa.FontSize = 17;
        bPausa.Background = new SolidColorBrush(Pal.Acento);
        gPausa.Foreground = TextoSobre(Pal.Acento);
        bPausa.MouseEnter += (s, e) => bPausa.Opacity = 0.85;
        bPausa.MouseLeave += (s, e) => bPausa.Opacity = 1;
        bSiguiente = BotonRepro(GSiguiente, T.X("Siguiente", "Next"), 36, () => Musica.Siguiente());
        bRepetir = BotonRepro(GRepetirTodo, T.X("Repetir", "Repeat"), 30, () => { var p = pistaRepro; if (p != null) Musica.Repetir(p.Repetir == 0 ? 2 : p.Repetir == 2 ? 1 : 0); });
        gRepetir = (TextBlock)bRepetir.Child;
        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var b in new[] { bAleatorio, bAnterior, bPausa, bSiguiente, bRepetir }) { b.Margin = new Thickness(5, 0, 5, 0); botones.Children.Add(b); }

        var todo = new StackPanel();
        todo.Children.Add(reproCabeza); todo.Children.Add(arriba); todo.Children.Add(avance); todo.Children.Add(botones);
        var caja = new Border
        {
            Width = ancho, Padding = new Thickness(14, 10, 14, 12), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1),
            Background = Pal.TipFondo, BorderBrush = Pal.Borde, Child = todo,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.4 }
        };
        TextElementFuente(caja);
        return caja;
    }

    public void CerrarReproductor() { if (panelRepro != null) panelRepro.IsOpen = false; if (tRepro != null) tRepro.Stop(); }

    static Brush TextoSobre(Color c)
    {
        double luz = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        return new SolidColorBrush(luz > 0.6 ? Color.FromRgb(0x1A, 0x1D, 0x26) : Colors.White);
    }

    Border BotonRepro(string g, string ayuda, double lado, Action accion)
    {
        var t = new TextBlock { Text = g, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14, Foreground = Pal.Texto, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border { Width = lado, Height = lado, CornerRadius = new CornerRadius(lado / 2), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = t, ToolTip = ayuda, VerticalAlignment = VerticalAlignment.Center };
        b.MouseEnter += (s, e) => { if (b != bPausa) b.Background = Pal.Resalte; };
        b.MouseLeave += (s, e) => { if (b != bPausa) b.Background = (b.Tag as Brush) ?? Brushes.Transparent; };   // Tag: el fondo de «encendido»
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            accion();
            Despues(250, LlenarReproductor);
            Despues(300, PonerMusica);
        };
        return b;
    }

    static void Permitir(Border b, bool si) { b.IsHitTestVisible = si; b.Opacity = si ? 1 : 0.3; }

    // Cada segundo con el panel abierto: lo que suena, el avance y qué botones permite la app.
    async void LlenarReproductor()
    {
        if (leyendoRepro || panelRepro == null) return;
        leyendoRepro = true;
        var panel = panelRepro;
        try
        {
            var p = await Musica.Ahora(true);
            if (panelRepro != panel) return;
            pistaRepro = p;
            if (!MostrarPista(p, DateTimeOffset.Now)) return;

            // Portada y app: solo cuando cambia la canción (no cada segundo).
            string clave = p.App + "|" + p.Titulo + "|" + p.Artista;
            if (clave != portadaDe)
            {
                portadaDe = clave;
                MostrarApp(Musica.AppDe(p.App));
                var img = await Musica.Portada(p, 168);
                if (panelRepro != panel || portadaDe != clave) return;
                MostrarPortada(img);
            }
        }
        catch (Exception ex) { Barra.Log("reproductor: " + ex.Message); }
        finally { leyendoRepro = false; }
    }

    // Lo de la canción (sin esperar nada): nombres, avance y botones. Falso si no suena nada.
    public bool MostrarPista(Musica.Pista p, DateTimeOffset ahora)
    {
        if (p == null || string.IsNullOrEmpty(p.Titulo))
        {
            reproTitulo.Text = T.X("No está sonando nada", "Nothing is playing");
            reproArtista.Text = reproAlbum.Text = "";
            reproApp.Text = "";
            reproAppIcono.Visibility = Visibility.Collapsed;
            reproPortada.Visibility = Visibility.Collapsed;
            reproLineaAvance.Visibility = Visibility.Collapsed;
            foreach (var b in new[] { bAleatorio, bAnterior, bPausa, bSiguiente, bRepetir }) Permitir(b, false);
            portadaDe = null;   // cuando vuelva a sonar algo se lee su app y su portada
            return false;
        }
        reproTitulo.Text = p.Titulo;
        reproTitulo.ToolTip = p.Titulo;
        reproArtista.Text = p.Artista ?? "";
        reproArtista.Visibility = string.IsNullOrEmpty(p.Artista) ? Visibility.Collapsed : Visibility.Visible;
        reproAlbum.Text = p.Album ?? "";
        reproAlbum.Visibility = string.IsNullOrEmpty(p.Album) || p.Album == p.Titulo ? Visibility.Collapsed : Visibility.Visible;

        // Avance: la app dice dónde iba la última vez que avisó; si sigue sonando, se suma lo que pasó desde entonces.
        if (p.Duracion.TotalSeconds >= 1)
        {
            var pos = Musica.PosicionAhora(p, ahora);
            double riel = Math.Max(0, reproAvance.ActualWidth > 0 ? reproAvance.ActualWidth : 312);
            reproLleno.Width = riel * pos.Ticks / p.Duracion.Ticks;
            reproPos.Text = Duracion(pos);
            reproDur.Text = Duracion(p.Duracion);
            reproAvance.Cursor = p.PuedeBuscar ? Cursors.Hand : null;
            reproLineaAvance.Visibility = Visibility.Visible;
        }
        else reproLineaAvance.Visibility = Visibility.Collapsed;

        gPausa.Text = p.Suena ? GPausa : GPlay;
        bPausa.ToolTip = p.Suena ? T.X("Pausar", "Pause") : T.X("Seguir", "Play");
        Permitir(bPausa, p.PuedePausar);
        Permitir(bAnterior, p.PuedeAnterior);
        Permitir(bSiguiente, p.PuedeSiguiente);
        var acento = new SolidColorBrush(Pal.Acento);
        Permitir(bAleatorio, true); Permitir(bRepetir, true);
        bAleatorio.Visibility = p.PuedeAleatorio ? Visibility.Visible : Visibility.Collapsed;
        ((TextBlock)bAleatorio.Child).Foreground = p.Aleatorio ? acento : Pal.Texto;
        // Encendido también lleva fondo: en estilos de acento blanco el color solo no se distingue.
        bAleatorio.Tag = p.Aleatorio ? Pal.Resalte : null;
        bRepetir.Tag = p.Repetir != 0 ? Pal.Resalte : null;
        if (!bAleatorio.IsMouseOver) bAleatorio.Background = (bAleatorio.Tag as Brush) ?? Brushes.Transparent;
        if (!bRepetir.IsMouseOver) bRepetir.Background = (bRepetir.Tag as Brush) ?? Brushes.Transparent;
        bAleatorio.ToolTip = p.Aleatorio ? T.X("Aleatorio: encendido", "Shuffle: on") : T.X("Aleatorio: apagado", "Shuffle: off");
        bRepetir.Visibility = p.PuedeRepetir ? Visibility.Visible : Visibility.Collapsed;
        gRepetir.Text = p.Repetir == 1 ? GRepetirUna : GRepetirTodo;
        gRepetir.Foreground = p.Repetir != 0 ? acento : Pal.Texto;
        bRepetir.ToolTip = p.Repetir == 1 ? T.X("Repetir: esta canción", "Repeat: this song") : p.Repetir == 2 ? T.X("Repetir: toda la lista", "Repeat: all") : T.X("Repetir: apagado", "Repeat: off");

        return true;
    }

    public void MostrarApp(Musica.App app)
    {
        ventanaRepro = app.Ventana;
        reproApp.Text = app.Nombre;
        reproAppIcono.Source = app.Icono;
        reproAppIcono.Visibility = app.Icono != null ? Visibility.Visible : Visibility.Collapsed;
        reproCabeza.Cursor = ventanaRepro != IntPtr.Zero ? Cursors.Hand : null;
        reproCabeza.ToolTip = ventanaRepro != IntPtr.Zero ? T.X("Ir a la app", "Go to the app") : null;
    }

    public void MostrarPortada(ImageSource img)
    {
        reproPortada.Background = img == null ? null : new ImageBrush(img) { Stretch = Stretch.UniformToFill };
        reproPortada.Visibility = img == null ? Visibility.Collapsed : Visibility.Visible;
    }

    public static string Duracion(TimeSpan t)
    {
        if (t.Ticks < 0) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds) : string.Format("{0}:{1:00}", (int)t.TotalMinutes, t.Seconds);
    }
}

// La música o el video que suena (lo que Windows muestra con las teclas multimedia).
static class Musica
{
    public class Pista
    {
        public string Titulo, Artista, Album, App;
        public bool Suena, PuedeAnterior, PuedeSiguiente, PuedePausar, PuedeAleatorio, PuedeRepetir, PuedeBuscar, Aleatorio;
        public int Repetir;                       // 0 apagado, 1 esta canción, 2 toda la lista
        public TimeSpan Inicio, Posicion, Duracion;
        public DateTimeOffset Actualizado;
        public object Miniatura;                  // la portada, sin abrir: se lee solo si se va a ver
    }

    public class App { public string Nombre; public ImageSource Icono; public IntPtr Ventana; }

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

    public static Task<Pista> Ahora() { return Ahora(false); }

    // Sin «todo» (la barra, cada 3 s): solo título, artista y si suena. Con «todo» (el reproductor abierto): lo demás.
    public static async Task<Pista> Ahora(bool todo)
    {
        var s = await Sesion();
        if (s == null) return null;
        var p = await Esperar(s.TryGetMediaPropertiesAsync());
        var info = s.GetPlaybackInfo();
        var r = new Pista
        {
            Titulo = p == null ? null : p.Title, Artista = p == null ? null : p.Artist,
            Suena = info != null && info.PlaybackStatus == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
        };
        if (!todo) return r;
        r.App = s.SourceAppUserModelId;
        if (p != null) { r.Album = p.AlbumTitle; r.Miniatura = p.Thumbnail; }
        if (info != null)
        {
            var c = info.Controls;
            if (c != null)
            {
                r.PuedeAnterior = c.IsPreviousEnabled; r.PuedeSiguiente = c.IsNextEnabled;
                r.PuedePausar = c.IsPlayPauseToggleEnabled || c.IsPauseEnabled || c.IsPlayEnabled;
                r.PuedeAleatorio = c.IsShuffleEnabled; r.PuedeRepetir = c.IsRepeatEnabled; r.PuedeBuscar = c.IsPlaybackPositionEnabled;
            }
            r.Aleatorio = info.IsShuffleActive == true;
            var rep = info.AutoRepeatMode;
            r.Repetir = rep == null ? 0 : rep.Value == Windows.Media.MediaPlaybackAutoRepeatMode.Track ? 1 : rep.Value == Windows.Media.MediaPlaybackAutoRepeatMode.List ? 2 : 0;
        }
        var t = s.GetTimelineProperties();
        if (t != null)
        {
            r.Inicio = t.StartTime;
            r.Posicion = t.Position - t.StartTime;
            r.Duracion = t.EndTime - t.StartTime;
            r.Actualizado = t.LastUpdatedTime;
        }
        return r;
    }

    // Dónde va ahora: lo último que avisó la app más lo que pasó desde entonces (si suena). Nunca fuera de la canción.
    public static TimeSpan PosicionAhora(Pista p, DateTimeOffset ahora)
    {
        var pos = p.Posicion;
        if (p.Suena)
        {
            var desde = ahora - p.Actualizado;
            if (desde.Ticks > 0 && desde < p.Duracion) pos += desde;   // una fecha absurda (algunas apps no la mandan) no suma nada
        }
        if (pos.Ticks < 0) pos = TimeSpan.Zero;
        if (pos > p.Duracion) pos = p.Duracion;
        return pos;
    }

    // La portada, leída del stream que manda la app y achicada a «px» de alto; congelada y sin el archivo abierto.
    public static async Task<BitmapSource> Portada(Pista p, int px)
    {
        var refe = p == null ? null : p.Miniatura as Windows.Storage.Streams.IRandomAccessStreamReference;
        if (refe == null) return null;
        try
        {
            var st = await Esperar(refe.OpenReadAsync());
            // Con el DataReader de Windows (y no AsStreamForRead, que pide el Windows.winmd completo). Una portada pasa
            // de 2 MB solo si algo anda mal: esa no se lee.
            byte[] datos;
            using (st)
            {
                if (st.Size == 0 || st.Size > 2 * 1024 * 1024) return null;
                using (var lector = new Windows.Storage.Streams.DataReader(st.GetInputStreamAt(0)))
                {
                    uint n = await Esperar(lector.LoadAsync((uint)st.Size));
                    datos = new byte[n];
                    lector.ReadBytes(datos);
                }
            }
            if (datos.Length == 0) return null;
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.StreamSource = new MemoryStream(datos);
            bi.DecodePixelHeight = px;
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch (Exception ex) { Barra.Log("reproductor: sin portada (" + ex.Message + ")"); return null; }
    }

    // El nombre, el ícono y la ventana de la app que suena, a partir de lo que Windows dice de ella:
    // "Spotify.exe", "chrome", "msedge", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", o el número de Firefox.
    public static App AppDe(string id)
    {
        var r = new App { Nombre = "" };
        if (string.IsNullOrEmpty(id)) return r;
        string proceso;
        if (id.Contains("!"))
        {
            // App de la Tienda: lo de después del «!», o el nombre del paquete si eso solo dice «App».
            string despues = id.Substring(id.IndexOf('!') + 1), paquete = id.Substring(0, id.IndexOf('!'));
            if (paquete.Contains("_")) paquete = paquete.Substring(0, paquete.IndexOf('_'));
            if (paquete.Contains(".")) paquete = paquete.Substring(paquete.LastIndexOf('.') + 1);
            proceso = despues.Equals("App", StringComparison.OrdinalIgnoreCase) ? paquete : despues;
        }
        else if (id == "308046B0AF4A39CB" || id == "6F193CCC56814779") proceso = "firefox";
        else proceso = id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? id.Substring(0, id.Length - 4) : id;
        r.Nombre = proceso;
        try
        {
            // Su ventana abierta (las de la Tienda, por el .exe de su paquete; las demás, por el nombre del programa).
            string exe = id.Contains("!") ? Paquetes.ExeDe(id) : null;
            foreach (var kv in Ventanas.Abiertas())
            {
                bool es = exe != null ? kv.Key.Equals(exe, StringComparison.OrdinalIgnoreCase)
                    : Path.GetFileNameWithoutExtension(kv.Key).Equals(proceso, StringComparison.OrdinalIgnoreCase);
                if (!es || kv.Value.Count == 0) continue;
                exe = kv.Key;
                r.Ventana = kv.Value[0];
                break;
            }
            if (id.Contains("!"))
            {
                // App de la Tienda: el nombre y el ícono como en el menú Inicio («Reproductor multimedia»).
                string ruta = @"shell:AppsFolder\" + id;
                string n = NombreDeShell(ruta);
                if (!string.IsNullOrEmpty(n)) r.Nombre = n;
                var grande = global::Iconos.Extraer(ruta);
                if (grande != null) r.Icono = global::Iconos.Achicar(grande, 48);
            }
            else if (exe != null)
            {
                var a = BarraSuperior.NombreDeApp(exe, proceso);
                r.Nombre = a.Key; r.Icono = a.Value;
            }
        }
        catch { }
        if (r.Nombre.Length > 0 && char.IsLower(r.Nombre[0])) r.Nombre = char.ToUpper(r.Nombre[0]) + r.Nombre.Substring(1);
        return r;
    }

    // El nombre que Windows muestra de algo del shell (una app de la Tienda: shell:AppsFolder\...).
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(IntPtr bc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem padre);
        [PreserveSig] int GetDisplayName(uint sigdn, out IntPtr nombre);
        void GetAttributes(uint mascara, out uint atributos);
        void Compare(IShellItem otro, uint hint, out int orden);
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    static extern int SHCreateItemFromParsingName(string ruta, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

    static string NombreDeShell(string ruta)
    {
        IShellItem item = null;
        try
        {
            var iid = typeof(IShellItem).GUID;
            if (SHCreateItemFromParsingName(ruta, IntPtr.Zero, ref iid, out item) != 0 || item == null) return null;
            IntPtr p;
            if (item.GetDisplayName(0 /* SIGDN_NORMALDISPLAY */, out p) != 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        }
        catch { return null; }
        finally { if (item != null) Marshal.ReleaseComObject(item); }
    }

    static async void Hacer(Func<Windows.Media.Control.GlobalSystemMediaTransportControlsSession, Windows.Foundation.IAsyncOperation<bool>> que)
    {
        try { var s = await Sesion(); if (s != null) await Esperar(que(s)); } catch { }
    }

    public static void PausarOSeguir() { Hacer(s => s.TryTogglePlayPauseAsync()); }
    public static void Siguiente() { Hacer(s => s.TrySkipNextAsync()); }
    public static void Anterior() { Hacer(s => s.TrySkipPreviousAsync()); }
    public static void Aleatorio(bool si) { Hacer(s => s.TryChangeShuffleActiveAsync(si)); }
    public static void Repetir(int modo)
    {
        var m = modo == 1 ? Windows.Media.MediaPlaybackAutoRepeatMode.Track : modo == 2 ? Windows.Media.MediaPlaybackAutoRepeatMode.List : Windows.Media.MediaPlaybackAutoRepeatMode.None;
        Hacer(s => s.TryChangeAutoRepeatModeAsync(m));
    }
    public static void IrA(Pista p, TimeSpan donde) { long t = (p.Inicio + donde).Ticks; Hacer(s => s.TryChangePlaybackPositionAsync(t)); }
}
