// Datos de Lateral: las apps (lateral.txt) y los ajustes (ajustes.txt), junto al .exe.
// Se guardan sin riesgo de perderlos: primero en un archivo temporal, luego se cambia por el bueno y el anterior
// queda como .bak. Cada archivo termina en "# fin": si falta, el archivo quedó cortado y se usa el .bak.
// Una línea que no se entiende se ignora y ese ajuste se queda con su valor por defecto.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

static class Archivo
{
    public const string Fin = "# fin";

    public static void Escribir(string ruta, IEnumerable<string> lineas)
    {
        var todas = new List<string>(lineas);
        todas.Add(Fin);
        string tmp = ruta + ".tmp", bak = ruta + ".bak";
        File.WriteAllLines(tmp, todas.ToArray(), new UTF8Encoding(true));
        if (!File.Exists(ruta)) { File.Move(tmp, ruta); return; }
        try { File.Replace(tmp, ruta, bak, true); }
        catch (Exception)
        {
            // Algunas unidades (USB en FAT) no saben hacer Replace: se hace en tres pasos.
            File.Copy(ruta, bak, true);
            File.Delete(ruta);
            File.Move(tmp, ruta);
        }
    }

    // El archivo bueno; si está cortado, el .bak; si los dos están cortados, lo que haya (mejor que nada).
    public static string[] Leer(string ruta)
    {
        var l = Completo(ruta);
        if (l != null) return l;
        l = Completo(ruta + ".bak");
        if (l != null) return l;
        try { return File.Exists(ruta) ? File.ReadAllLines(ruta) : null; } catch { return null; }
    }

    static string[] Completo(string ruta)
    {
        try
        {
            if (!File.Exists(ruta)) return null;
            var l = File.ReadAllLines(ruta);
            for (int i = l.Length - 1; i >= 0; i--)
            {
                if (l[i].Trim().Length == 0) continue;
                return l[i].Trim() == Fin ? l : null;
            }
            return null;
        }
        catch { return null; }
    }
}

// ======================================================================= AJUSTES (ajustes.txt)
class Config
{
    public string Estilo = "rgb";          // ver Estilos
    public string Forma = "punta";         // punta, redondeada, recta
    public string Acento = "#6E82FF";      // color de Neón, de los cristales y del resaltado en Oscuro y Claro
    public double Velocidad = 6;           // segundos que tarda el arcoíris en dar la vuelta (2 a 20)
    public int Opacidad = 90;              // del fondo, 30 a 100 %
    public int Tamano = 52;                // de los íconos, 32 a 72
    public bool Zoom = true;               // crecen al pasar el mouse
    public bool Difuminar = true;          // cristales: difumina lo que hay detrás (vidrio de verdad)
    public string Nombres = "pasar";       // pasar, siempre, nunca
    public string Carpetas = "barra";      // barra (sus archivos en un panel junto a la barra) o explorador
    public string Lado = "derecha";        // derecha, izquierda, arriba, abajo (una barra por orilla)
    public string Monitor = "principal";   // principal, mouse o el nombre del monitor (\\.\DISPLAY2)
    public string Altura = "centro";       // centro, arriba, abajo (en las barras de arriba y abajo: izquierda, centro, derecha)
    public bool Esconder = true;           // se esconde a una franja hasta que pasas el mouse
    public int RetrasoMostrar = 150;       // ms con el mouse en la franja antes de abrirse (0 a 1000)
    public int RetrasoEsconder = 700;      // ms sin el mouse antes de esconderse (200 a 3000)
    public bool OcultarJuegos = true;      // se oculta con juegos y videos en pantalla completa
    public string Animar = "siempre";      // borde: siempre, abierta, nunca
    public string Idioma = "auto";         // auto, es, en
    public bool Actualizar;                // actualización automática (apagada de inicio)
    public DateTime UltimaBusqueda = DateTime.MinValue;

    public static readonly string[] Estilos = { "rgb", "aurora", "atardecer", "oceano", "gx", "neon", "oscuro", "claro", "cristal", "cristal_oscuro", "cristal_blanco" };
    // Los que tienen un borde de varios colores que corre (usan Velocidad y Animar, no el color de acento).
    public static bool Corre(string estilo) { return estilo == "rgb" || estilo == "aurora" || estilo == "atardecer" || estilo == "oceano"; }
    public static readonly string[] Formas = { "punta", "redondeada", "recta" };

    readonly string ruta;
    public readonly int Numero;            // 1 a 4: la barra 1 usa ajustes.txt y las demás ajustes2.txt, ajustes3.txt…
    public Config(string dir, int numero = 1) { Numero = numero; ruta = RutaDe(dir, numero); }
    public string Ruta { get { return ruta; } }
    public static string RutaDe(string dir, int numero) { return Path.Combine(dir, numero <= 1 ? "ajustes.txt" : "ajustes" + numero + ".txt"); }

    public Config Copia()
    {
        var c = (Config)MemberwiseClone();
        return c;
    }

    // Copia de estos ajustes para otra barra (otro archivo).
    public Config Copia(int numero)
    {
        var c = new Config(Path.GetDirectoryName(ruta), numero);
        foreach (var l in Lineas()) c.Linea(l);
        return c;
    }

    public static Config Cargar(string dir, int numero = 1)
    {
        var c = new Config(dir, numero);
        var lineas = Archivo.Leer(c.ruta);
        if (lineas != null) foreach (var l in lineas) c.Linea(l);
        return c;
    }

    public void Linea(string l)
    {
        int i = l.IndexOf('=');
        if (l.TrimStart().StartsWith("#") || i <= 0) return;
        string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
        int n; double d;
        switch (k)
        {
            case "estilo": if (Array.IndexOf(Estilos, v) >= 0) Estilo = v; break;
            case "forma": if (Array.IndexOf(Formas, v) >= 0) Forma = v; break;
            case "acento": if (EsColor(v)) Acento = v.ToUpperInvariant(); break;
            case "velocidad": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d >= 2 && d <= 20) Velocidad = d; break;
            case "opacidad": if (int.TryParse(v, out n) && n >= 30 && n <= 100) Opacidad = n; break;
            case "tamano": if (int.TryParse(v, out n) && n >= 32 && n <= 72) Tamano = n; break;
            case "zoom": if (v == "si" || v == "no") Zoom = v == "si"; break;
            case "difuminar": if (v == "si" || v == "no") Difuminar = v == "si"; break;
            case "nombres": if (v == "pasar" || v == "siempre" || v == "nunca") Nombres = v; break;
            case "carpetas": if (v == "barra" || v == "explorador") Carpetas = v; break;
            case "lado": if (v == "derecha" || v == "izquierda" || v == "arriba" || v == "abajo") Lado = v; break;
            case "monitor": if (v.Length > 0 && v.Length < 64) Monitor = v; break;
            case "altura": if (v == "centro" || v == "arriba" || v == "abajo") Altura = v; break;
            case "esconder": if (v == "si" || v == "no") Esconder = v == "si"; break;
            case "retrasoMostrar": if (int.TryParse(v, out n) && n >= 0 && n <= 1000) RetrasoMostrar = n; break;
            case "retrasoEsconder": if (int.TryParse(v, out n) && n >= 200 && n <= 3000) RetrasoEsconder = n; break;
            case "ocultarJuegos": if (v == "si" || v == "no") OcultarJuegos = v == "si"; break;
            case "animar": if (v == "siempre" || v == "abierta" || v == "nunca") Animar = v; break;
            case "idioma": if (v == "auto" || v == "es" || v == "en") Idioma = v; break;
            case "actualizar": if (v == "si" || v == "no") Actualizar = v == "si"; break;
            case "ultimaBusqueda":
                DateTime f;
                if (DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.None, out f)) UltimaBusqueda = f;
                break;
        }
    }

    public static bool EsColor(string v)
    {
        if (v == null || v.Length != 7 || v[0] != '#') return false;
        for (int i = 1; i < 7; i++) if ("0123456789abcdefABCDEF".IndexOf(v[i]) < 0) return false;
        return true;
    }

    static string SiNo(bool b) { return b ? "si" : "no"; }

    public string[] Lineas()
    {
        return new[]
        {
            "# Ajustes de Lateral. Se cambian desde la ventana de Ajustes (clic derecho en la barra > Ajustes).",
            "estilo=" + Estilo, "forma=" + Forma, "acento=" + Acento,
            "velocidad=" + Velocidad.ToString(CultureInfo.InvariantCulture), "opacidad=" + Opacidad, "tamano=" + Tamano,
            "zoom=" + SiNo(Zoom), "difuminar=" + SiNo(Difuminar), "nombres=" + Nombres, "carpetas=" + Carpetas, "lado=" + Lado, "monitor=" + Monitor, "altura=" + Altura,
            "esconder=" + SiNo(Esconder), "retrasoMostrar=" + RetrasoMostrar, "retrasoEsconder=" + RetrasoEsconder,
            "ocultarJuegos=" + SiNo(OcultarJuegos), "animar=" + Animar, "idioma=" + Idioma,
            "actualizar=" + SiNo(Actualizar), "ultimaBusqueda=" + UltimaBusqueda.ToString("s", CultureInfo.InvariantCulture)
        };
    }

    public void Guardar() { Archivo.Escribir(ruta, Lineas()); }

    // Todo a como viene de fábrica, menos la fecha de la última búsqueda de actualizaciones.
    public void Restablecer()
    {
        var f = new Config(Path.GetDirectoryName(ruta), Numero);
        foreach (var l in f.Lineas()) if (!l.StartsWith("ultimaBusqueda")) Linea(l);
    }
}

// ======================================================================= APPS (lateral.txt)
// Una línea por app: "Nombre|icono|ruta". El ícono es un PNG de la carpeta iconos\ (o una ruta completa).
// "---" es un separador.
class Elemento
{
    public string Nombre = "", Icono = "", Ruta = "";
    public bool Separador;

    public static Elemento Sep() { return new Elemento { Separador = true }; }

    public string Linea()
    {
        if (Separador) return "---";
        return Limpio(Nombre) + "|" + Limpio(Icono) + "|" + Limpio(Ruta);
    }

    static string Limpio(string s) { return (s ?? "").Replace("|", " ").Replace("\r", " ").Replace("\n", " ").Trim(); }

    public static Elemento Leer(string linea)
    {
        var l = (linea ?? "").Trim();
        if (l.Length == 0 || l.StartsWith("#")) return null;
        if (l == "---") return Sep();
        var p = l.Split('|');
        if (p.Length != 3 || p[2].Trim().Length == 0) return null;
        return new Elemento { Nombre = p[0].Trim(), Icono = p[1].Trim(), Ruta = p[2].Trim() };
    }

    // Rutas de internet, de Steam (steam://) o del shell (shell:) no se pueden revisar: se dan por buenas.
    public bool Falta
    {
        get
        {
            if (Separador) return false;
            string r = Environment.ExpandEnvironmentVariables(Ruta);
            if (r.Contains("://") || r.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return false;
            try { return !File.Exists(r) && !Directory.Exists(r); } catch { return true; }
        }
    }
}

class Lista
{
    public readonly List<Elemento> Items = new List<Elemento>();
    public readonly string Dir;
    public bool Existia;   // había lateral.txt al arrancar (si no, es la primera vez)

    public readonly int Numero;   // la barra 1 usa lateral.txt e iconos\; las demás lateral2.txt e iconos2\…
    public Lista(string dir, int numero = 1) { Dir = dir; Numero = numero; }
    public string Ruta { get { return Path.Combine(Dir, Numero <= 1 ? "lateral.txt" : "lateral" + Numero + ".txt"); } }
    public string CarpetaIconos { get { return Path.Combine(Dir, Numero <= 1 ? "iconos" : "iconos" + Numero); } }

    public static Lista Cargar(string dir, int numero = 1)
    {
        var a = new Lista(dir, numero);
        var lineas = Archivo.Leer(a.Ruta);
        a.Existia = lineas != null;
        if (lineas != null)
            foreach (var l in lineas)
            {
                var e = Elemento.Leer(l);
                if (e != null) a.Items.Add(e);
            }
        return a;
    }

    public void Guardar()
    {
        var l = new List<string> { "# Apps de Lateral: Nombre|icono|ruta (\"---\" = separador). Se arreglan arrastrando en la barra." };
        foreach (var e in Items) l.Add(e.Linea());
        Archivo.Escribir(Ruta, l);
        Existia = true;
    }

    public string RutaIcono(Elemento e)
    {
        if (e == null || string.IsNullOrEmpty(e.Icono)) return null;
        return Path.IsPathRooted(e.Icono) ? e.Icono : Path.Combine(CarpetaIconos, e.Icono);
    }

    // Una app nueva a partir de un archivo o carpeta: nombre sin extensión y su ícono en la caché.
    public Elemento Crear(string ruta)
    {
        ruta = ruta.TrimEnd('\\');
        if (ruta.Length == 2 && ruta[1] == ':') ruta += "\\";   // una unidad entera (D:\)
        string nombre;
        if (Directory.Exists(ruta)) nombre = Path.GetFileName(ruta.TrimEnd('\\'));
        else nombre = Path.GetFileNameWithoutExtension(ruta);
        if (string.IsNullOrEmpty(nombre)) nombre = ruta;
        return new Elemento { Nombre = nombre, Ruta = ruta, Icono = Iconos.Guardar(ruta, CarpetaIconos) ?? "" };
    }

    public void Agregar(Elemento e, int pos)
    {
        if (pos < 0 || pos > Items.Count) pos = Items.Count;
        Items.Insert(pos, e);
    }

    public void Mover(int de, int a)
    {
        if (de < 0 || de >= Items.Count || a < 0 || a >= Items.Count || de == a) return;
        var e = Items[de];
        Items.RemoveAt(de);
        Items.Insert(a, e);
    }

    // Quita la app y su ícono de la caché (si nadie más lo usa).
    public void Quitar(int i)
    {
        if (i < 0 || i >= Items.Count) return;
        var e = Items[i];
        Items.RemoveAt(i);
        if (e.Separador || string.IsNullOrEmpty(e.Icono) || Path.IsPathRooted(e.Icono)) return;
        foreach (var o in Items) if (o.Icono == e.Icono) return;
        try { File.Delete(Path.Combine(CarpetaIconos, e.Icono)); } catch { }
    }

    // Trae la barra.txt de la barra anterior ("Nombre|icono.png|ruta", "---", ocultar=, borde=, velocidad=).
    // Los íconos se copian a la caché, así la barra vieja se puede borrar después. Regresa cuántas apps trajo.
    public int Importar(string barraTxt, Config cfg)
    {
        string origen = Path.GetDirectoryName(Path.GetFullPath(barraTxt));
        int n = 0;
        foreach (var linea in File.ReadAllLines(barraTxt))
        {
            var l = linea.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            if (cfg != null && l.StartsWith("ocultar=")) { cfg.Esconder = l.EndsWith("1"); continue; }
            if (cfg != null && l.StartsWith("velocidad=")) { cfg.Linea(l); continue; }
            if (cfg != null && l.StartsWith("borde="))
            {
                string b = l.Substring(6).Trim().ToLowerInvariant();
                if (b == "rgb" || b == "gx") cfg.Estilo = b;
                else { string c = b.StartsWith("#") ? b : "#" + b; if (Config.EsColor(c)) { cfg.Estilo = "neon"; cfg.Acento = c.ToUpperInvariant(); } }
                continue;
            }
            if (l == "---") { Items.Add(Elemento.Sep()); continue; }
            var p = l.Split('|');
            if (p.Length < 3 || p[2].Trim().Length == 0) continue;
            var e = new Elemento { Nombre = p[0].Trim(), Ruta = p[2].Trim() };
            string ico = p[1].Trim();
            if (ico.Length > 0 && !Path.IsPathRooted(ico)) ico = Path.Combine(origen, ico);
            e.Icono = (ico.Length > 0 && File.Exists(ico) ? Iconos.Guardar(ico, CarpetaIconos, e.Ruta) : null)
                      ?? Iconos.Guardar(e.Ruta, CarpetaIconos) ?? "";
            Items.Add(e);
            n++;
        }
        return n;
    }
}

// ======================================================================= INICIAR CON WINDOWS
// Un acceso Lateral.lnk en la carpeta Inicio (como Pixbeast). Apagarlo solo le cambia el nombre a .desactivado.
static class ConWindows
{
    static string Acceso { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Lateral.lnk"); } }
    public static bool Activo { get { return File.Exists(Acceso); } }

    public static void Cambiar(bool encender)
    {
        string off = Acceso + ".desactivado";
        if (encender)
        {
            if (File.Exists(Acceso)) return;
            if (File.Exists(off)) { File.Move(off, Acceso); return; }
            // No estaba instalada con el instalador: el acceso apunta a este mismo .exe.
            string exe = Assembly.GetExecutingAssembly().Location;
            var sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            var a = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { Acceso });
            var t = a.GetType();
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, a, new object[] { exe });
            t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, a, new object[] { Path.GetDirectoryName(exe) });
            t.InvokeMember("Description", BindingFlags.SetProperty, null, a, new object[] { "Lateral" });
            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
        }
        else if (File.Exists(Acceso))
        {
            if (File.Exists(off)) File.Delete(off);
            File.Move(Acceso, off);
        }
    }
}

// ======================================================================= VENTANA DE AJUSTES
// Cada cambio se aplica a la barra en ese momento y se guarda solo: no hay botón Aplicar.
class VentanaAjustes : Window
{
    Barra b;          // la barra que se está ajustando (la de la pestaña elegida)
    Config cfg;
    ScrollViewer rollo;
    TextBlock estadoActualizar;
    public StackPanel Contenido;
    static readonly Color CFondo = Color.FromRgb(0x14, 0x16, 0x1C), CTarjeta = Color.FromRgb(0x1C, 0x1F, 0x27), CLinea = Color.FromRgb(0x2C, 0x30, 0x3C),
        CTexto = Color.FromRgb(0xE8, 0xEA, 0xF0), CTenue = Color.FromRgb(0x92, 0x99, 0xAB), CBoton = Color.FromRgb(0x26, 0x2A, 0x35);
    static readonly string[] Colores = {
        "#6E82FF", "#3D7BFF", "#0072FF", "#20D5FF", "#00E5FF", "#28D7C4", "#00F5A0", "#30E06A", "#9BE22D", "#D4F03C", "#FFE620",
        "#FFC23D", "#FF9F0A", "#FF6A3D", "#FF3B30", "#FA1E4E", "#FF4F7B", "#FF4FA8", "#E040FB", "#C03BFF", "#8E5CFF", "#B9A6FF",
        "#FFB3C7", "#FFD6A5", "#A8E6CF", "#A0C4FF", "#C9CED8", "#FFFFFF" };

    public VentanaAjustes(Barra barra)
    {
        b = barra; cfg = barra.Cfg;
        Width = 620; Height = 760; MinWidth = 560; MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(CFondo);
        Foreground = new SolidColorBrush(CTexto);
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        try { Icon = Estilos.DibujoIcono(64); } catch { }
        Rehacer();
    }

    // Cambia a la pestaña de otra barra.
    public void Elegir(Barra x)
    {
        if (x == null || x == b) return;
        b = x; cfg = x.Cfg;
        Rehacer();
    }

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

    Color Acento { get { return Estilos.ColorDe(cfg.Acento, Color.FromRgb(0x6E, 0x82, 0xFF)); } }

    // Se rehace entera al cambiar una opción (así todo refleja el estado y el idioma actual).
    public void Rehacer()
    {
        Title = "Lateral — " + T.X("Ajustes", "Settings");
        double off = rollo != null ? rollo.VerticalOffset : 0;
        var sp = new StackPanel { Margin = new Thickness(24, 20, 24, 24) };
        Contenido = sp;

        var cab = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        cab.Children.Add(new Image { Source = Estilos.DibujoIcono(96), Width = 40, Height = 40, Margin = new Thickness(0, 0, 12, 0) });
        var titulo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titulo.Children.Add(new TextBlock { Text = "Lateral", FontSize = 22, FontWeight = FontWeights.SemiBold });
        titulo.Children.Add(new TextBlock { Text = T.X("Versión ", "Version ") + Actualizador.Actual.ToString(2) + " · " + T.X("los cambios se aplican al momento", "changes apply instantly"), Foreground = Tenue, FontSize = 12 });
        cab.Children.Add(titulo);
        sp.Children.Add(cab);

        // ---------------------------------------------------------------- Barras
        var ba = Seccion(sp, T.X("Barras", "Bars"));
        var pestanas = new WrapPanel();
        var todas = new List<Barra>(Barra.Todas);
        if (!todas.Contains(b)) todas.Add(b);
        todas.Sort((x, y) => x.Cfg.Numero.CompareTo(y.Cfg.Numero));
        foreach (var x in todas)
        {
            var bx = x;
            bool sel = bx == b;
            var p = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 3, 8, 3), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(sel ? Color.FromArgb(0x55, Acento.R, Acento.G, Acento.B) : CBoton),
                BorderBrush = new SolidColorBrush(sel ? Acento : CLinea), BorderThickness = new Thickness(sel ? 1.5 : 1),
                Child = new TextBlock { Text = string.Format(T.X("Barra {0} · {1}", "Bar {0} · {1}"), bx.Cfg.Numero, NombreLado(bx.Cfg.Lado)), FontSize = 12.5, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal }
            };
            p.MouseLeftButtonUp += (s, e) => { if (bx == b) return; Elegir(bx); bx.Mostrar(true); };
            pestanas.Children.Add(p);
        }
        if (todas.Count < Barra.MaxBarras)
        {
            var mas = Boton(T.X("+ Añadir barra", "+ Add bar"), () =>
            {
                var nb = Barra.Nueva(b);
                if (nb == null) return;
                Elegir(nb);
                nb.Mostrar(true);
            });
            mas.Margin = new Thickness(0, 3, 8, 3);
            mas.BorderBrush = new SolidColorBrush(Acento);
            pestanas.Children.Add(mas);
        }
        ba.Children.Add(pestanas);
        ba.Children.Add(new TextBlock
        {
            Text = todas.Count < Barra.MaxBarras
                ? T.X("Cada barra tiene sus propias apps y ajustes. Una nueva se pone en la orilla libre (máximo 4, una por orilla).",
                      "Each bar has its own apps and settings. A new one goes on a free edge (up to 4, one per edge).")
                : T.X("Ya tienes las 4 barras, una por orilla.", "You have all 4 bars, one per edge."),
            Foreground = Tenue, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 2)
        });

        // ---------------------------------------------------------------- Apariencia
        var ap = Seccion(sp, T.X("Apariencia", "Appearance"));
        ap.Children.Add(Etiqueta(T.X("Estilo", "Style")));
        var estilos = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
        foreach (var e in Config.Estilos) estilos.Children.Add(Miniatura(e));
        ap.Children.Add(estilos);
        ap.Children.Add(Fila(T.X("Forma", "Shape"), Opciones(Config.Formas, new[] { T.X("En punta", "Angled"), T.X("Redondeada", "Rounded"), T.X("Recta", "Square") }, cfg.Forma, v => cfg.Forma = v)));
        if (!Config.Corre(cfg.Estilo) && cfg.Estilo != "gx") ap.Children.Add(Fila(T.X("Color de acento", "Accent color"), SelectorColor()));
        if (Config.Corre(cfg.Estilo))
            ap.Children.Add(Fila(T.X("Velocidad del degradado", "Gradient speed"), Deslizador(2, 20, 22 - cfg.Velocidad, 1,
                v => string.Format(T.X("una vuelta en {0:0} s", "one lap in {0:0} s"), 22 - v), v => cfg.Velocidad = 22 - v)));
        if (cfg.Estilo.StartsWith("cristal"))
            ap.Children.Add(Fila(T.X("Difuminar lo de atrás", "Blur what's behind"), Interruptor(cfg.Difuminar, v => cfg.Difuminar = v),
                !Barra.VidrioPosible ? T.X("Necesita Windows 11: aquí el cristal se ve sólido.", "Needs Windows 11: here the glass looks solid.")
                : Barra.TransparenciaDeWindows() ? T.X("Vidrio de verdad: lo que hay detrás se ve borroso.", "Real glass: whatever is behind looks blurred.")
                    : T.X("Los efectos de transparencia de Windows están apagados: se ve sólido.", "Windows transparency effects are off: it looks solid.")));
        ap.Children.Add(Fila(T.X("Opacidad del fondo", "Background opacity"), Deslizador(30, 100, cfg.Opacidad, 5, v => v + " %", v => cfg.Opacidad = (int)v)));
        ap.Children.Add(Fila(T.X("Tamaño de los íconos", "Icon size"), Deslizador(32, 72, cfg.Tamano, 4, v => v + " px", v => cfg.Tamano = (int)v)));
        ap.Children.Add(Fila(T.X("Zoom al pasar el mouse", "Zoom on hover"), Interruptor(cfg.Zoom, v => cfg.Zoom = v)));
        ap.Children.Add(Fila(T.X("Nombres de las apps", "App names"), Opciones(new[] { "pasar", "siempre", "nunca" },
            new[] { T.X("Al pasar el mouse", "On hover"), T.X("Siempre", "Always"), T.X("Nunca", "Never") }, cfg.Nombres, v => cfg.Nombres = v)));
        ap.Children.Add(Fila(T.X("Al abrir una carpeta", "When opening a folder"), Opciones(new[] { "barra", "explorador" },
            new[] { T.X("Sus archivos junto a la barra", "Its files next to the bar"), T.X("El Explorador", "File Explorer") }, cfg.Carpetas, v => cfg.Carpetas = v)));
        if (Config.Corre(cfg.Estilo))
            ap.Children.Add(Fila(T.X("Animar el borde", "Animate the border"), Opciones(new[] { "siempre", "abierta", "nunca" },
                new[] { T.X("Siempre", "Always"), T.X("Solo abierta", "Only when open"), T.X("Nunca", "Never") }, cfg.Animar, v => cfg.Animar = v),
                SystemParameters.ClientAreaAnimation ? null : T.X("Los efectos de animación de Windows están apagados: el borde no se mueve.", "Windows animation effects are off: the border stays still.")));

        // ---------------------------------------------------------------- Comportamiento
        var co = Seccion(sp, T.X("Comportamiento", "Behavior"));
        co.Children.Add(Fila(T.X("Lado", "Side"), Opciones(new[] { "derecha", "izquierda", "arriba", "abajo" },
            new[] { NombreLado("derecha"), NombreLado("izquierda"), NombreLado("arriba"), NombreLado("abajo") }, cfg.Lado, v => cfg.Lado = v,
            v => !Barra.LadoLibre(v, b)), Barra.Todas.Count > 1 ? T.X("Los apagados ya los usa otra barra.", "Dimmed ones are used by another bar.") : null));
        var monVal = new List<string> { "principal", "mouse" };
        var monTxt = new List<string> { T.X("Principal", "Main"), T.X("Donde esté el mouse", "Where the mouse is") };
        int k = 1;
        foreach (var m in b.Monitores())
        {
            monVal.Add(m.Nombre);
            monTxt.Add(string.Format("{0} {1} ({2}×{3})", T.X("Monitor", "Display"), k++, m.Ancho, m.Alto));
        }
        co.Children.Add(Fila(T.X("Monitor", "Display"), Opciones(monVal.ToArray(), monTxt.ToArray(), cfg.Monitor, v => cfg.Monitor = v)));
        bool hor = cfg.Lado == "arriba" || cfg.Lado == "abajo";
        co.Children.Add(Fila(T.X("Posición", "Position"), Opciones(new[] { "arriba", "centro", "abajo" },
            hor ? new[] { T.X("Izquierda", "Left"), T.X("Centrada", "Centered"), T.X("Derecha", "Right") } : new[] { T.X("Arriba", "Top"), T.X("Centrada", "Centered"), T.X("Abajo", "Bottom") },
            cfg.Altura, v => cfg.Altura = v)));
        co.Children.Add(Fila(T.X("Esconderse sola", "Auto-hide"), Interruptor(cfg.Esconder, v => cfg.Esconder = v),
            T.X("Se esconde a una franja en el borde y sale al pasar el mouse.", "Hides to a thin strip on the edge and slides out on hover.")));
        if (cfg.Esconder)
        {
            co.Children.Add(Fila(T.X("Espera para mostrarse", "Delay before showing"), Deslizador(0, 1000, cfg.RetrasoMostrar, 50, v => v + " ms", v => cfg.RetrasoMostrar = (int)v),
                T.X("Evita que se abra al pasar el mouse sin querer.", "Avoids opening it by accident.")));
            co.Children.Add(Fila(T.X("Espera para esconderse", "Delay before hiding"), Deslizador(200, 3000, cfg.RetrasoEsconder, 100, v => v + " ms", v => cfg.RetrasoEsconder = (int)v)));
        }
        co.Children.Add(Fila(T.X("Ocultarse con pantalla completa", "Hide in full screen"), Interruptor(cfg.OcultarJuegos, v => cfg.OcultarJuegos = v),
            T.X("Con juegos y videos en pantalla completa en su monitor.", "With games and videos in full screen on its display.")));

        // ---------------------------------------------------------------- Apps
        var ap2 = Seccion(sp, "Apps");
        int n = 0;
        foreach (var e in b.Apps.Items) if (!e.Separador) n++;
        ap2.Children.Add(new TextBlock
        {
            Text = string.Format(T.X("Tienes {0} apps. Suelta archivos o accesos sobre la barra para agregarlos y arrástralos para ordenarlos. Clic derecho en un ícono para cambiar su nombre o su ícono.",
                "You have {0} apps. Drop files or shortcuts on the bar to add them and drag them to reorder. Right-click an icon to rename it or change its icon."), n),
            TextWrapping = TextWrapping.Wrap, Foreground = Tenue, Margin = new Thickness(0, 0, 0, 10)
        });
        var botones = new WrapPanel();
        botones.Children.Add(Boton(T.X("Agregar app…", "Add app…"), () => { b.AgregarApp(b.Apps.Items.Count); Rehacer(); }));
        botones.Children.Add(Boton(T.X("Importar barra.txt…", "Import barra.txt…"), Importar));
        botones.Children.Add(Boton(T.X("Abrir carpeta de Lateral", "Open Lateral's folder"), () => { try { Process.Start("explorer.exe", "\"" + Barra.Dir.TrimEnd('\\') + "\""); } catch { } }));
        ap2.Children.Add(botones);
        if (cfg.Numero > 1)
            ap2.Children.Add(DosClics(T.X("Quitar esta barra", "Remove this bar"),
                T.X("¿Seguro? Clic otra vez: se borran esta barra y sus apps", "Sure? Click again: this bar and its apps are deleted"), () =>
                {
                    var quitada = b;
                    var otra = Barra.Principal;
                    quitada.QuitarBarra();
                    if (otra != null && otra != quitada) { b = null; Elegir(otra); }
                }));

        // ---------------------------------------------------------------- General
        var ge = Seccion(sp, "General");
        var pc = Primera.Cfg;
        ge.Children.Add(Fila(T.X("Idioma", "Language"), Opciones(new[] { "auto", "es", "en" }, new[] { T.X("Automático", "Automatic"), "Español", "English" }, pc.Idioma, v => pc.Idioma = v)));
        ge.Children.Add(Fila(T.X("Iniciar con Windows", "Start with Windows"), Interruptor(ConWindows.Activo, v =>
        {
            try { ConWindows.Cambiar(v); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Lateral"); }
        })));
        ge.Children.Add(Fila(T.X("Actualizar sola", "Update automatically"), Interruptor(pc.Actualizar, v =>
        {
            pc.Actualizar = v;
            if (v) Dispatcher.BeginInvoke((Action)(() => { MostrarActualizacion("buscando"); Primera.RevisarActualizacion(true); }));
        }), T.X("Una vez al día busca en GitHub. Solo instala versiones firmadas por el autor.", "Once a day it checks GitHub. It only installs versions signed by the author.")));
        estadoActualizar = new TextBlock { Foreground = new SolidColorBrush(Acento), Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        ge.Children.Add(estadoActualizar);
        ge.Children.Add(Restablecer());

        sp.Children.Add(new TextBlock { Text = "github.com/amper217/Lateral · MIT", Foreground = Tenue, FontSize = 11, Margin = new Thickness(2, 14, 0, 0) });
        rollo = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = rollo;
        rollo.ScrollToVerticalOffset(off);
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

    StackPanel Seccion(StackPanel sp, string titulo)
    {
        sp.Children.Add(new TextBlock { Text = titulo.ToUpperInvariant(), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Tenue, Margin = new Thickness(4, 18, 0, 6) });
        var dentro = new StackPanel();
        sp.Children.Add(new Border { Background = new SolidColorBrush(CTarjeta), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 12, 16, 10), Child = dentro, BorderBrush = new SolidColorBrush(CLinea), BorderThickness = new Thickness(1) });
        return dentro;
    }

    static TextBlock Etiqueta(string t) { return new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 12, 6), TextWrapping = TextWrapping.Wrap }; }

    FrameworkElement Fila(string etiqueta, FrameworkElement control, string nota = null)
    {
        var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var izq = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        izq.Children.Add(Etiqueta(etiqueta));
        if (nota != null) { izq.Children.Add(new TextBlock { Text = nota, Foreground = Tenue, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -4, 12, 6) }); }
        g.Children.Add(izq);
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        return g;
    }

    // Botones tipo "píldora": el elegido va del color de acento.
    FrameworkElement Opciones(string[] valores, string[] textos, string actual, Action<string> alElegir, Func<string, bool> apagado = null)
    {
        var w = new WrapPanel();
        for (int i = 0; i < valores.Length; i++)
        {
            string v = valores[i];
            bool sel = v == actual;
            if (!sel && apagado != null && apagado(v))
            {
                w.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 3, 6, 3), Opacity = 0.35,
                    Background = new SolidColorBrush(CBoton), BorderBrush = new SolidColorBrush(CLinea), BorderThickness = new Thickness(1),
                    Child = new TextBlock { Text = textos[i], FontSize = 12.5 }
                });
                continue;
            }
            var p = new Border
            {
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 3, 6, 3), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(sel ? Color.FromArgb(0x55, Acento.R, Acento.G, Acento.B) : CBoton),
                BorderBrush = new SolidColorBrush(sel ? Acento : CLinea), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = textos[i], FontSize = 12.5 }
            };
            if (!sel)
            {
                p.MouseEnter += (s, e) => p.BorderBrush = new SolidColorBrush(CTenue);
                p.MouseLeave += (s, e) => p.BorderBrush = new SolidColorBrush(CLinea);
            }
            p.MouseLeftButtonUp += (s, e) => { if (v == actual) return; alElegir(v); Cambio(); Rehacer(); };
            w.Children.Add(p);
        }
        return w;
    }

    FrameworkElement Deslizador(double min, double max, double valor, double paso, Func<int, string> texto, Action<double> alCambiar)
    {
        var g = new StackPanel { Orientation = Orientation.Horizontal };
        var s = new Slider { Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, valor)), Width = 220, TickFrequency = paso, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Focusable = false };
        var t = new TextBlock { Text = texto((int)Math.Round(s.Value)), Foreground = Tenue, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MinWidth = 90 };
        s.ValueChanged += (o, e) => { t.Text = texto((int)Math.Round(e.NewValue)); alCambiar(Math.Round(e.NewValue)); Cambio(); };
        g.Children.Add(s); g.Children.Add(t);
        return g;
    }

    FrameworkElement Interruptor(bool valor, Action<bool> alCambiar)
    {
        var bola = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = Brushes.White, HorizontalAlignment = valor ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(3) };
        var p = new Border
        {
            Width = 42, Height = 22, CornerRadius = new CornerRadius(11), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left,
            Background = new SolidColorBrush(valor ? Acento : Color.FromRgb(0x44, 0x49, 0x57)), Child = bola
        };
        p.MouseLeftButtonUp += (s, e) => { alCambiar(!valor); Cambio(); Rehacer(); };
        return p;
    }

    Border Boton(string texto, Action alClic)
    {
        var bt = new Border
        {
            CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 6), Cursor = Cursors.Hand,
            Background = new SolidColorBrush(CBoton), BorderBrush = new SolidColorBrush(CLinea), BorderThickness = new Thickness(1),
            Child = new TextBlock { Text = texto }
        };
        bt.MouseEnter += (s, e) => bt.BorderBrush = new SolidColorBrush(Acento);
        bt.MouseLeave += (s, e) => bt.BorderBrush = new SolidColorBrush(CLinea);
        if (alClic != null) bt.MouseLeftButtonUp += (s, e) => alClic();
        return bt;
    }

    // Una barrita de muestra con el estilo, para elegirlo viéndolo.
    FrameworkElement Miniatura(string estilo)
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
        bool sel = estilo == cfg.Estilo;
        var sp = new StackPanel();
        // Fondo de "escritorio" para que se note la transparencia.
        sp.Children.Add(new Border
        {
            Background = new LinearGradientBrush(Color.FromRgb(0x2A, 0x4A, 0x75), Color.FromRgb(0x7B, 0x4A, 0x7E), 30), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 8, 10, 8),
            Child = new Viewbox { Width = 34, Height = 82, Child = mini }
        });
        sp.Children.Add(new TextBlock { Text = nombres[Array.IndexOf(Config.Estilos, estilo)], FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });
        var t = new Border
        {
            Child = sp, Padding = new Thickness(5), Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(9), Cursor = Cursors.Hand, Width = 78,
            BorderThickness = new Thickness(2), BorderBrush = new SolidColorBrush(sel ? Acento : Colors.Transparent), Background = new SolidColorBrush(CBoton)
        };
        t.MouseLeftButtonUp += (s, e) => { if (sel) return; cfg.Estilo = estilo; Cambio(); Rehacer(); };
        return t;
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
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 3, 6, 3), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Estilos.ColorDe(h, Colors.Gray)), BorderBrush = Brushes.White, BorderThickness = new Thickness(sel ? 2.5 : 0)
            };
            m.MouseLeftButtonUp += (s, e) => { cfg.Acento = h; Cambio(); Rehacer(); };
            w.Children.Add(m);
        }
        var tb = new TextBox
        {
            Text = cfg.Acento, Width = 84, Margin = new Thickness(4, 3, 0, 3), Padding = new Thickness(4, 2, 4, 2), VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(CBoton), Foreground = new SolidColorBrush(CTexto), BorderBrush = new SolidColorBrush(CLinea), CaretBrush = Brushes.White,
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
        return DosClics(T.X("Restablecer ajustes", "Reset settings"), T.X("¿Seguro? Clic otra vez para restablecer (tus apps se quedan)", "Sure? Click again to reset (your apps stay)"), () =>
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
        bt.Margin = new Thickness(0, 8, 0, 2);
        bt.HorizontalAlignment = HorizontalAlignment.Left;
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
