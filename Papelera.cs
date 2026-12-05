// La Papelera de reciclaje en la barra: se abre con clic, se vacía con clic derecho (Windows pide confirmar)
// y su dibujo cambia cuando tiene algo.
using System;
using System.Runtime.InteropServices;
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

    // Vacía la papelera; Windows muestra su propio aviso para confirmar.
    public static void Vaciar(IntPtr ventana)
    {
        try { SHEmptyRecycleBin(ventana, null, 0); } catch { }
    }
}

partial class Barra
{
    void RevisarPapelera()
    {
        if (papeleraImg == null) return;
        bool llena = Papelera.Llena();
        if (llena == papeleraLlena) return;
        papeleraLlena = llena;
        papeleraImg.Source = Estilos.Papelera(Pal.Acento, llena);
    }
}
