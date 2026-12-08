// La Papelera de reciclaje en la barra: se abre con clic, se vacía con clic derecho (Windows pide confirmar)
// y su dibujo cambia cuando tiene algo.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Controls;

static class Papelera
{
    [StructLayout(LayoutKind.Sequential)]
    struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHQueryRecycleBin(string pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, int dwFlags);

    // Cuántas cosas tiene (de todas las unidades); -1 si no se pudo saber.
    public static long Elementos()
    {
        try
        {
            var i = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
            return SHQueryRecycleBin(null, ref i) == 0 ? i.i64NumItems : -1;
        }
        catch { return -1; }
    }

    public static bool Llena() { return Elementos() > 0; }

    // La fecha de la carpeta de la papelera de cada disco ($Recycle.Bin\<tu usuario>): cambia al tirar o vaciar algo.
    // Leerla cuesta unos 0.1 ms; preguntarle a Windows cuántas cosas tiene, unos 11 ms (recorre todos los discos).
    // Solo discos fijos: uno de red o un lector sin tarjeta podrían tardar o pedir el disco.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetDriveType(string raiz);
    static string usuario;
    public static string Firma()
    {
        try
        {
            if (usuario == null) usuario = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
            var sb = new StringBuilder();
            foreach (var d in Directory.GetLogicalDrives())
            {
                if (GetDriveType(d) != 3 /* DRIVE_FIXED */) continue;
                sb.Append(d).Append(Directory.GetLastWriteTimeUtc(d + "$Recycle.Bin\\" + usuario).Ticks).Append(';');
            }
            return sb.ToString();
        }
        catch { return null; }
    }

    // Vacía la papelera; Windows muestra su propio aviso para confirmar.
    public static void Vaciar(IntPtr ventana)
    {
        try { SHEmptyRecycleBin(ventana, null, 0); } catch { }
    }
}

partial class Barra
{
    string firmaPapelera;
    int vueltasPapelera;

    // Cada 5 s con la barra a la vista: solo pregunta de verdad si la carpeta de la papelera cambió
    // (y una vez por minuto igual, por si algún disco no avisa).
    void RevisarPapelera()
    {
        if (papeleraImg == null) return;
        string f = Papelera.Firma();
        if (f != null && f == firmaPapelera && ++vueltasPapelera % 12 != 0) return;
        firmaPapelera = f;
        bool llena = Papelera.Llena();
        if (llena == papeleraLlena) return;
        papeleraLlena = llena;
        papeleraImg.Source = Estilos.Papelera(Pal.Acento, llena);
    }
}
