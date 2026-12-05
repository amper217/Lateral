// Vidrio de verdad para los estilos Cristal: una ventana sin contenido propio detrás de cada barra, del mismo tamaño
// que la barra, en la que el compositor de Windows pinta lo que hay detrás ya difuminado (HostBackdropBrush) recortado
// con la forma de la barra. La barra dibuja encima el tinte, el brillo y el filo. Se mueve con la barra al abrirse,
// al esconderse y al estirarse con el efecto muelle; escondida o en pantalla completa se oculta.
// Necesita Windows 11: en Windows 10 (o con la transparencia apagada) los cristales se dibujan sólidos.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Comp = Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

partial class Barra
{
    HwndSource vidrio;
    DesktopWindowTarget vidrioDestino;
    Comp.ContainerVisual vidrioCaja;
    Comp.SpriteVisual vidrioFondo;
    Comp.CompositionRoundedRectangleGeometry vidrioRedonda;   // recortes: se crean una vez y luego sólo se ajustan
    Comp.CompositionRectangleGeometry vidrioGiro;
    Comp.CompositionGeometricClip clipRedondo, clipGirado;
    string vidrioClave;   // forma y medidas del último recorte: si no cambian, no se rehace
    bool siguiendo;       // la barra se está deslizando: el vidrio la sigue cuadro a cuadro

    static Comp.Compositor compositor;
    static IntPtr colaDeDespacho;
    static bool vidrioRoto;   // el compositor falló una vez: no se vuelve a intentar

    // El fondo difuminado del compositor existe desde Windows 11.
    public static bool VidrioPosible
    {
        get { return !vidrioRoto && CompilacionDeWindows() >= 22000; }
    }

    // Environment.OSVersion miente sin manifiesto (dice Windows 8): el número real está en el registro.
    static int compilacion = -1;
    public static int CompilacionDeWindows()
    {
        if (compilacion >= 0) return compilacion;
        compilacion = 0;
        try
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                int n;
                if (k != null && int.TryParse(Convert.ToString(k.GetValue("CurrentBuildNumber")), out n)) compilacion = n;
            }
        }
        catch { }
        return compilacion;
    }

    // Windows con "Efectos de transparencia" apagados no difumina: ahí los cristales se dibujan sólidos.
    public static bool TransparenciaDeWindows()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                object v = k != null ? k.GetValue("EnableTransparency") : null;
                return !(v is int) || (int)v != 0;
            }
        }
        catch { return true; }
    }

    public static Comp.Compositor ElCompositor()
    {
        if (compositor != null) return compositor;
        // El compositor pide una cola de despacho en el hilo de la interfaz.
        if (colaDeDespacho == IntPtr.Zero)
        {
            var op = new Win.DISPATCHERQUEUEOPTIONS { dwSize = Marshal.SizeOf(typeof(Win.DISPATCHERQUEUEOPTIONS)), threadType = 2 /* el actual */, apartmentType = 2 /* STA */ };
            Marshal.ThrowExceptionForHR(Win.CreateDispatcherQueueController(op, out colaDeDespacho));
        }
        compositor = new Comp.Compositor();
        return compositor;
    }

    bool CrearVidrio()
    {
        if (vidrio != null) return true;
        if (hwnd == IntPtr.Zero || !VidrioPosible) return false;
        try
        {
            var prm = new HwndSourceParameters("LateralVidrio")
            {
                WindowStyle = unchecked((int)0x80000000),   // WS_POPUP, sin marco
                // NOREDIRECTIONBITMAP | NOACTIVATE | TOOLWINDOW | LAYERED | TRANSPARENT | TOPMOST: sólo el compositor la pinta y el mouse la atraviesa.
                ExtendedWindowStyle = 0x00200000 | 0x08000000 | 0x00000080 | 0x00080000 | 0x00000020 | 0x00000008,
                PositionX = -10000, PositionY = 0, Width = 1, Height = 1, UsesPerPixelOpacity = false
            };
            vidrio = new HwndSource(prm);
            vidrio.AddHook(MensajesVidrio);
            int si = 1;
            Win.DwmSetWindowAttribute(vidrio.Handle, 17 /* DWMWA_USE_HOSTBACKDROPBRUSH */, ref si, 4);   // sin esto el fondo sale negro

            var c = ElCompositor();
            IntPtr p;
            Marshal.ThrowExceptionForHR(((Win.ICompositorDesktopInterop)(object)c).CreateDesktopWindowTarget(vidrio.Handle, false, out p));
            try { vidrioDestino = (DesktopWindowTarget)Marshal.GetObjectForIUnknown(p); }
            finally { Marshal.Release(p); }
            vidrioCaja = c.CreateContainerVisual();
            vidrioCaja.Clip = c.CreateInsetClip();
            vidrioFondo = c.CreateSpriteVisual();
            vidrioFondo.Brush = c.CreateHostBackdropBrush();
            vidrioCaja.Children.InsertAtTop(vidrioFondo);
            vidrioDestino.Root = vidrioCaja;
            vidrioClave = null;
            return true;
        }
        catch (Exception ex)
        {
            Log("el vidrio no se pudo crear: " + ex.Message);
            vidrioRoto = true;
            QuitarVidrio();
            return false;
        }
    }

    IntPtr MensajesVidrio(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool manejado)
    {
        if (msg == 0x0084 /* WM_NCHITTEST */) { manejado = true; return new IntPtr(-1); }   // HTTRANSPARENT: el mouse es de la barra
        if (msg == 0x0021 /* WM_MOUSEACTIVATE */) { manejado = true; return new IntPtr(3); } // MA_NOACTIVATE
        return IntPtr.Zero;
    }

    void QuitarVidrio()
    {
        try { if (vidrioDestino != null) vidrioDestino.Root = null; } catch { }
        vidrioDestino = null; vidrioCaja = null; vidrioFondo = null; vidrioClave = null;
        vidrioRedonda = null; vidrioGiro = null; clipRedondo = null; clipGirado = null;
        if (vidrio == null) return;
        try { vidrio.Dispose(); } catch { }
        vidrio = null;
    }

    void OcultarVidrio()
    {
        if (vidrio != null) Win.ShowWindow(vidrio.Handle, 0 /* SW_HIDE */);
    }

    // ¿Está a la vista el vidrio? (para las pruebas)
    public bool VidrioVisible { get { return vidrio != null && Win.IsWindowVisible(vidrio.Handle); } }

    // Pone el vidrio justo debajo de la barra, del tamaño de su ventana y recortado con la forma del fondo.
    public void ActualizarVidrio()
    {
        if (vista || hwnd == IntPtr.Zero || decor == null) return;
        bool quiere = Pal != null && Pal.Vidrio && !franja && !pantallaCompleta && IsVisible;
        if (!quiere) { OcultarVidrio(); return; }
        bool hay;
        try { hay = CrearVidrio(); }
        catch (Exception ex) { Log("el vidrio no se pudo crear: " + ex.GetType().Name + " " + ex.Message); vidrioRoto = true; hay = false; }   // p. ej. Windows sin compositor
        if (!hay) return;
        Win.RECT ve;
        if (!Win.GetWindowRect(hwnd, out ve)) return;
        double i = Hueco, cw = cajaW - 2 * i, ch = cajaH + estiradoArriba + estiradoAbajo - 2 * i;
        if (cw < 4 || ch < 4) { OcultarVidrio(); return; }
        GeneralTransform t;
        try { t = decor.TransformToAncestor(raiz); } catch { return; }
        // Las esquinas de la forma en píxeles de la ventana (ya giradas y en espejo según el lado).
        var forma = Estilos.Forma(Cfg.Forma, i, i, cw, ch);
        var puntos = new List<Point>();
        foreach (var fig in forma.GetFlattenedPathGeometry(0.25, ToleranceType.Absolute).Figures)
        {
            puntos.Add(fig.StartPoint);
            foreach (var seg in fig.Segments)
            {
                var pl = seg as PolyLineSegment;
                var ln = seg as LineSegment;
                if (pl != null) puntos.AddRange(pl.Points);
                else if (ln != null) puntos.Add(ln.Point);
            }
            break;   // la forma es una sola figura
        }
        if (puntos.Count < 3) { OcultarVidrio(); return; }
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        for (int k = 0; k < puntos.Count; k++)
        {
            var s = t.Transform(puntos[k]);
            s = new Point(s.X * escala, s.Y * escala);
            puntos[k] = s;
            x0 = Math.Min(x0, s.X); y0 = Math.Min(y0, s.Y); x1 = Math.Max(x1, s.X); y1 = Math.Max(y1, s.Y);
        }
        x0 = Math.Round(x0); y0 = Math.Round(y0); x1 = Math.Round(x1); y1 = Math.Round(y1);
        string clave = string.Join(",", Cfg.Forma, x0, y0, x1, y1, escala);
        if (clave != vidrioClave)
        {
            vidrioClave = clave;
            Recortar(puntos, x0, y0, x1 - x0, y1 - y0);
        }
        // Mismo lugar y tamaño que la barra (así nunca se sale de ella) y justo debajo de ella.
        Win.SetWindowPos(vidrio.Handle, hwnd, ve.L, ve.T, ve.R - ve.L, ve.B - ve.T, 0x0010 | 0x0040 /* NOACTIVATE | SHOWWINDOW */);
    }

    // El recorte: la caja (rectángulo) lleva la forma recta; dentro, el fondo difuminado se recorta con las esquinas
    // redondeadas o con un rectángulo girado 45° que hace los cortes en diagonal.
    void Recortar(List<Point> puntos, double x0, double y0, double w, double h)
    {
        var c = compositor;
        vidrioCaja.Offset = new Vector3((float)x0, (float)y0, 0);
        vidrioCaja.Size = new Vector2((float)w, (float)h);
        vidrioFondo.Size = new Vector2((float)w, (float)h);
        if (Cfg.Forma == "redondeada")
        {
            if (vidrioRedonda == null)
            {
                vidrioRedonda = c.CreateRoundedRectangleGeometry();
                clipRedondo = c.CreateGeometricClip(vidrioRedonda);
            }
            vidrioRedonda.Size = new Vector2((float)w, (float)h);
            float r = (float)(Estilos.Radio(w / escala, h / escala) * escala);   // el mismo radio que dibuja la barra
            vidrioRedonda.CornerRadius = new Vector2(r, r);
            vidrioFondo.Clip = clipRedondo;
            return;
        }
        // Una forma con cortes a 45° es la parte común de un rectángulo normal y uno girado 45°:
        // en u = (x+y)/√2 y v = (x−y)/√2 los cortes son los bordes de un rectángulo.
        double s0 = double.MaxValue, s1 = double.MinValue, d0 = double.MaxValue, d1 = double.MinValue;
        foreach (var q in puntos)
        {
            double x = q.X - x0, y = q.Y - y0;
            s0 = Math.Min(s0, x + y); s1 = Math.Max(s1, x + y);
            d0 = Math.Min(d0, x - y); d1 = Math.Max(d1, x - y);
        }
        float k = (float)(1 / Math.Sqrt(2));
        if (vidrioGiro == null)
        {
            vidrioGiro = c.CreateRectangleGeometry();
            clipGirado = c.CreateGeometricClip(vidrioGiro);
            clipGirado.TransformMatrix = new Matrix3x2(k, k, k, -k, 0, 0);   // de (u, v) a (x, y)
        }
        vidrioGiro.Offset = new Vector2((float)s0 * k, (float)d0 * k);
        vidrioGiro.Size = new Vector2((float)(s1 - s0) * k, (float)(d1 - d0) * k);
        vidrioFondo.Clip = clipGirado;
    }

    // Mientras la barra se desliza, el vidrio la sigue en cada cuadro.
    void SeguirVidrio(bool si)
    {
        if (si == siguiendo) return;
        siguiendo = si;
        if (si) CompositionTarget.Rendering += AlDibujarVidrio;
        else CompositionTarget.Rendering -= AlDibujarVidrio;
    }

    void AlDibujarVidrio(object s, EventArgs e) { ActualizarVidrio(); }
}

// Vidrio suelto para ventanas que no son la barra (el panel de una carpeta): un rectángulo redondeado difuminado
// justo debajo de otra ventana. Usa el mismo compositor que el vidrio de la barra.
class VidrioSuelto
{
    HwndSource ventana;
    DesktopWindowTarget destino;
    Comp.SpriteVisual fondo;
    Comp.CompositionRoundedRectangleGeometry forma;

    public bool Crear()
    {
        if (ventana != null) return true;
        if (!Barra.VidrioPosible || !Barra.TransparenciaDeWindows()) return false;
        try
        {
            ventana = new HwndSource(new HwndSourceParameters("LateralVidrio")
            {
                WindowStyle = unchecked((int)0x80000000),
                ExtendedWindowStyle = 0x00200000 | 0x08000000 | 0x00000080 | 0x00080000 | 0x00000020 | 0x00000008,
                PositionX = -10000, PositionY = 0, Width = 1, Height = 1, UsesPerPixelOpacity = false
            });
            int si = 1;
            Win.DwmSetWindowAttribute(ventana.Handle, 17, ref si, 4);
            var c = Barra.ElCompositor();
            IntPtr p;
            Marshal.ThrowExceptionForHR(((Win.ICompositorDesktopInterop)(object)c).CreateDesktopWindowTarget(ventana.Handle, false, out p));
            try { destino = (DesktopWindowTarget)Marshal.GetObjectForIUnknown(p); }
            finally { Marshal.Release(p); }
            fondo = c.CreateSpriteVisual();
            fondo.Brush = c.CreateHostBackdropBrush();
            forma = c.CreateRoundedRectangleGeometry();
            fondo.Clip = c.CreateGeometricClip(forma);
            destino.Root = fondo;
            return true;
        }
        catch (Exception ex) { Barra.Log("el vidrio del panel no se pudo crear: " + ex.Message); Quitar(); return false; }
    }

    // Debajo de "encima", en el rectángulo de pantalla (píxeles) con esquinas de "radio" píxeles.
    public void Poner(IntPtr encima, int x, int y, int w, int h, double radio)
    {
        if (ventana == null || w < 2 || h < 2) return;
        fondo.Size = new Vector2(w, h);
        forma.Size = new Vector2(w, h);
        forma.CornerRadius = new Vector2((float)radio, (float)radio);
        Win.SetWindowPos(ventana.Handle, encima, x, y, w, h, 0x0010 | 0x0040);
    }

    public bool Visible { get { return ventana != null && Win.IsWindowVisible(ventana.Handle); } }

    public void Quitar()
    {
        try { if (destino != null) destino.Root = null; } catch { }
        destino = null; fondo = null; forma = null;
        if (ventana != null) { try { ventana.Dispose(); } catch { } ventana = null; }
    }
}

static partial class Win
{
    [StructLayout(LayoutKind.Sequential)] public struct DISPATCHERQUEUEOPTIONS { public int dwSize, threadType, apartmentType; }
    [DllImport("CoreMessaging.dll")] public static extern int CreateDispatcherQueueController(DISPATCHERQUEUEOPTIONS op, out IntPtr controlador);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int atributo, ref int valor, int tam);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int modo);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICompositorDesktopInterop
    {
        [PreserveSig] int CreateDesktopWindowTarget(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool encima, out IntPtr destino);
    }
}
