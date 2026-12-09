// Lateral: los fondos de material (madera, agua, metal, tierra, lava y hielo), con su "mueble" alrededor
// (marco, tablones, barandales, pasto, brasas, carámbanos…), y los stickers que se asoman por la orilla.
// Las texturas y los stickers van dentro del .exe: compilar.ps1 los mete desde arte\ con /resource.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

static class Arte
{
    static readonly Dictionary<string, BitmapSource> hechas = new Dictionary<string, BitmapSource>();

    // Una imagen de las que van dentro del programa (por ejemplo "texturas.madera.jpg"); null si no está.
    public static BitmapSource Cargar(string nombre)
    {
        BitmapSource b;
        if (hechas.TryGetValue(nombre, out b)) return b;
        b = null;
        try
        {
            using (var s = typeof(Arte).Assembly.GetManifestResourceStream(nombre))
                if (s != null)
                {
                    var bi = new BitmapImage();
                    bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = s; bi.EndInit(); bi.Freeze();
                    b = bi;
                }
        }
        catch { b = null; }
        hechas[nombre] = b;
        return b;
    }
}

// ======================================================================= FONDOS DE MATERIAL
static class Materiales
{
    public static readonly string[] Todos = { "madera", "agua", "metal", "tierra", "lava", "hielo" };
    public static bool Es(string estilo) { return Array.IndexOf(Todos, estilo) >= 0; }

    class Mat
    {
        public string Base, Borde, Acento, Texto, Tenue, Tip, ColorFilo; public byte Lustre; public byte[] Filo; public double Grosor;
    }

    static readonly Dictionary<string, Mat> Mats = new Dictionary<string, Mat>
    {
        { "madera", new Mat { Base = "#5A3A20", Borde = "#2A180C", Acento = "#E2A764", Texto = "#FFF1E0", Tenue = "#D8B48C", Tip = "#F02A1A0F", ColorFilo = "#FFD9A8", Lustre = 22, Filo = new byte[] { 150, 50, 40, 110 }, Grosor = 1.6 } },
        { "agua",   new Mat { Base = "#145A9A", Borde = "#7FD4FF", Acento = "#5BC8FF", Texto = "#F0FAFF", Tenue = "#A9DDF5", Tip = "#F00A2E5C", ColorFilo = "#BDEBFF", Lustre = 46, Filo = new byte[] { 220, 70, 55, 160 }, Grosor = 1.6 } },
        { "metal",  new Mat { Base = "#8A9099", Borde = "#E6EAF0", Acento = "#D8DEE8", Texto = "#FFFFFF", Tenue = "#D2D7DF", Tip = "#F02A2E36", ColorFilo = "#FFFFFF", Lustre = 60, Filo = new byte[] { 240, 90, 70, 190 }, Grosor = 1.6 } },
        { "tierra", new Mat { Base = "#5B4330", Borde = "#24160C", Acento = "#C9A06C", Texto = "#FFF3E2", Tenue = "#CDB08A", Tip = "#F0231710", ColorFilo = "#E8C9A0", Lustre = 12, Filo = new byte[] { 110, 35, 28, 80 }, Grosor = 1.6 } },
        { "lava",   new Mat { Base = "#2A1612", Borde = "#FF7A1A", Acento = "#FF7A1A", Texto = "#FFF1E6", Tenue = "#F2B48A", Tip = "#F01E1212", ColorFilo = "#FFB347", Lustre = 10, Filo = new byte[] { 240, 110, 90, 200 }, Grosor = 1.8 } },
        { "hielo",  new Mat { Base = "#CFE8F5", Borde = "#F2FBFF", Acento = "#3FA9E6", Texto = "#0E2A3F", Tenue = "#3F6580", Tip = "#F2E9F6FC", ColorFilo = "#FFFFFF", Lustre = 80, Filo = new byte[] { 250, 110, 90, 200 }, Grosor = 1.6 } },
    };

    static Color C(string h) { return (Color)ColorConverter.ConvertFromString(h); }
    static Brush S(string h) { return S(C(h)); }
    static Brush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static Brush SA(string h, double a) { var c = C(h); return S(Color.FromArgb((byte)Math.Round(a * 255), c.R, c.G, c.B)); }

    static readonly Dictionary<string, Brush> texturas = new Dictionary<string, Brush>();

    // La textura repetida como mosaico (sin transparencia: estos fondos son sólidos). Sin la imagen, su color base.
    static Brush Textura(string estilo, Mat m)
    {
        Brush b;
        if (texturas.TryGetValue(estilo, out b)) return b;
        var img = Arte.Cargar("texturas." + estilo + ".jpg");
        if (img == null) b = S(m.Base);
        else
        {
            var ib = new ImageBrush(img) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 192, 192), Stretch = Stretch.Fill };
            ib.Freeze();
            b = ib;
        }
        texturas[estilo] = b;
        return b;
    }

    public static void Pintar(Paleta p, string estilo)
    {
        var m = Mats[estilo];
        var tx = C(m.Texto);
        p.Fondo = Textura(estilo, m);
        p.Base = C(m.Base);
        p.Borde = S(m.Borde);
        p.Separador = S(Color.FromArgb(110, tx.R, tx.G, tx.B));
        p.Acento = C(m.Acento);
        p.Resalte = S(Color.FromArgb(60, 255, 255, 255));
        p.Texto = S(tx); p.Tenue = S(m.Tenue); p.TipFondo = S(m.Tip);
        p.Lustre = m.Lustre; p.Filo = m.Filo; p.ColorFilo = C(m.ColorFilo); p.Grosor = m.Grosor;
    }

    // ---------------------------------------------------------------- el mueble
    // Se dibuja en un marco propio: u a lo largo de la barra (0..L) y v a lo ancho, de la orilla que da a la
    // pantalla (0) a la pegada al monitor (T). Va en la caja, no en "decor": decor se recorta y se voltea.
    // Lo que se repite (clavos, remaches, pasto…) se ancla al largo SIN estirar, así no se recorre cuando
    // la barra se alarga con el efecto muelle; y va junto en una sola figura por color, para que redibujar
    // cada cuadro del muelle cueste poco.
    static Canvas k;
    static double L, T, R, ancla;

    public static void Adornar(Canvas decor, double i, double cw, double ch, Config c)
    {
        var host = decor.Parent as Panel;
        if (host == null) return;
        for (int n = host.Children.Count - 1; n >= 0; n--)
        {
            var viejo = host.Children[n] as Canvas;
            if (viejo != null && "mueble".Equals(viejo.Tag)) host.Children.RemoveAt(n);
        }
        if (!Es(c.Estilo) || cw < 20 || ch < 40) return;
        L = ch; T = cw; R = c.Forma == "redondeada" ? Estilos.Radio(cw, ch) : c.Forma == "recta" ? 3 : 8;
        ancla = -decor.Margin.Top;
        k = new Canvas { IsHitTestVisible = false, Tag = "mueble" };
        double dy = decor.Margin.Top;
        bool izq = c.Lado == "izquierda" || c.Lado == "abajo";   // la orilla pegada al monitor queda a la izquierda
        k.RenderTransform = new MatrixTransform(izq ? new Matrix(0, 1, -1, 0, i + cw, i + dy) : new Matrix(0, 1, 1, 0, i, i + dy));
        host.Children.Insert(host.Children.IndexOf(decor) + 1, k);
        switch (c.Estilo)
        {
            case "madera": Madera(); break;
            case "metal": Metal(); break;
            case "agua": Agua(); break;
            case "tierra": Tierra(); break;
            case "lava": Lava(); break;
            case "hielo": Hielo(); break;
        }
        k = null;
    }

    // Un número entre 0 y 1 que siempre es el mismo para (n, sal): así cada cosa vuelve a su lugar al redibujar.
    static double H(int n, int sal)
    {
        unchecked
        {
            uint x = (uint)(n * 374761393 + sal * 668265263 + 1013904223);
            x = (x ^ (x >> 13)) * 1274126177u;
            x ^= x >> 16;
            return (x & 0xFFFFFF) / 16777216.0;
        }
    }

    // Recorre posiciones a lo largo, ancladas al largo sin estirar, entre "de" y "a" (en u).
    static IEnumerable<KeyValuePair<int, double>> Paso(double paso, double de, double a, int sal, double jitter)
    {
        int n0 = (int)Math.Floor((de - ancla) / paso) - 1, n1 = (int)Math.Ceiling((a - ancla) / paso) + 1;
        for (int n = n0; n <= n1; n++)
        {
            double u = ancla + n * paso + (jitter > 0 ? (H(n, sal) - 0.5) * jitter * paso : 0);
            if (u >= de && u <= a) yield return new KeyValuePair<int, double>(n, u);
        }
    }

    // Muchas figuras con el mismo relleno y borde, en una sola geometría.
    sealed class Capa
    {
        readonly StreamGeometry g = new StreamGeometry();
        readonly StreamGeometryContext c;
        bool vacia = true;
        public Capa() { c = g.Open(); }
        public StreamGeometryContext F { get { vacia = false; return c; } }
        public void Poner(Brush relleno, Brush linea = null, double grosor = 0, DoubleCollection rayas = null, PenLineCap punta = PenLineCap.Round)
        {
            c.Close();
            if (vacia) return;
            g.Freeze();
            var p = new Path { Data = g, Fill = relleno, Stroke = linea, StrokeThickness = grosor, StrokeStartLineCap = punta, StrokeEndLineCap = punta, StrokeLineJoin = PenLineJoin.Round };
            if (rayas != null) p.StrokeDashArray = rayas;
            k.Children.Add(p);
        }
        public void Circulo(double x, double y, double r) { Elipse(x, y, r, r); }
        public void Elipse(double x, double y, double rx, double ry)
        {
            F.BeginFigure(new Point(x - rx, y), true, true);
            c.ArcTo(new Point(x + rx, y), new Size(rx, ry), 0, false, SweepDirection.Clockwise, true, false);
            c.ArcTo(new Point(x - rx, y), new Size(rx, ry), 0, false, SweepDirection.Clockwise, true, false);
        }
        public void Linea(double x1, double y1, double x2, double y2) { F.BeginFigure(new Point(x1, y1), false, false); c.LineTo(new Point(x2, y2), true, false); }
        public void Poligono(params double[] xy)
        {
            F.BeginFigure(new Point(xy[0], xy[1]), true, true);
            for (int n = 2; n + 1 < xy.Length; n += 2) c.LineTo(new Point(xy[n], xy[n + 1]), true, true);
        }
        public void Rect(double x, double y, double w, double h) { Poligono(x, y, x + w, y, x + w, y + h, x, y + h); }
        public void Curva(double x1, double y1, double cx, double cy, double x2, double y2)
        {
            F.BeginFigure(new Point(x1, y1), false, false);
            c.QuadraticBezierTo(new Point(cx, cy), new Point(x2, y2), true, false);
        }
        // Una hoja, llama o carámbano: base de (u-w) a (u+w) en v0 y punta en (u+inc, v0+alto).
        public void Punta(double u, double v0, double w, double alto, double inc)
        {
            F.BeginFigure(new Point(u - w, v0), true, true);
            c.QuadraticBezierTo(new Point(u - w * 0.4 + inc * 0.3, v0 + alto * 0.6), new Point(u + inc, v0 + alto), true, false);
            c.QuadraticBezierTo(new Point(u + w * 0.5 + inc * 0.3, v0 + alto * 0.5), new Point(u + w, v0), true, false);
        }
    }

    static Brush Grad(string a, string b, double v1, double v2)
    {
        var g = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, v1), EndPoint = new Point(0, v2) };
        g.GradientStops.Add(new GradientStop(C(a), 0)); g.GradientStops.Add(new GradientStop(C(b), 1));
        g.Freeze();
        return g;
    }

    static void Rect(double x, double y, double w, double h, Brush relleno, Brush linea, double grosor, double r)
    {
        var e = new Rectangle { Width = Math.Max(0, w), Height = Math.Max(0, h), Fill = relleno, Stroke = linea, StrokeThickness = grosor, RadiusX = r, RadiusY = r };
        Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
        k.Children.Add(e);
    }

    // Marco a lo largo de la orilla, con un hilo de luz por dentro.
    static void Marco(string oscuro, double grueso, string luz, double aLuz)
    {
        Rect(grueso / 2, grueso / 2, L - grueso, T - grueso, null, S(oscuro), grueso, Math.Max(2, R - grueso / 2));
        Rect(grueso + 0.8, grueso + 0.8, L - 2 * grueso - 1.6, T - 2 * grueso - 1.6, null, SA(luz, aLuz), 1, Math.Max(2, R - grueso - 1));
    }

    static IEnumerable<double[]> Esquinas()
    {
        yield return new[] { 0.0, 0.0, 1, 1 }; yield return new[] { L, 0.0, -1, 1 };
        yield return new[] { 0.0, T, 1, -1 }; yield return new[] { L, T, -1, -1 };
    }

    // Escuadras de metal en las cuatro esquinas, siguiendo la curva de la barra.
    static void Esquineras(string metal, string oscuro, string remache, double lado, double ancho)
    {
        var placa = new Capa(); var clavo = new Capa(); var brillo = new Capa();
        double o = Math.Max(2.5, R * 0.3);
        foreach (var q in Esquinas())
        {
            double x = q[0], y = q[1], sx = q[2], sy = q[3];
            placa.Poligono(x + sx * o, y + sy * o, x + sx * (o + lado), y + sy * o, x + sx * (o + lado), y + sy * (o + ancho),
                x + sx * (o + ancho), y + sy * (o + ancho), x + sx * (o + ancho), y + sy * (o + lado), x + sx * o, y + sy * (o + lado));
            foreach (var p in new[] { new Point(ancho / 2, ancho / 2), new Point(lado - 3.5, ancho / 2), new Point(ancho / 2, lado - 3.5) })
            {
                clavo.Circulo(x + sx * (o + p.X), y + sy * (o + p.Y), 1.5);
                brillo.Circulo(x + sx * (o + p.X) - 0.4, y + sy * (o + p.Y) - 0.4, 0.6);
            }
        }
        placa.Poner(S(metal), S(oscuro), 1);
        clavo.Poner(S(oscuro)); brillo.Poner(S(remache));
    }

    // Barandales del lado de la pantalla (v negativo): un tramo en cada punta, con postes y cuerda colgando.
    static void Barandales(double alto, int postes, double tramo, Action<Capa, double> poste, Action<Capa, double, double> cuerda,
        Action<Capa> ponerCuerda, Action<Capa> ponerPostes, Action<Capa, double> remate, Action<Capa> ponerRemates)
    {
        double ini = R + 10;
        tramo = Math.Min(tramo, (L - 2 * ini) / 2 - 12);
        if (tramo < 20) return;
        var cu = new Capa(); var po = new Capa(); var re = new Capa();
        foreach (var lado in new[] { 0, 1 })
        {
            var us = new List<double>();
            for (int n = 0; n < postes; n++) { double u = ini + n * tramo / (postes - 1); us.Add(lado == 0 ? u : L - u); }
            for (int n = 0; n + 1 < us.Count; n++) cuerda(cu, us[n], us[n + 1]);
            foreach (var u in us) { poste(po, u); remate(re, u); }
        }
        ponerCuerda(cu); ponerPostes(po); ponerRemates(re);
    }

    static void Colgante(Capa c, double u1, double u2, double v, double caida) { c.Curva(u1, v, (u1 + u2) / 2, v + caida, u2, v); }

    // ---------------------------------------------------------------- madera: cubierta de barco
    static void Madera()
    {
        int filas = 3; double alto = T / filas;
        var ranura = new Capa(); var luz = new Capa();
        for (int f = 1; f < filas; f++) { ranura.Linea(8, f * alto, L - 8, f * alto); luz.Linea(8, f * alto + 1.2, L - 8, f * alto + 1.2); }
        var junta = new Capa(); var clavo = new Capa();
        for (int f = 0; f < filas; f++)
            foreach (var kv in Paso(96, 20, L - 20, f + 1, 0))
            {
                double u = kv.Value + (f % 2) * 48;
                if (u > L - 20) continue;
                junta.Linea(u, f * alto + 2, u, (f + 1) * alto - 2);
                foreach (var du in new[] { -4.0, 4.0 }) foreach (var dv in new[] { 0.3, 0.7 }) clavo.Circulo(u + du, f * alto + alto * dv, 1.1);
            }
        ranura.Poner(null, SA("#1E1007", 0.7), 1.4); luz.Poner(null, SA("#E8B27A", 0.18), 1);
        junta.Poner(null, SA("#1E1007", 0.6), 1.2); clavo.Poner(S("#2A221C"));
        Marco("#3A1F0D", 5, "#D79A5A", 0.45);
        Esquineras("#5C626C", "#1F2227", "#C9CED6", 19, 6.5);
        // El cierre de metal al centro, del lado del monitor.
        Rect(L / 2 - 8, T - 9, 16, 9, Grad("#5C626C", "#2B2E34", T - 9, T), S("#1F2227"), 1, 1.5);
        double a = 14;
        Barandales(a, 5, 150,
            (c, u) => { c.Rect(u - 2.6, -a, 5.2, a + 3); },
            (c, u1, u2) => Colgante(c, u1, u2, -a + 2, 6),
            c => c.Poner(null, S("#D6B27A"), 2.2, new DoubleCollection { 1.6, 0.7 }),
            c => c.Poner(Grad("#8A5A2E", "#4A2810", -a, 0), S("#2A170A"), 0.8),
            (c, u) => c.Circulo(u, -a, 3.2),
            c => c.Poner(S("#C99A50"), S("#6A4A1E"), 0.6));
    }

    // ---------------------------------------------------------------- metal: placa remachada
    static void Metal()
    {
        var costura = new Capa(); var luz = new Capa();
        foreach (var kv in Paso(120, 60, L - 60, 7, 0)) { costura.Linea(kv.Value, 6, kv.Value, T - 6); luz.Linea(kv.Value + 1.3, 6, kv.Value + 1.3, T - 6); }
        costura.Poner(null, SA("#2E333B", 0.8), 1.3); luz.Poner(null, SA("#FFFFFF", 0.35), 1);
        Marco("#3F454E", 5, "#FFFFFF", 0.55);
        var remache = new Capa(); var brillo = new Capa();
        foreach (var kv in Paso(15, R + 6, L - R - 6, 8, 0))
            foreach (var v in new[] { 7.5, T - 7.5 }) { remache.Circulo(kv.Value, v, 1.5); brillo.Circulo(kv.Value - 0.4, v - 0.4, 0.6); }
        remache.Poner(S("#59606B")); brillo.Poner(S("#F4F6F9"));
        var tornillo = new Capa(); var ranura = new Capa();
        foreach (var q in Esquinas())
        {
            double x = q[0] + q[2] * Math.Max(9, R * 0.45), y = q[1] + q[3] * 9;
            tornillo.Circulo(x, y, 4); ranura.Linea(x - 2.2, y, x + 2.2, y);
        }
        tornillo.Poner(S("#C9CFD8"), S("#2E333B"), 0.8); ranura.Poner(null, S("#3A3F47"), 1);
        double a = 14;
        Barandales(a, 5, 150,
            (c, u) => c.Rect(u - 2.4, -a, 4.8, a + 3),
            (c, u1, u2) => Colgante(c, u1, u2, -a + 2, 5),
            c => c.Poner(null, S("#5B626D"), 2.6, new DoubleCollection { 1.1, 0.9 }),
            c => c.Poner(Grad("#D8DEE6", "#6D7480", -a, 0), S("#3A3F47"), 0.8),
            (c, u) => c.Circulo(u, -a, 3),
            c => c.Poner(S("#EEF1F5"), S("#7A828E"), 0.6));
    }

    // ---------------------------------------------------------------- agua: espuma, burbujas, perlas y boyas
    static void Agua()
    {
        var espuma = new Capa();
        espuma.F.BeginFigure(new Point(R, 3.5), false, false);
        for (double u = R; u <= L - R; u += 3)
        {
            double a = u - ancla;
            espuma.F.LineTo(new Point(u, 3.5 + 1.8 * Math.Sin(a / 7.0) + 0.8 * Math.Sin(a / 2.7)), true, false);
        }
        espuma.Poner(null, SA("#EAF9FF", 0.85), 2.6);
        var burbuja = new Capa();
        foreach (var kv in Paso(24, 14, L - 14, 3, 0.9))
        {
            double v = 8 + H(kv.Key, 4) * (T - 16), r = 0.9 + H(kv.Key, 5) * 2.2;
            burbuja.Circulo(kv.Value, v, r);
        }
        burbuja.Poner(SA("#DFF6FF", 0.12), SA("#DFF6FF", 0.65), 0.7);
        Marco("#06325E", 4.5, "#BFEFFF", 0.6);
        var perla = new Capa();
        foreach (var q in Esquinas()) perla.Circulo(q[0] + q[2] * Math.Max(8, R * 0.4), q[1] + q[3] * 8, 3.6);
        perla.Poner(S("#F2F7FB"), SA("#06325E", 0.8), 0.8);
        double al = 14;
        var franja = new Capa();
        Barandales(al, 4, 130,
            (c, u) => c.Rect(u - 1.6, -al + 3, 3.2, al),
            (c, u1, u2) => Colgante(c, u1, u2, -al + 2, 6),
            c => c.Poner(null, S("#E8D3A8"), 2, new DoubleCollection { 1.6, 0.7 }),
            c => c.Poner(S("#E8D3A8"), S("#6A5432"), 0.6),
            (c, u) => { c.Circulo(u, -al + 2, 4.2); franja.Rect(u - 4.2, -al + 0.8, 8.4, 2.4); },
            c => { c.Poner(S("#FAFBFC"), S("#7A2020"), 0.8); franja.Poner(S("#E0393E")); });
    }

    // ---------------------------------------------------------------- tierra: pasto, piedras y raíces
    static void Tierra()
    {
        var piedra = new Capa();
        foreach (var kv in Paso(46, 16, L - 16, 11, 0.9))
        {
            double v = T * 0.45 + H(kv.Key, 12) * T * 0.4, r = 1.5 + H(kv.Key, 13) * 2.5;
            piedra.Elipse(kv.Value, v, r * 1.2, r * 0.85);
        }
        piedra.Poner(S("#7A6A58"), SA("#2A1E14", 0.7), 0.7);
        Marco("#2B1A0E", 5, "#C9A06C", 0.35);
        string[] verdes = { "#2F7A2C", "#4FA543", "#3E8E3A", "#6CC255" };
        var pasto = new Capa[verdes.Length];
        for (int n = 0; n < pasto.Length; n++) pasto[n] = new Capa();
        var flor1 = new Capa(); var flor2 = new Capa();
        foreach (var kv in Paso(2.4, R - 2, L - R + 2, 21, 0.6))
        {
            double h = 4 + H(kv.Key, 22) * 8, inc = (H(kv.Key, 23) - 0.5) * 5;
            pasto[(int)(H(kv.Key, 24) * verdes.Length) % verdes.Length].Punta(kv.Value, 3, 1.3, -h, inc);
            double fl = H(kv.Key, 25);
            if (fl < 0.025) flor1.Circulo(kv.Value + inc, 3 - h, 1.9);
            else if (fl < 0.05) flor2.Circulo(kv.Value + inc, 3 - h, 1.9);
        }
        for (int n = 0; n < pasto.Length; n++) pasto[n].Poner(S(verdes[n]));
        flor1.Poner(S("#FFD54A"), S("#5A3A10"), 0.4); flor2.Poner(S("#FF7BA8"), S("#5A3A10"), 0.4);
        var roca = new Capa();
        foreach (var x in new[] { 7.0, L - 7 })
        {
            double y = T - 7;
            roca.Poligono(x - 6, y + 3, x - 4, y - 4, x + 3, y - 6, x + 6, y + 1, x + 1, y + 5);
        }
        roca.Poner(S("#857867"), S("#2A221C"), 0.8);
        // Raíces del lado del monitor (cortitas: ahí solo hay unos pixeles hasta la orilla de la pantalla).
        var raiz = new Capa();
        foreach (var kv in Paso(70, 40, L - 40, 31, 0.8))
        {
            double h = 3 + H(kv.Key, 32) * 5;
            raiz.Curva(kv.Value, T - 1, kv.Value + 1.5, T + h * 0.5, kv.Value - 1, T + h);
        }
        raiz.Poner(null, S("#5A3A1E"), 1.4);
    }

    // ---------------------------------------------------------------- lava: obsidiana, brasas y gotas
    static void Lava()
    {
        Marco("#120A0A", 5.5, "#FF8A2A", 0.9);
        Rect(7, 7, L - 14, T - 14, null, SA("#FF5A00", 0.25), 3, Math.Max(2, R - 7));
        var llama = new Capa(); var chispa = new Capa();
        foreach (var kv in Paso(18, R, L - R, 41, 0.8))
        {
            double h = 5 + H(kv.Key, 42) * 9, w = 2.5 + H(kv.Key, 43) * 2.5;
            llama.Punta(kv.Value, 2, w, -h, 0);
            if (H(kv.Key, 44) < 0.35) chispa.Circulo(kv.Value + (H(kv.Key, 45) - 0.5) * 8, 2 - h - 3 - H(kv.Key, 46) * 4, 0.9 + H(kv.Key, 47) * 0.8);
        }
        llama.Poner(Grad("#FFE07A", "#FF4A00", -14, 2)); chispa.Poner(S("#FFB347"));
        var gota = new Capa();
        foreach (var kv in Paso(80, 30, L - 30, 51, 0.8))
        {
            double h = 3 + H(kv.Key, 52) * 5;
            gota.Punta(kv.Value, T - 1, 2.6, h, 0);
        }
        gota.Poner(Grad("#FF6A1A", "#FFD27A", T, T + 8));
        var pico = new Capa();
        foreach (var q in Esquinas())
        {
            double x = q[0], y = q[1], sx = q[2], sy = q[3];
            pico.Poligono(x + sx * 3, y + sy * 12, x - sx * 4, y - sy * 4, x + sx * 12, y + sy * 3);
        }
        pico.Poner(S("#2A1A1A"), S("#FF6A1A"), 0.7);
    }

    // ---------------------------------------------------------------- hielo: nieve, carámbanos y copos
    static void Hielo()
    {
        Marco("#FFFFFF", 3, "#7FC8EE", 0.8);
        var nieve = new Capa();
        double de = R - 4, a = L - R + 4;
        var puntos = new List<KeyValuePair<int, double>>(Paso(9, de, a, 61, 0));
        if (puntos.Count > 1)
        {
            nieve.F.BeginFigure(new Point(puntos[0].Value, 8), true, true);
            nieve.F.LineTo(new Point(puntos[0].Value, 5), true, false);
            for (int n = 1; n < puntos.Count; n++)
            {
                double ry = 2.5 + H(puntos[n].Key, 62) * 2.5;
                nieve.F.ArcTo(new Point(puntos[n].Value, 5), new Size(4.5, ry), 0, false, SweepDirection.Clockwise, true, false);
            }
            nieve.F.LineTo(new Point(puntos[puntos.Count - 1].Value, 8), true, false);
        }
        nieve.Poner(Grad("#FFFFFF", "#E2F3FC", 0, 8), SA("#A9D6EE", 0.9), 0.8);
        // Carámbanos del lado del monitor (cortos: ahí solo hay unos pixeles).
        var hielo = new Capa();
        foreach (var kv in Paso(11, R, L - R, 71, 0.7))
        {
            double h = 3 + H(kv.Key, 72) * 6, w = 1.6 + H(kv.Key, 73) * 1.6;
            hielo.Poligono(kv.Value - w, T - 1.5, kv.Value, T + h, kv.Value + w, T - 1.5);
        }
        hielo.Poner(Grad("#FFFFFF", "#9FD8F5", T, T + 9), SA("#7FC8EE", 0.8), 0.5);
        var copo = new Capa();
        foreach (var x in new[] { Math.Max(9, R * 0.45), L - Math.Max(9, R * 0.45) })
            for (int n = 0; n < 3; n++)
            {
                double ang = n * Math.PI / 3, dx = Math.Cos(ang) * 5, dy = Math.Sin(ang) * 5;
                copo.Linea(x - dx, T - 9 - dy, x + dx, T - 9 + dy);
            }
        copo.Poner(null, S("#FFFFFF"), 1.2);
    }
}

// ======================================================================= STICKERS
// Una criatura que se asoma por la orilla de la barra, con las manos apoyadas. En dos versiones:
// ilustrada y pixel art. El arte es original y del autor de Lateral (CC BY 4.0).
static class Stickers
{
    public static readonly string[] Nombres = { "solarion", "marenova", "gaialith", "zenitron", "aurodrake", "abisaurio", "arboreo", "tempestad" };
    public static readonly string[] Versiones = { "ilustrado", "pixel" };

    public static string Texto(string n) { return n == "arboreo" ? T.X("Arbóreo", "Arboreo") : char.ToUpperInvariant(n[0]) + n.Substring(1); }

    static readonly Dictionary<string, BitmapSource> hechas = new Dictionary<string, BitmapSource>();

    // La imagen recortada a lo que se ve. El pixel art se agranda x4 sin suavizar: así al achicarlo para
    // la pantalla los pixeles quedan nítidos y parejos.
    public static BitmapSource Imagen(string nombre, string version)
    {
        if (Array.IndexOf(Nombres, nombre) < 0) return null;
        if (version != "pixel") version = "ilustrado";
        string clave = version + "." + nombre;
        BitmapSource b;
        if (hechas.TryGetValue(clave, out b)) return b;
        b = null;
        var img = Arte.Cargar("stickers." + clave + ".png");
        if (img != null)
        {
            try { b = Preparar(img, version == "pixel" ? 4 : 1); } catch { b = null; }
        }
        hechas[clave] = b;
        return b;
    }

    static BitmapSource Preparar(BitmapSource img, int x)
    {
        var f = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight;
        var px = new byte[w * h * 4];
        f.CopyPixels(px, w * 4, 0);
        int x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
            for (int c = 0; c < w; c++)
                if (px[(y * w + c) * 4 + 3] > 8) { if (c < x0) x0 = c; if (c > x1) x1 = c; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        if (x1 < 0) return null;
        int cw = x1 - x0 + 1, ch = y1 - y0 + 1;
        var sal = new byte[cw * x * ch * x * 4];
        for (int y = 0; y < ch * x; y++)
            for (int c = 0; c < cw * x; c++)
            {
                int o = ((y / x + y0) * w + (c / x + x0)) * 4, d = (y * cw * x + c) * 4;
                sal[d] = px[o]; sal[d + 1] = px[o + 1]; sal[d + 2] = px[o + 2]; sal[d + 3] = px[o + 3];
            }
        var b = BitmapSource.Create(cw * x, ch * x, 96, 96, PixelFormats.Bgra32, null, sal, cw * x * 4);
        b.Freeze();
        return b;
    }

    // En las barras de arriba no hay orilla donde asomarse: ahí no sale.
    public static bool Activo(Config c) { return c.Sticker != "" && c.Lado != "arriba" && Imagen(c.Sticker, c.StickerVersion) != null; }

    // Alto en pantalla: un poco más que el grueso de la barra.
    static double Alto(Config c) { return Math.Round(c.Tamano * 1.55); }
    static double Monta(double alto) { return Math.Round(alto * 0.07); }

    // El espacio que necesita fuera de la barra (la ventana crece eso hacia la pantalla).
    public static double Espacio(Config c) { double a = Alto(c); return a - Monta(a) + 4; }

    // El sticker ya colocado, en el espacio de la caja (que se arma vertical: las barras de arriba y abajo se giran).
    // Abajo: en la punta izquierda, asomado por la orilla de arriba. Vertical: en la punta de arriba, mirando
    // hacia la pantalla. Cuando la barra se alarga con el efecto muelle, Barra lo recorre junto con la orilla.
    public static FrameworkElement Hacer(Config c, double cajaW, double cajaH, double hueco)
    {
        var img = Activo(c) ? Imagen(c.Sticker, c.StickerVersion) : null;
        if (img == null) return null;
        double h = Alto(c), w = Math.Round(h * img.PixelWidth / img.PixelHeight), m = Monta(h);
        var im = new Image { Source = img, Width = w, Height = h, Stretch = Stretch.Fill, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
        bool hor = c.Lado == "abajo";
        // En pantalla: x a lo largo desde la punta izquierda (o a lo ancho), y desde la orilla de arriba hacia abajo.
        double x = hor ? hueco + 6 : c.Lado == "derecha" ? cajaW - hueco - w : hueco, y = hueco - h + m;
        var g = new TransformGroup();
        if (c.Lado == "derecha") g.Children.Add(new ScaleTransform(-1, 1, w / 2, h / 2));
        g.Children.Add(new TranslateTransform(x, y));
        if (hor) g.Children.Add(new MatrixTransform(new Matrix(0, 1, -1, 0, cajaW, 0)));
        im.RenderTransform = g;
        var capa = new Canvas { IsHitTestVisible = false };
        capa.Children.Add(im);
        return capa;
    }
}
