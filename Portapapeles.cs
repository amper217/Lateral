// El portapapeles en Cenit: guarda lo último que copias (texto, imágenes o archivos), hasta 10, y lo que fijes
// se queda aunque copies más cosas o reinicies. Lo fijado se guarda en portapapeles.txt junto al .exe.
// De las imágenes solo queda en memoria la miniatura: la imagen completa va en PNG a la carpeta portapapeles\
// (las fijadas) o portapapeles\recientes\ (las recientes: se borran al salir de la lista y al cerrar o abrir Lateral),
// y se convierte en un hilo aparte para no detener la barra. No guarda lo que los administradores de contraseñas
// marcan como privado.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

class Recorte
{
    public string Tipo;          // texto, imagen, archivos
    public string Texto;
    public string[] Archivos;
    public string Imagen;        // dónde está la imagen completa (un PNG en disco): en memoria solo queda la miniatura
    public ImageSource Mini;     // la imagen chiquita para la lista
    public string Huella;        // para no repetir lo mismo dos veces
    public bool Fijo;
    public DateTime Cuando = DateTime.Now;

    public string Resumen
    {
        get
        {
            if (Tipo == "imagen") return T.X("Imagen", "Image");
            if (Tipo == "archivos")
                return Archivos.Length == 1 ? Path.GetFileName(Archivos[0].TrimEnd('\\')) : string.Format(T.X("{0} archivos", "{0} files"), Archivos.Length);
            return Texto;
        }
    }
}

static class Portapapeles
{
    public const int MaxRecientes = 10, MaxFijos = 25, MaxTexto = 100000;
    public const long MaxPixeles = 7680L * 4320;   // una imagen más grande que 8K no se guarda
    public static readonly List<Recorte> Items = new List<Recorte>();
    public static event Action Cambio;
    public static string Carpeta;   // las pruebas usan otra

    static string Dir { get { return Carpeta ?? Barra.Dir; } }
    static string Ruta { get { return Path.Combine(Dir, "portapapeles.txt"); } }
    static string CarpetaImagenes { get { return Path.Combine(Dir, "portapapeles"); } }
    public static string CarpetaRecientes { get { return Path.Combine(CarpetaImagenes, "recientes"); } }

    public static IEnumerable<Recorte> Fijos { get { return Items.Where(r => r.Fijo); } }
    public static IEnumerable<Recorte> Recientes { get { return Items.Where(r => !r.Fijo); } }

    static void Avisar() { var c = Cambio; if (c != null) c(); }

    // ---------------------------------------------------------------- la lista
    // Lo nuevo va arriba; si ya estaba, sube (y se queda fijo si lo estaba). Solo 10 recientes.
    public static void Agregar(Recorte r)
    {
        if (r == null || string.IsNullOrEmpty(r.Huella)) return;
        var antes = Items.FirstOrDefault(x => x.Huella == r.Huella);
        if (antes != null)
        {
            Items.Remove(antes);
            antes.Cuando = DateTime.Now;
            Items.Insert(0, antes);
        }
        else Items.Insert(0, r);
        if (Recortar() || r.Tipo == "imagen") Acomodar();
        Avisar();
    }

    // Devuelve true si entre lo que salió de la lista había una imagen (hay que borrar su archivo).
    static bool Recortar()
    {
        var sobran = Recientes.Skip(MaxRecientes).ToList();
        foreach (var x in sobran) Items.Remove(x);
        return sobran.Any(x => x.Tipo == "imagen");
    }

    public static bool Fijar(Recorte r, bool si)
    {
        if (r == null || r.Fijo == si) return true;
        if (si && Fijos.Count() >= MaxFijos) return false;
        r.Fijo = si;
        Recortar();
        Guardar();
        Avisar();
        return true;
    }

    public static void Quitar(Recorte r)
    {
        if (!Items.Remove(r)) return;
        if (r.Fijo) Guardar();
        else if (r.Tipo == "imagen") Acomodar();
        Avisar();
    }

    // Borra lo reciente; lo fijado se queda.
    public static void BorrarRecientes()
    {
        Items.RemoveAll(x => !x.Fijo);
        Acomodar();
        Avisar();
    }

    // ---------------------------------------------------------------- las imágenes, en disco
    static readonly HashSet<string> enCamino = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // PNG que un hilo aparte está escribiendo

    static string NombreDe(string huella) { return huella.Substring(7, 16).Replace('/', '_').Replace('+', '-') + ".png"; }

    // Cada imagen en su carpeta (las fijadas en portapapeles\, las recientes en portapapeles\recientes\)
    // y fuera los PNG que ya no son de nadie.
    static void Acomodar()
    {
        try
        {
            var usadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in Items)
            {
                if (r.Tipo != "imagen" || string.IsNullOrEmpty(r.Imagen)) continue;
                string donde = Path.Combine(r.Fijo ? CarpetaImagenes : CarpetaRecientes, Path.GetFileName(r.Imagen));
                if (!string.Equals(donde, r.Imagen, StringComparison.OrdinalIgnoreCase) && File.Exists(r.Imagen))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(donde));
                    if (File.Exists(donde)) File.Delete(donde);
                    File.Move(r.Imagen, donde);
                    r.Imagen = donde;
                }
                usadas.Add(r.Imagen);
            }
            foreach (var carpeta in new[] { CarpetaImagenes, CarpetaRecientes })
            {
                if (!Directory.Exists(carpeta)) continue;
                foreach (var f in Directory.GetFiles(carpeta, "*.png"))
                {
                    if (usadas.Contains(f)) continue;
                    lock (enCamino) if (enCamino.Contains(Path.GetFileName(f))) continue;
                    try { File.Delete(f); } catch { }
                }
            }
        }
        catch (Exception ex) { Barra.Log("portapapeles: no se pudieron acomodar las imágenes: " + ex.Message); }
    }

    // Al cerrar Lateral: lo reciente no se queda en el disco.
    public static void AlSalir()
    {
        try
        {
            if (!Directory.Exists(CarpetaRecientes)) return;
            foreach (var f in Directory.GetFiles(CarpetaRecientes, "*.png")) try { File.Delete(f); } catch { }
        }
        catch { }
    }

    // ---------------------------------------------------------------- hacer recortes
    public static string HuellaDe(string tipo, byte[] datos)
    {
        using (var sha = SHA256.Create()) return tipo + ":" + Convert.ToBase64String(sha.ComputeHash(datos));
    }

    public static Recorte DeTexto(string t)
    {
        if (string.IsNullOrEmpty(t) || t.Trim().Length == 0) return null;
        if (t.Length > MaxTexto) t = t.Substring(0, MaxTexto);
        return new Recorte { Tipo = "texto", Texto = t, Huella = HuellaDe("texto", Encoding.UTF8.GetBytes(t)) };
    }

    public static Recorte DeArchivos(string[] a)
    {
        if (a == null || a.Length == 0) return null;
        return new Recorte { Tipo = "archivos", Archivos = a, Huella = HuellaDe("archivos", Encoding.UTF8.GetBytes(string.Join("|", a).ToLowerInvariant())) };
    }

    // Todo de una vez, en el hilo que llama (las pruebas); al copiar de verdad lo pesado va aparte: ImagenAparte.
    public static Recorte DeImagen(BitmapSource img)
    {
        int w, h;
        var px = Pixeles(img, out w, out h);
        return px == null ? null : DePixeles(px, w, h, HuellaDe("imagen", px));
    }

    // Los píxeles de la imagen (BGRA). Hay que pedirlos en el hilo dueño de la imagen.
    static byte[] Pixeles(BitmapSource img, out int w, out int h)
    {
        w = h = 0;
        if (img == null || img.PixelWidth < 1 || img.PixelHeight < 1 || (long)img.PixelWidth * img.PixelHeight > MaxPixeles) return null;
        var bgra = img.Format == PixelFormats.Bgra32 ? img : new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
        w = bgra.PixelWidth; h = bgra.PixelHeight;
        var px = new byte[w * 4 * h];
        bgra.CopyPixels(px, w * 4, 0);
        return px;
    }

    // Lo pesado, en cualquier hilo: el PNG va directo al disco (a recientes) y solo queda la miniatura.
    // La huella va con los píxeles (el PNG puede salir distinto con la misma imagen).
    static Recorte DePixeles(byte[] px, int w, int h, string huella)
    {
        var completa = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        completa.Freeze();
        Directory.CreateDirectory(CarpetaRecientes);
        string ruta = Path.Combine(CarpetaRecientes, NombreDe(huella));
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(completa));
        using (var fs = new FileStream(ruta, FileMode.Create, FileAccess.Write, FileShare.None)) enc.Save(fs);
        return new Recorte { Tipo = "imagen", Imagen = ruta, Huella = huella, Mini = MiniDe(completa) };
    }

    // La miniatura (120 px de alto como mucho), en una copia suelta que no retiene la imagen grande.
    static ImageSource MiniDe(BitmapSource completa)
    {
        try
        {
            double s = Math.Min(1, 120.0 / completa.PixelHeight);
            if (completa.PixelWidth * s > 520) s = 520.0 / completa.PixelWidth;
            int w = Math.Max(1, (int)Math.Round(completa.PixelWidth * s)), h = Math.Max(1, (int)Math.Round(completa.PixelHeight * s));
            var chica = new TransformedBitmap(completa, new ScaleTransform(w / (double)completa.PixelWidth, h / (double)completa.PixelHeight));
            w = chica.PixelWidth; h = chica.PixelHeight;
            var px = new byte[w * 4 * h];
            chica.CopyPixels(px, w * 4, 0);
            var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
            b.Freeze();
            return b;
        }
        catch { return null; }
    }

    static ImageSource MiniDeArchivo(string ruta)
    {
        try
        {
            var bi = new BitmapImage();
            using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                bi.BeginInit();
                bi.StreamSource = fs;
                bi.DecodePixelHeight = 120;
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit();
            }
            bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    public static BitmapSource ImagenCompleta(Recorte r)
    {
        var bi = new BitmapImage();
        using (var fs = new FileStream(r.Imagen, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            bi.BeginInit();
            bi.StreamSource = fs;
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit();
        }
        bi.Freeze();
        return bi;
    }

    // Una imagen recién copiada: aquí solo se sacan sus píxeles; la huella, el PNG y la miniatura se hacen en un
    // hilo aparte de baja prioridad (una captura 4K tarda cerca de un segundo) y al terminar entra a la lista.
    static void ImagenAparte(BitmapSource img)
    {
        int w, h;
        byte[] px = Pixeles(img, out w, out h);
        if (px == null) return;
        string mio = propio;
        var conocidas = new HashSet<string>(Items.Select(x => x.Huella));
        var disp = Dispatcher.CurrentDispatcher;
        Topes.Ocupar();   // mientras se guarda, Lateral no está en reposo (en modo eficiencia tardaría más)
        var hilo = new Thread(() =>
        {
            string nombre = null;
            bool apartado = false;
            try
            {
                string huella = HuellaDe("imagen", px);
                if (huella == mio) { disp.BeginInvoke((Action)(() => { if (propio == mio) propio = null; })); return; }
                nombre = NombreDe(huella);
                lock (enCamino) { if (!enCamino.Add(nombre)) return; }   // esa misma imagen ya se está guardando
                apartado = true;
                // Si ya está en la lista solo sube: no hace falta volver a hacer el PNG.
                var r = conocidas.Contains(huella) ? new Recorte { Tipo = "imagen", Huella = huella } : DePixeles(px, w, h, huella);
                string n = nombre;
                disp.BeginInvoke((Action)(() =>
                {
                    lock (enCamino) enCamino.Remove(n);
                    if (r.Imagen == null && Items.All(x => x.Huella != r.Huella)) return;   // la quitaron mientras tanto
                    Agregar(r);
                    // Una captura de 4K son ~33 MB de píxeles que ya quedaron en el PNG: se devuelven a Windows.
                    if (r.Imagen != null) Barra.Despues(2000, Barra.Adelgazar);
                }));
                apartado = false;   // lo suelta el hilo de la interfaz
            }
            catch (Exception ex) { Barra.Log("portapapeles: no se pudo guardar la imagen: " + ex.Message); }
            finally { if (apartado) lock (enCamino) enCamino.Remove(nombre); Topes.Soltar(); }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
        hilo.Start();
    }

    // ---------------------------------------------------------------- leer y poner en el portapapeles de Windows
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string nombre);
    [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint formato);

    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();

    static string propio;       // la huella de lo que Lateral acaba de poner: no se vuelve a leer
    static uint seriePropia;    // el número de cambio del portapapeles que dejó Lateral al copiar
    static uint serieVista;     // el último número de cambio ya leído (Windows avisa varias veces por una sola copia)

    // Lo que hay ahora en el portapapeles, o null si no hay nada que guardar (o es privado).
    // Si es una imagen sale en "img": esa se termina de guardar en un hilo aparte.
    static Recorte LeerAhora(out BitmapSource img)
    {
        img = null;
        if (Privado()) return null;
        IDataObject d = null;
        for (int i = 0; i < 5 && d == null; i++)
        {
            try { d = Clipboard.GetDataObject(); }
            catch { Thread.Sleep(40); }   // otro programa lo tiene abierto: un momento
        }
        if (d == null) return null;
        try
        {
            if (d.GetDataPresent(DataFormats.FileDrop))
            {
                var a = d.GetData(DataFormats.FileDrop) as string[];
                if (a != null && a.Length > 0) return DeArchivos(a);
            }
            if (d.GetDataPresent(DataFormats.UnicodeText) || d.GetDataPresent(DataFormats.Text))
            {
                var t = (d.GetData(DataFormats.UnicodeText) ?? d.GetData(DataFormats.Text)) as string;
                var r = DeTexto(t);
                if (r != null) return r;
            }
            if (d.GetDataPresent(DataFormats.Bitmap) || Clipboard.ContainsImage()) img = Clipboard.GetImage();
        }
        catch { }
        return null;
    }

    // Los administradores de contraseñas (y Windows) marcan así lo que no debe ir al historial.
    static bool Privado()
    {
        try
        {
            if (IsClipboardFormatAvailable(RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing"))) return true;
            if (IsClipboardFormatAvailable(RegisterClipboardFormat("Clipboard Viewer Ignore"))) return true;
            if (IsClipboardFormatAvailable(RegisterClipboardFormat("CanIncludeInClipboardHistory")))
            {
                var o = Clipboard.GetData("CanIncludeInClipboardHistory") as MemoryStream;
                if (o != null && o.Length >= 4) { var b = o.ToArray(); if (BitConverter.ToInt32(b, 0) == 0) return true; }
            }
        }
        catch { }
        return false;
    }

    // Windows avisa que cambió el portapapeles.
    public static void AlCambiar()
    {
        uint serie = GetClipboardSequenceNumber();
        if (serie != 0)
        {
            if (serie == seriePropia) { propio = null; return; }   // es lo que Lateral acaba de copiar
            if (serie == serieVista) return;
            serieVista = serie;
        }
        BitmapSource img;
        var r = LeerAhora(out img);
        if (img != null) { ImagenAparte(img); return; }
        if (r == null) return;
        if (propio != null && r.Huella == propio) { propio = null; return; }
        Agregar(r);
    }

    // Lo vuelve a poner en el portapapeles (y sube a la punta de la lista).
    public static bool Copiar(Recorte r)
    {
        var d = new DataObject();
        if (r.Tipo == "texto") d.SetText(r.Texto);
        else if (r.Tipo == "imagen")
        {
            try { d.SetImage(ImagenCompleta(r)); }
            catch (Exception ex) { Barra.Log("portapapeles: no se pudo leer la imagen: " + ex.Message); return false; }
        }
        else
        {
            var sc = new StringCollection();
            sc.AddRange(r.Archivos);
            d.SetFileDropList(sc);
        }
        for (int i = 0; i < 5; i++)
        {
            try
            {
                propio = r.Huella;
                Clipboard.SetDataObject(d, true);
                seriePropia = GetClipboardSequenceNumber();
                if (Items.Remove(r)) { r.Cuando = DateTime.Now; Items.Insert(0, r); Avisar(); }
                return true;
            }
            catch { Thread.Sleep(40); }
        }
        propio = null;
        return false;
    }

    // ---------------------------------------------------------------- lo fijado, en disco
    // Una línea por recorte: tipo=dato. El texto va en Base64 (puede tener saltos de línea).
    public static void Guardar()
    {
        try
        {
            var lineas = new List<string> { "# Lateral: lo fijado del portapapeles de Cenit" };
            Acomodar();   // las imágenes fijadas pasan a su carpeta; las que ya no lo están, salen
            foreach (var r in Fijos)
            {
                if (r.Tipo == "texto") lineas.Add("texto=" + Convert.ToBase64String(Encoding.UTF8.GetBytes(r.Texto)));
                else if (r.Tipo == "archivos") lineas.Add("archivos=" + Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\n", r.Archivos))));
                else if (r.Tipo == "imagen" && !string.IsNullOrEmpty(r.Imagen) && File.Exists(r.Imagen))
                    lineas.Add("imagen=" + Path.GetFileName(r.Imagen) + "|" + r.Huella);
            }
            Archivo.Escribir(Ruta, lineas);
        }
        catch (Exception ex) { Barra.Log("portapapeles: no se pudo guardar: " + ex.Message); }
    }

    // Con "minisAparte" las miniaturas de las imágenes fijadas se leen en un hilo aparte (no frenan el arranque).
    public static void Cargar(bool minisAparte = false)
    {
        Items.Clear();
        foreach (var linea in Archivo.Leer(Ruta) ?? new string[0])
        {
            int i = linea.IndexOf('=');
            if (i <= 0 || linea.StartsWith("#")) continue;
            string tipo = linea.Substring(0, i), v = linea.Substring(i + 1);
            try
            {
                Recorte r = null;
                if (tipo == "texto") r = DeTexto(Encoding.UTF8.GetString(Convert.FromBase64String(v)));
                else if (tipo == "archivos") r = DeArchivos(Encoding.UTF8.GetString(Convert.FromBase64String(v)).Split('\n'));
                else if (tipo == "imagen")
                {
                    var p = v.Split('|');
                    string ruta = Path.Combine(CarpetaImagenes, Path.GetFileName(p[0]));
                    if (p.Length == 2 && File.Exists(ruta))
                        r = new Recorte { Tipo = "imagen", Imagen = ruta, Huella = p[1], Mini = minisAparte ? null : MiniDeArchivo(ruta) };
                }
                if (r != null && Items.All(x => x.Huella != r.Huella) && Items.Count < MaxFijos) { r.Fijo = true; Items.Add(r); }
            }
            catch { }
        }
        Acomodar();   // lo reciente no sobrevive a un reinicio: si quedó alguna de sus imágenes, se borra
        if (minisAparte) MinisAparte();
    }

    static void MinisAparte()
    {
        var faltan = Items.Where(x => x.Tipo == "imagen" && x.Mini == null && x.Imagen != null).Select(x => new KeyValuePair<Recorte, string>(x, x.Imagen)).ToList();
        if (faltan.Count == 0) return;
        var disp = Dispatcher.CurrentDispatcher;
        var hilo = new Thread(() =>
        {
            foreach (var kv in faltan)
            {
                var m = MiniDeArchivo(kv.Value);
                if (m == null) continue;
                var r = kv.Key;
                disp.BeginInvoke((Action)(() => { r.Mini = m; Avisar(); }));
            }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
        hilo.Start();
    }
}
