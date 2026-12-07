// El portapapeles en Cenit: guarda lo último que copias (texto, imágenes o archivos), hasta 10, y lo que fijes
// se queda aunque copies más cosas o reinicies. Lo reciente vive solo en memoria (como Win+V); lo fijado se guarda
// en portapapeles.txt (y las imágenes en la carpeta portapapeles\) junto al .exe. No guarda lo que los
// administradores de contraseñas marcan como privado.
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

class Recorte
{
    public string Tipo;          // texto, imagen, archivos
    public string Texto;
    public string[] Archivos;
    public byte[] Png;           // la imagen completa, en PNG (pesa mucho menos que los píxeles)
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
    public static readonly List<Recorte> Items = new List<Recorte>();
    public static event Action Cambio;
    public static string Carpeta;   // las pruebas usan otra

    static string Dir { get { return Carpeta ?? Barra.Dir; } }
    static string Ruta { get { return Path.Combine(Dir, "portapapeles.txt"); } }
    static string CarpetaImagenes { get { return Path.Combine(Dir, "portapapeles"); } }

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
        Recortar();
        Avisar();
    }

    static void Recortar()
    {
        var sobran = Recientes.Skip(MaxRecientes).ToList();
        foreach (var x in sobran) Items.Remove(x);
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
        Avisar();
    }

    // Borra lo reciente; lo fijado se queda.
    public static void BorrarRecientes()
    {
        Items.RemoveAll(x => !x.Fijo);
        Avisar();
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

    public static Recorte DeImagen(BitmapSource img)
    {
        if (img == null || img.PixelWidth < 1 || img.PixelHeight < 1) return null;
        // La huella va con los píxeles (el PNG puede salir distinto con la misma imagen).
        var bgra = img.Format == PixelFormats.Bgra32 ? img : new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
        int stride = bgra.PixelWidth * 4;
        var px = new byte[stride * bgra.PixelHeight];
        bgra.CopyPixels(px, stride, 0);
        byte[] png;
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bgra));
        using (var ms = new MemoryStream()) { enc.Save(ms); png = ms.ToArray(); }
        return DePng(png, HuellaDe("imagen", px));
    }

    static Recorte DePng(byte[] png, string huella)
    {
        var r = new Recorte { Tipo = "imagen", Png = png, Huella = huella };
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.StreamSource = new MemoryStream(png);
            bi.DecodePixelHeight = 120;
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit();
            bi.Freeze();
            r.Mini = bi;
        }
        catch { }
        return r;
    }

    public static BitmapSource ImagenCompleta(Recorte r)
    {
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.StreamSource = new MemoryStream(r.Png);
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.EndInit();
        bi.Freeze();
        return bi;
    }

    // ---------------------------------------------------------------- leer y poner en el portapapeles de Windows
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string nombre);
    [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint formato);

    static string propio;   // la huella de lo que Lateral acaba de poner: no se vuelve a leer

    // Lo que hay ahora en el portapapeles, o null si no hay nada que guardar (o es privado).
    public static Recorte LeerAhora()
    {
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
            if (d.GetDataPresent(DataFormats.Bitmap) || Clipboard.ContainsImage())
                return DeImagen(Clipboard.GetImage());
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
        var r = LeerAhora();
        if (r == null) return;
        if (propio != null && r.Huella == propio) { propio = null; return; }
        Agregar(r);
    }

    // Lo vuelve a poner en el portapapeles (y sube a la punta de la lista).
    public static bool Copiar(Recorte r)
    {
        var d = new DataObject();
        if (r.Tipo == "texto") d.SetText(r.Texto);
        else if (r.Tipo == "imagen") d.SetImage(ImagenCompleta(r));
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
            var usadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in Fijos)
            {
                if (r.Tipo == "texto") lineas.Add("texto=" + Convert.ToBase64String(Encoding.UTF8.GetBytes(r.Texto)));
                else if (r.Tipo == "archivos") lineas.Add("archivos=" + Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\n", r.Archivos))));
                else if (r.Tipo == "imagen")
                {
                    string nombre = r.Huella.Substring(7, 16).Replace('/', '_').Replace('+', '-') + ".png";
                    Directory.CreateDirectory(CarpetaImagenes);
                    string ruta = Path.Combine(CarpetaImagenes, nombre);
                    if (!File.Exists(ruta)) File.WriteAllBytes(ruta, r.Png);
                    usadas.Add(nombre);
                    lineas.Add("imagen=" + nombre + "|" + r.Huella);
                }
            }
            Archivo.Escribir(Ruta, lineas);
            // Las imágenes que ya no están fijadas se borran.
            if (Directory.Exists(CarpetaImagenes))
                foreach (var f in Directory.GetFiles(CarpetaImagenes, "*.png"))
                    if (!usadas.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch { }
        }
        catch (Exception ex) { Barra.Log("portapapeles: no se pudo guardar: " + ex.Message); }
    }

    public static void Cargar()
    {
        Items.Clear();
        var l = Archivo.Leer(Ruta);
        if (l == null) return;
        foreach (var linea in l)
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
                    if (p.Length == 2 && File.Exists(ruta)) r = DePng(File.ReadAllBytes(ruta), p[1]);
                }
                if (r != null && Items.All(x => x.Huella != r.Huella) && Items.Count < MaxFijos) { r.Fijo = true; Items.Add(r); }
            }
            catch { }
        }
    }
}
