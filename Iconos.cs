// Íconos de las apps: se sacan UNA vez del archivo y se guardan como PNG en iconos\. Al arrancar, la barra solo lee
// esos PNG: no le pregunta nada a Windows (así arranca rápido aunque haya juegos en discos dormidos).
//   .lnk -> el ícono del acceso (Windows ya resuelve a qué apunta y su IconLocation)
//   .url -> su IconFile= (Steam trae un .ico, Epic el .exe del juego)
//   .png, .jpg, .ico -> la imagen tal cual (para "Cambiar ícono…")
//   lo demás -> IShellItemImageFactory a 256 px y, si falla, SHGetFileInfo
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Iconos
{
    public const int Lado = 256;

    // Saca el ícono de "fuente" y lo guarda en "carpeta". Regresa el nombre del PNG (o null si no hubo forma).
    // "clave" distingue íconos de la misma fuente para apps distintas (por defecto, la propia fuente).
    public static string Guardar(string fuente, string carpeta, string clave = null)
    {
        try
        {
            var bmp = Extraer(fuente);
            if (bmp == null) return null;
            Directory.CreateDirectory(carpeta);
            string nombre = Huella((clave ?? fuente) + "|" + fuente) + ".png";
            GuardarPng(bmp, Path.Combine(carpeta, nombre));
            return nombre;
        }
        catch { return null; }
    }

    // ¿El ícono es el que se sacó solo de "fuente" (y no uno elegido a mano)?
    public static bool Automatico(string fuente, string icono)
    {
        if (string.IsNullOrEmpty(icono)) return true;
        try { return string.Equals(icono, Huella(fuente + "|" + fuente) + ".png", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    public static void GuardarPng(BitmapSource bmp, string ruta)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        string tmp = ruta + ".tmp";
        using (var f = File.Create(tmp)) enc.Save(f);
        if (File.Exists(ruta)) File.Delete(ruta);
        File.Move(tmp, ruta);
    }

    static string Huella(string s)
    {
        using (var sha = SHA1.Create())
        {
            var h = sha.ComputeHash(Encoding.UTF8.GetBytes(s.ToLowerInvariant()));
            var sb = new StringBuilder();
            for (int i = 0; i < 6; i++) sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }
    }

    public static BitmapSource Extraer(string ruta)
    {
        if (string.IsNullOrEmpty(ruta)) return null;
        ruta = Environment.ExpandEnvironmentVariables(ruta);
        string ext = Path.GetExtension(ruta).ToLowerInvariant();
        BitmapSource b = null;
        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp") b = Imagen(ruta);
        else if (ext == ".ico") b = DeArchivo(ruta, 0);
        else if (ext == ".url")
        {
            int indice;
            string archivo = IconoDeUrl(ruta, out indice);
            if (archivo != null) b = DeArchivo(archivo, indice);
        }
        if (b == null && (File.Exists(ruta) || Directory.Exists(ruta))) b = DeShell(ruta) ?? DeShellInfo(ruta);
        else if (b == null && ruta.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) b = DeShell(ruta);   // apps de la Tienda (shell:AppsFolder\...)
        return b == null ? null : Recortar(b);
    }

    // [InternetShortcut] IconFile=C:\...\juego.ico  IconIndex=0
    static string IconoDeUrl(string ruta, out int indice)
    {
        indice = 0;
        string archivo = null;
        try
        {
            foreach (var l in File.ReadAllLines(ruta))
            {
                var t = l.Trim();
                if (t.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase)) archivo = Environment.ExpandEnvironmentVariables(t.Substring(9).Trim().Trim('"'));
                if (t.StartsWith("IconIndex=", StringComparison.OrdinalIgnoreCase)) int.TryParse(t.Substring(10).Trim(), out indice);
            }
        }
        catch { }
        return archivo != null && File.Exists(archivo) ? archivo : null;
    }

    static BitmapSource Imagen(string ruta)
    {
        try
        {
            var bi = new BitmapImage();
            using (var f = File.OpenRead(ruta))
            {
                bi.BeginInit();
                bi.StreamSource = f;
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit();
            }
            bi.Freeze();
            if (bi.PixelWidth <= Lado && bi.PixelHeight <= Lado) return bi;
            double k = (double)Lado / Math.Max(bi.PixelWidth, bi.PixelHeight);
            var t = new TransformedBitmap(bi, new ScaleTransform(k, k));
            t.Freeze();
            return t;
        }
        catch { return null; }
    }

    // ---------------------------------------------------------------- .ico, .exe y .dll con índice
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int PrivateExtractIcons(string archivo, int indice, int cx, int cy, IntPtr[] iconos, int[] ids, int n, int flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    static BitmapSource DeArchivo(string archivo, int indice)
    {
        var h = new IntPtr[1];
        var ids = new int[1];
        try
        {
            if (PrivateExtractIcons(archivo, indice, Lado, Lado, h, ids, 1, 0) <= 0 || h[0] == IntPtr.Zero) return null;
            var b = Imaging.CreateBitmapSourceFromHIcon(h[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            b.Freeze();
            return b;
        }
        catch { return null; }
        finally { if (h[0] != IntPtr.Zero) DestroyIcon(h[0]); }
    }

    // ---------------------------------------------------------------- IShellItemImageFactory (256 px)
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(TAMANO tam, int flags, out IntPtr hbm); }
    [StructLayout(LayoutKind.Sequential)] struct TAMANO { public int cx, cy; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string ruta, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public short bmPlanes, bmBitsPixel; public IntPtr bmBits; }
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint inicio, uint lineas, [Out] byte[] bits, ref BITMAPINFOHEADER bi, uint uso);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);

    // Para el panel de una carpeta: miniatura (las fotos se ven) o el ícono, al tamaño pedido.
    public static BitmapSource Miniatura(string ruta, int px)
    {
        try { return DeShell(ruta, Math.Max(16, px), 0 /* miniatura o ícono, ajustado */) ?? DeShellInfo(ruta); }
        catch { return null; }
    }

    public static BitmapSource DeShell(string ruta) { return DeShell(ruta, Lado, 0x4 | 0x1); }

    static BitmapSource DeShell(string ruta, int lado, int banderas)
    {
        IShellItemImageFactory f = null;
        IntPtr hbm = IntPtr.Zero;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(ruta, IntPtr.Zero, ref iid, out f) != 0 || f == null) return null;
            // 0x4 = solo el ícono (no una miniatura del contenido), 0x1 = acepta uno más grande.
            if (f.GetImage(new TAMANO { cx = lado, cy = lado }, banderas, out hbm) != 0 || hbm == IntPtr.Zero) return null;
            return DeHbitmap(hbm);
        }
        catch { return null; }
        finally
        {
            if (hbm != IntPtr.Zero) DeleteObject(hbm);
            if (f != null) Marshal.ReleaseComObject(f);
        }
    }

    // Copia los pixeles del HBITMAP (32 bits, alfa premultiplicado) de arriba hacia abajo.
    static BitmapSource DeHbitmap(IntPtr hbm)
    {
        BITMAP bm;
        if (GetObject(hbm, Marshal.SizeOf(typeof(BITMAP)), out bm) == 0 || bm.bmWidth <= 0 || bm.bmHeight <= 0) return null;
        int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
        var bi = new BITMAPINFOHEADER { biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER)), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        var px = new byte[w * h * 4];
        IntPtr dc = GetDC(IntPtr.Zero);
        try { if (GetDIBits(dc, hbm, 0, (uint)h, px, ref bi, 0) == 0) return null; }
        finally { ReleaseDC(IntPtr.Zero, dc); }
        bool conAlfa = false;
        for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) { conAlfa = true; break; }
        if (!conAlfa) for (int i = 3; i < px.Length; i += 4) px[i] = 255;   // íconos viejos sin canal alfa
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4);
        b.Freeze();
        return b;
    }

    // ---------------------------------------------------------------- SHGetFileInfo (32 px, el último recurso)
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO
    {
        public IntPtr hIcon; public int iIcon; public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string ruta, uint attr, ref SHFILEINFO fi, uint n, uint flags);

    static BitmapSource DeShellInfo(string ruta)
    {
        var fi = new SHFILEINFO();
        try
        {
            if (SHGetFileInfo(ruta, 0, ref fi, (uint)Marshal.SizeOf(fi), 0x100 /* ICON */) == IntPtr.Zero || fi.hIcon == IntPtr.Zero) return null;
            var b = Imaging.CreateBitmapSourceFromHIcon(fi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            b.Freeze();
            return b;
        }
        catch { return null; }
        finally { if (fi.hIcon != IntPtr.Zero) DestroyIcon(fi.hIcon); }
    }

    // ---------------------------------------------------------------- recorte
    // Muchos .exe solo traen un ícono de 32 o 48 px, y Windows lo entrega en medio de un cuadro vacío de 256.
    // Se recorta a lo que sí tiene dibujo y se centra en un cuadro, así todos se ven del mismo tamaño en la barra.
    public static BitmapSource Recortar(BitmapSource b)
    {
        if (b.Format != PixelFormats.Pbgra32 && b.Format != PixelFormats.Bgra32)
        {
            var c = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0);
            c.Freeze();
            b = c;
        }
        int w = b.PixelWidth, h = b.PixelHeight;
        var px = new byte[w * h * 4];
        b.CopyPixels(px, w * 4, 0);
        int x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[(y * w + x) * 4 + 3] > 8)
                {
                    if (x < x0) x0 = x; if (x > x1) x1 = x;
                    if (y < y0) y0 = y; if (y > y1) y1 = y;
                }
        if (x1 < 0) return null;   // todo transparente: no sirve
        int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
        int lado = Math.Max(bw, bh);
        lado += Math.Max(2, lado / 32) * 2;   // un pequeño margen
        if (lado >= w && lado >= h && w == h) return b;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
            dc.DrawImage(new CroppedBitmap(b, new Int32Rect(x0, y0, bw, bh)), new Rect((lado - bw) / 2, (lado - bh) / 2, bw, bh));
        var r = new RenderTargetBitmap(lado, lado, 96, 96, PixelFormats.Pbgra32);
        r.Render(dv);
        r.Freeze();
        return r;
    }

    // ---------------------------------------------------------------- para mostrar
    // Se decodifica al tamaño en pantalla (según los DPI), se congela y el archivo no queda abierto.
    // Una copia chica y suelta (no retiene la grande): para íconos que se guardan mucho rato y se ven pequeños.
    public static BitmapSource Achicar(BitmapSource b, int px)
    {
        if (b == null || (b.PixelWidth <= px && b.PixelHeight <= px)) return b;
        double k = (double)px / Math.Max(b.PixelWidth, b.PixelHeight);
        var t = new TransformedBitmap(b, new ScaleTransform(k, k));
        var bgra = new FormatConvertedBitmap(t, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight;
        var datos = new byte[w * 4 * h];
        bgra.CopyPixels(datos, w * 4, 0);
        var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, datos, w * 4);
        r.Freeze();
        return r;
    }

    public static BitmapSource Cargar(string ruta, int px)
    {
        try
        {
            if (string.IsNullOrEmpty(ruta) || !File.Exists(ruta)) return null;
            var bi = new BitmapImage();
            using (var f = File.OpenRead(ruta))
            {
                bi.BeginInit();
                bi.StreamSource = f;
                bi.DecodePixelWidth = Math.Max(16, px);
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit();
            }
            bi.Freeze();
            return bi;
        }
        catch { return null; }
    }
}
