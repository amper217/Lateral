// Lo que hace la barra más allá de abrir apps:
//   - un atajo de teclado para mostrarla u ocultarla;
//   - un puntito junto a las apps que están abiertas (y el clic trae su ventana);
//   - accesos especiales (escritorio, bloquear, apagar, reiniciar, Terminal, Configuración);
//   - pilas: varias apps en un solo ícono que se abre como el panel de una carpeta;
//   - ocultar la barra de tareas de Windows mientras Lateral está abierta.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// ======================================================================= accesos .lnk
static class Accesos
{
    static object Shell() { return Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); }

    public static string Destino(string lnk)
    {
        try
        {
            if (!File.Exists(lnk)) return null;
            var sh = Shell();
            var a = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            return a.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, a, null) as string;
        }
        catch { return null; }
    }

    public static void Crear(string lnk, string destino)
    {
        var sh = Shell();
        var a = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        var t = a.GetType();
        t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, a, new object[] { destino });
        string d = Directory.Exists(destino) ? destino : System.IO.Path.GetDirectoryName(destino);
        if (!string.IsNullOrEmpty(d)) t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, a, new object[] { d });
        t.InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
    }

    // La dirección de un acceso de internet (.url): la línea URL= de su sección [InternetShortcut]. null si no es .url.
    public static string UrlDe(string ruta)
    {
        try
        {
            if (!ruta.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || !File.Exists(ruta)) return null;
            bool seccion = false;
            foreach (var l0 in File.ReadAllLines(ruta))
            {
                string l = l0.Trim();
                if (l.StartsWith("[")) { seccion = string.Equals(l, "[InternetShortcut]", StringComparison.OrdinalIgnoreCase); continue; }
                if (seccion && l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                {
                    string u = l.Substring(4).Trim();
                    return u.Length > 0 ? u : null;
                }
            }
        }
        catch { }
        return null;
    }

    // Un nombre de archivo que no choque con otro de la carpeta.
    public static string Libre(string carpeta, string nombre, string ext)
    {
        foreach (var c in System.IO.Path.GetInvalidFileNameChars()) nombre = nombre.Replace(c, ' ');
        nombre = nombre.Trim();
        if (nombre.Length == 0) nombre = "app";
        string r = System.IO.Path.Combine(carpeta, nombre + ext);
        for (int i = 2; File.Exists(r) || Directory.Exists(r); i++) r = System.IO.Path.Combine(carpeta, nombre + " " + i + ext);
        return r;
    }
}

// ======================================================================= ventanas abiertas
static class Ventanas
{
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int modo);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int tam);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acceso, bool heredar, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder sb, ref int tam);

    static readonly Dictionary<string, string> exeDe = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    // Las ventanas de apps abiertas, por programa (ruta del .exe en minúsculas).
    public static Dictionary<string, List<IntPtr>> Abiertas()
    {
        var r = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
        var rutas = new Dictionary<uint, string>();
        uint yo = (uint)Process.GetCurrentProcess().Id;
        EnumWindows((h, l) =>
        {
            try
            {
                if (!IsWindowVisible(h) || GetWindow(h, 4 /* GW_OWNER */) != IntPtr.Zero || GetWindowTextLength(h) == 0) return true;
                long ex = GetWindowLongPtr(h, -20).ToInt64();
                if ((ex & 0x80 /* TOOLWINDOW */) != 0) return true;
                int oculta;
                if (DwmGetWindowAttribute(h, 14 /* CLOAKED */, out oculta, 4) == 0 && oculta != 0) return true;
                var cls = new StringBuilder(32);
                Win.GetClassName(h, cls, 32);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;   // el escritorio y la barra de tareas
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == yo) return true;
                string ruta;
                if (!rutas.TryGetValue(pid, out ruta)) { ruta = RutaDe(pid); rutas[pid] = ruta; }
                // Las apps de la Tienda como la Calculadora o Configuración se muestran dentro de ApplicationFrameHost:
                // se busca la app de verdad que va adentro.
                if (ruta != null && ruta.EndsWith("\\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) ruta = DelMarco(h, pid);
                if (ruta == null) return true;
                List<IntPtr> l2;
                if (!r.TryGetValue(ruta, out l2)) { l2 = new List<IntPtr>(); r[ruta] = l2; }
                l2.Add(h);
            }
            catch { }
            return true;
        }, IntPtr.Zero);
        return r;
    }

    // ---------------------------------------------------------------- apps de la Tienda dentro de un marco
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr padre, EnumProc f, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr proceso, ref uint largo, StringBuilder id);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropiedades ps);
    [StructLayout(LayoutKind.Sequential)] struct LLAVE { public Guid fmtid; public int pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct VALOR { [FieldOffset(0)] public short vt; [FieldOffset(8)] public IntPtr p; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref VALOR v);
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropiedades
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int GetAt(uint i, out LLAVE k);
        [PreserveSig] int GetValue(ref LLAVE k, out VALOR v);
    }

    // El identificador de app de la Tienda (shell:AppsFolder\...) de cada programa que se encontró así.
    public static readonly Dictionary<string, string> AumidDe = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, string> exeDeAumid = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    static string DelMarco(IntPtr marco, uint pidMarco)
    {
        // Abierta: la ventana de la app va adentro del marco y es de otro proceso.
        uint hijo = 0;
        EnumChildWindows(marco, (c, l) =>
        {
            uint p;
            GetWindowThreadProcessId(c, out p);
            if (p != 0 && p != pidMarco) { hijo = p; return false; }
            return true;
        }, IntPtr.Zero);
        if (hijo != 0)
        {
            string exe = RutaDe(hijo);
            if (exe != null && !AumidDe.ContainsKey(exe)) { string a = AumidDeProceso(hijo); if (a != null) AumidDe[exe] = a; }
            return exe;
        }
        // Minimizada: Windows la saca del marco; el marco todavía dice de qué app es.
        string aumid = AumidDeVentana(marco);
        if (aumid == null) return null;
        string r;
        if (!exeDeAumid.TryGetValue(aumid, out r)) { r = Paquetes.ExeDe(aumid); exeDeAumid[aumid] = r; }
        if (r != null) AumidDe[r] = aumid;
        return r;
    }

    static string AumidDeProceso(uint pid)
    {
        IntPtr h = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            uint largo = 256;
            var sb = new StringBuilder((int)largo);
            return GetApplicationUserModelId(h, ref largo, sb) == 0 ? sb.ToString() : null;
        }
        finally { CloseHandle(h); }
    }

    static string AumidDeVentana(IntPtr h)
    {
        try
        {
            var iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
            IPropiedades ps;
            if (SHGetPropertyStoreForWindow(h, ref iid, out ps) != 0 || ps == null) return null;
            try
            {
                var k = new LLAVE { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };   // PKEY_AppUserModel_ID
                VALOR v;
                if (ps.GetValue(ref k, out v) != 0) return null;
                string s = v.vt == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(v.p) : null;
                PropVariantClear(ref v);
                return string.IsNullOrEmpty(s) ? null : s;
            }
            finally { Marshal.ReleaseComObject(ps); }
        }
        catch { return null; }
    }

    static string RutaDe(uint pid)
    {
        IntPtr h = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int tam = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref tam) ? sb.ToString() : null;
        }
        finally { CloseHandle(h); }
    }

    // El .exe que abre una app de la barra (sigue los accesos .lnk). null si no es un programa (o es el Explorador).
    public static string ExeDe(Elemento e)
    {
        if (e == null || e.Separador || e.Ruta.StartsWith("lateral:")) return null;
        if (e.Suelta != null) return e.Suelta;
        string ruta = Environment.ExpandEnvironmentVariables(e.Ruta);
        string exe;
        if (exeDe.TryGetValue(ruta, out exe)) return exe;
        exe = null;
        try
        {
            string ext = System.IO.Path.GetExtension(ruta).ToLowerInvariant();
            if (ext == ".exe") exe = ruta;
            else if (ext == ".lnk") { var d = Accesos.Destino(ruta); if (d != null && d.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe = d; }
            else if (ruta.StartsWith(@"shell:AppsFolder\", StringComparison.OrdinalIgnoreCase)) exe = Paquetes.ExeDe(ruta.Substring(17));
            if (exe != null && string.Equals(System.IO.Path.GetFileName(exe), "explorer.exe", StringComparison.OrdinalIgnoreCase)) exe = null;
            if (exe != null) exe = System.IO.Path.GetFullPath(exe);
        }
        catch { exe = null; }
        exeDe[ruta] = exe;
        return exe;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);

    // El menú Inicio, la búsqueda, los ajustes rápidos o las notificaciones: con un juego en pantalla completa
    // las barras vuelven mientras estén abiertos, como la barra de tareas de Windows.
    public static bool EsMenuDeWindows(IntPtr h)
    {
        if (h == IntPtr.Zero) return false;
        var cls = new System.Text.StringBuilder(64);
        Win.GetClassName(h, cls, 64);
        return EsMenuDeWindows(cls.ToString(), RutaDeVentana(h));
    }

    public static bool EsMenuDeWindows(string clase, string exe)
    {
        if (clase == "Shell_TrayWnd" || clase == "Shell_SecondaryTrayWnd" || clase == "XamlExplorerHostIslandWindow"
            || clase == "TopLevelWindowForOverflowXamlIsland" || clase == "NotifyIconOverflowWindow") return true;
        string n = string.IsNullOrEmpty(exe) ? "" : System.IO.Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
        return n == "startmenuexperiencehost" || n == "searchhost" || n == "searchapp" || n == "shellexperiencehost" || n == "shellhost";
    }

    public static string RutaDeVentana(IntPtr h)
    {
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        return pid == 0 ? null : RutaDe(pid);
    }

    public static string Titulo(IntPtr h)
    {
        var sb = new StringBuilder(Math.Max(1, GetWindowTextLength(h) + 1));
        GetWindowText(h, sb, sb.Capacity);
        return sb.ToString();
    }
    public static bool Minimizada(IntPtr h) { return IsIconic(h); }
    public static bool Existe(IntPtr h) { return IsWindow(h); }
    // Le pide que se cierre, como la ✕ de su ventana (la app puede preguntar si guardar).
    public static void Cerrar(IntPtr h) { PostMessage(h, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero); }

    // Termina a la fuerza todos los procesos de ese .exe, como "Finalizar tarea" del Administrador de tareas
    // (no pregunta si guardar). Nunca el Explorador ni la propia barra. Devuelve cuántos terminó.
    public static int Finalizar(string exe)
    {
        if (string.IsNullOrEmpty(exe)) return 0;
        string n = System.IO.Path.GetFileName(exe).ToLowerInvariant();
        if (n == "explorer.exe" || n == "applicationframehost.exe") return 0;
        int yo = Process.GetCurrentProcess().Id, r = 0;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == yo || p.Id <= 4) continue;
                if (!string.Equals(RutaDe((uint)p.Id), exe, StringComparison.OrdinalIgnoreCase)) continue;
                p.Kill();
                r++;
            }
            catch { }
            finally { p.Dispose(); }
        }
        return r;
    }
    // Programas que se actualizan solos con Squirrel (Discord, Slack, GitHub Desktop): el acceso abre un lanzador
    // (Discord\\Discord.exe o Discord\\Update.exe), pero la ventana es de Discord\\app-1.0.9272\\Discord.exe.
    // Sin esto la barra no ve que ya está abierto y, en vez de traer la ventana, lo vuelve a lanzar.
    public static bool MismaApp(string fija, string corriendo)
    {
        if (string.IsNullOrEmpty(fija) || string.IsNullOrEmpty(corriendo)) return false;
        if (string.Equals(fija, corriendo, StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            string dirApp = System.IO.Path.GetDirectoryName(corriendo);
            if (string.IsNullOrEmpty(dirApp) || !System.IO.Path.GetFileName(dirApp).StartsWith("app-", StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.Equals(System.IO.Path.GetDirectoryName(dirApp), System.IO.Path.GetDirectoryName(fija), StringComparison.OrdinalIgnoreCase)) return false;
            string nf = System.IO.Path.GetFileName(fija);
            return nf.Equals(System.IO.Path.GetFileName(corriendo), StringComparison.OrdinalIgnoreCase) || nf.Equals("Update.exe", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr proceso, uint acceso, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr token, int clase, out int valor, int largo, out int devuelto);

    // ¿La ventana del frente es de un programa abierto como administrador (el Administrador de tareas, por ejemplo)?
    // Windows no deja que un programa normal le mande teclas: Win+N o Win+A no harían nada.
    public static bool AlFrenteEsAdmin()
    {
        IntPtr h = GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        if (pid == 0 || pid == (uint)Process.GetCurrentProcess().Id) return false;
        IntPtr p = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, pid);
        if (p == IntPtr.Zero) return true;   // ni eso deja ver: va más arriba que Lateral
        IntPtr t = IntPtr.Zero;
        try
        {
            if (!OpenProcessToken(p, 8 /* TOKEN_QUERY */, out t)) return true;
            int elevado, n;
            return GetTokenInformation(t, 20 /* TokenElevation */, out elevado, 4, out n) && elevado != 0;
        }
        catch { return false; }
        finally { if (t != IntPtr.Zero) CloseHandle(t); CloseHandle(p); }
    }

    public static void Activar(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9 /* RESTORE */);
        SetForegroundWindow(h);
    }

    // Trae la ventana; si ya estaba enfrente, la minimiza (como la barra de tareas).
    public static void Traer(List<IntPtr> ventanas)
    {
        if (ventanas == null || ventanas.Count == 0) return;
        var frente = GetForegroundWindow();
        IntPtr h = ventanas[0];
        int i = ventanas.IndexOf(frente);
        if (i >= 0)
        {
            // Con varias ventanas, pasa a la siguiente; con una sola, la minimiza.
            if (ventanas.Count == 1) { ShowWindow(frente, 6 /* MINIMIZE */); return; }
            h = ventanas[(i + 1) % ventanas.Count];
        }
        if (IsIconic(h)) ShowWindow(h, 9 /* RESTORE */);
        SetForegroundWindow(h);
    }

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr tras, int x, int y, int w, int alto, uint banderas);

    // Trae UNA ventana al frente, sin las vueltas de Traer (ni minimiza ni pasa a la siguiente).
    // En medio de un arrastre desde otro programa Windows no deja activar ventanas ajenas: entonces se sube
    // en el orden de las ventanas, que basta para soltarle algo encima.
    public static void AlFrente(IntPtr h, bool activar)
    {
        if (h == IntPtr.Zero) return;
        if (IsIconic(h)) ShowWindow(h, activar ? 9 /* RESTORE */ : 4 /* SHOWNOACTIVATE */);
        if (activar) SetForegroundWindow(h);
        if (activar && GetForegroundWindow() == h) return;
        if ((GetWindowLongPtr(h, -20).ToInt64() & 8) != 0) return;   // ya está «siempre encima»: no hay que tocarla
        const uint SinMoverNiActivar = 0x1 | 0x2 | 0x10;
        SetWindowPos(h, (IntPtr)(-1), 0, 0, 0, 0, SinMoverNiActivar);   // encima de todas...
        SetWindowPos(h, (IntPtr)(-2), 0, 0, 0, 0, SinMoverNiActivar);   // ...y deja de ser «siempre encima»: queda la primera de las normales
    }
}

// ======================================================================= apps de la Tienda
// Una app de la Tienda (shell:AppsFolder\Familia!App, como WhatsApp o Claude) es un .exe dentro de su paquete:
// se busca la carpeta del paquete y su AppxManifest.xml dice cuál, para reconocer sus ventanas abiertas.
static class Paquetes
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackagesByPackageFamily(string familia, ref uint cuantos, IntPtr[] nombres, ref uint largo, IntPtr buffer);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackagePathByFullName(string nombre, ref uint largo, StringBuilder ruta);

    public static string ExeDe(string aumid)
    {
        int i = aumid.IndexOf('!');
        if (i <= 0 || i == aumid.Length - 1) return null;
        string familia = aumid.Substring(0, i), app = aumid.Substring(i + 1);
        try
        {
            foreach (var carpeta in CarpetasDe(familia))
            {
                string exe = ExeDelManifiesto(carpeta, app);
                if (exe != null) return exe;
            }
        }
        catch { }
        return null;
    }

    // Las carpetas instaladas de una familia de paquetes (normalmente una: la versión actual).
    static List<string> CarpetasDe(string familia)
    {
        var res = new List<string>();
        uint n = 0, largo = 0;
        GetPackagesByPackageFamily(familia, ref n, null, ref largo, IntPtr.Zero);
        if (n == 0 || largo == 0) return res;
        var nombres = new IntPtr[n];
        IntPtr buf = Marshal.AllocHGlobal((int)largo * 2);
        try
        {
            if (GetPackagesByPackageFamily(familia, ref n, nombres, ref largo, buf) != 0) return res;
            for (int k = 0; k < n; k++)
            {
                string completo = Marshal.PtrToStringUni(nombres[k]);
                uint l2 = 0;
                GetPackagePathByFullName(completo, ref l2, null);
                if (l2 == 0) continue;
                var sb = new StringBuilder((int)l2);
                if (GetPackagePathByFullName(completo, ref l2, sb) == 0) res.Add(sb.ToString());
            }
        }
        finally { Marshal.FreeHGlobal(buf); }
        return res;
    }

    // Una ruta dentro de C:\Program Files\WindowsApps\<paquete>\… lleva la versión de la app en el nombre de la
    // carpeta, así que deja de existir cuando la app se actualiza (le pasó a Claude). La convierte en
    // shell:AppsFolder\Familia!App, que no cambia. Devuelve null si no es de la Tienda o no se encuentra la app.
    public static string Estable(string ruta)
    {
        if (string.IsNullOrEmpty(ruta)) return null;
        int i = ruta.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase);
        if (i < 0) return null;
        string resto = ruta.Substring(i + @"\WindowsApps\".Length);
        int barra = resto.IndexOf('\\');
        if (barra <= 0) return null;
        string completo = resto.Substring(0, barra), rel = resto.Substring(barra + 1);
        string familia = FamiliaDe(completo);
        if (familia == null) return null;
        try
        {
            foreach (var carpeta in CarpetasDe(familia))
            {
                string id = AppDelManifiesto(carpeta, rel);
                if (id != null) return @"shell:AppsFolder\" + familia + "!" + id;
            }
        }
        catch { }
        return null;
    }

    // "Claude_18.35363.2.0_x64__pzs8sxrjxfjjc" -> "Claude_pzs8sxrjxfjjc" (nombre + editor, sin versión ni arquitectura).
    public static string FamiliaDe(string nombreCompleto)
    {
        int g = nombreCompleto.IndexOf('_'), h = nombreCompleto.LastIndexOf("__", StringComparison.Ordinal);
        if (g <= 0 || h <= g || h + 2 >= nombreCompleto.Length) return null;
        return nombreCompleto.Substring(0, g) + "_" + nombreCompleto.Substring(h + 2);
    }

    // El Id de la app del manifiesto cuyo Executable es "rel" (la ruta del .exe dentro del paquete).
    static string AppDelManifiesto(string carpeta, string rel)
    {
        string manifiesto = System.IO.Path.Combine(carpeta, "AppxManifest.xml");
        if (!File.Exists(manifiesto)) return null;
        var doc = new System.Xml.XmlDocument();
        doc.Load(manifiesto);
        string buscado = rel.Replace('/', '\\').TrimStart('\\');
        foreach (System.Xml.XmlElement a in doc.GetElementsByTagName("*"))
        {
            if (a.LocalName != "Application") continue;
            string exe = a.GetAttribute("Executable").Replace('/', '\\').TrimStart('\\');
            if (exe.Length > 0 && string.Equals(exe, buscado, StringComparison.OrdinalIgnoreCase)) return a.GetAttribute("Id");
        }
        return null;
    }

    static string ExeDelManifiesto(string carpeta, string app)
    {
        string manifiesto = System.IO.Path.Combine(carpeta, "AppxManifest.xml");
        if (!File.Exists(manifiesto)) return null;
        var doc = new System.Xml.XmlDocument();
        doc.Load(manifiesto);
        foreach (System.Xml.XmlElement a in doc.GetElementsByTagName("*"))
        {
            if (a.LocalName != "Application" || a.GetAttribute("Id") != app) continue;
            string rel = a.GetAttribute("Executable");
            if (string.IsNullOrEmpty(rel)) return null;
            string exe = System.IO.Path.GetFullPath(System.IO.Path.Combine(carpeta, rel));
            return File.Exists(exe) ? exe : null;
        }
        return null;
    }
}

// ======================================================================= accesos especiales
static class Especial
{
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    // Pulsa la tecla Windows (sola o con otra): abre el menú Inicio o la búsqueda como lo hace el teclado,
    // aunque la barra de tareas esté escondida.
    // Un panel de Windows (notificaciones con Win+N, ajustes rápidos con Win+A). Con una ventana de administrador
    // al frente Windows ignora las teclas simuladas: entonces se abre por su dirección.
    public static void Panel(byte tecla, string direccion)
    {
        if (Ventanas.AlFrenteEsAdmin())
            try { Process.Start(new ProcessStartInfo(direccion) { UseShellExecute = true }); return; } catch { }
        TeclaWindows(tecla);
    }

    public static void TeclaWindows(byte otra)
    {
        const byte LWIN = 0x5B; const uint ARRIBA = 2;
        keybd_event(LWIN, 0, 0, UIntPtr.Zero);
        if (otra != 0) { keybd_event(otra, 0, 0, UIntPtr.Zero); keybd_event(otra, 0, ARRIBA, UIntPtr.Zero); }
        keybd_event(LWIN, 0, ARRIBA, UIntPtr.Zero);
    }

    public static void Hacer(string ruta, Window dueño)
    {
        try
        {
            switch (ruta)
            {
                case "lateral:escritorio":
                    var t = Type.GetTypeFromProgID("Shell.Application");
                    var o = Activator.CreateInstance(t);
                    t.InvokeMember("ToggleDesktop", BindingFlags.InvokeMethod, null, o, null);
                    break;
                case "lateral:inicio": TeclaWindows(0); break;
                case "lateral:buscar": TeclaWindows(0x53 /* S */); break;
                case "lateral:bloquear": LockWorkStation(); break;
                case "lateral:apagar":
                    if (MessageBox.Show(T.X("¿Apagar la computadora ahora?", "Shut down the computer now?"), "Lateral", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                        Process.Start(new ProcessStartInfo("shutdown.exe", "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
                    break;
                case "lateral:reiniciar":
                    if (MessageBox.Show(T.X("¿Reiniciar la computadora ahora?", "Restart the computer now?"), "Lateral", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                        Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0") { CreateNoWindow = true, UseShellExecute = false });
                    break;
                case "lateral:configuracion": Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true }); break;
                case "lateral:terminal":
                    try { Process.Start(new ProcessStartInfo("wt.exe") { UseShellExecute = true }); }
                    catch { Process.Start(new ProcessStartInfo(Lista.RutaPowerShell) { UseShellExecute = true }); }   // sin Terminal, PowerShell
                    break;
            }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Lateral"); }
    }

    public static string Glifo(string ruta)
    {
        switch (ruta)
        {
            case "lateral:escritorio": return "";
            case "lateral:bloquear": return "";
            case "lateral:apagar": return "";
            case "lateral:reiniciar": return "";
            case "lateral:configuracion": return "";
            case "lateral:terminal": return "";
            case "lateral:buscar": return "\uE721";
            default: return "";
        }
    }

    // Un cuadro en punta con el símbolo en blanco; apagar en rojo y reiniciar en naranja.
    public static ImageSource Dibujo(string ruta, Color acento)
    {
        if (ruta == "lateral:apagar") acento = Color.FromRgb(0xE8, 0x47, 0x5A);
        else if (ruta == "lateral:inicio") acento = Color.FromRgb(0x1E, 0x88, 0xF0);
        else if (ruta == "lateral:reiniciar") acento = Color.FromRgb(0xFF, 0x9F, 0x0A);
        else
        {
            double l = (0.299 * acento.R + 0.587 * acento.G + 0.114 * acento.B) / 255;
            if (l > 0.92 || l < 0.18) acento = Color.FromRgb(0x5A, 0x6B, 0xFF);
        }
        Func<Color, double, Color> hacia = (c, t) => Color.FromRgb((byte)(acento.R + (c.R - acento.R) * t), (byte)(acento.G + (c.G - acento.G) * t), (byte)(acento.B + (c.B - acento.B) * t));
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            var forma = Estilos.Chaflan(5, 5, 54, 54, 13, 5);
            dc.DrawGeometry(new LinearGradientBrush(hacia(Colors.White, 0.22), hacia(Colors.Black, 0.25), 90), new Pen(new SolidColorBrush(hacia(Colors.Black, 0.35)), 0.8), forma);
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)), 1.2), new Point(18.5, 6.2), new Point(53, 6.2));
            if (ruta == "lateral:inicio")
            {
                // El logo de Windows: cuatro cuadros blancos con una rendija entre ellos.
                for (int i = 0; i < 4; i++)
                    dc.DrawRoundedRectangle(Brushes.White, null, new Rect(20 + (i % 2) * 12.6, 20 + (i / 2) * 12.6, 11.4, 11.4), 1.2, 1.2);
            }
            else
            {
                var ft = new FormattedText(Glifo(ruta), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe MDL2 Assets"), 28, Brushes.White, 1.0);
                dc.DrawText(ft, new Point(32 - ft.Width / 2, 32 - ft.Height / 2));
            }
        }
        var di = new DrawingImage(g);
        di.Freeze();
        return di;
    }

    // Una pila: un cuadro en punta con hasta cuatro de sus íconos adentro.
    public static ImageSource Pila(Color acento, List<ImageSource> iconos)
    {
        double l = (0.299 * acento.R + 0.587 * acento.G + 0.114 * acento.B) / 255;
        if (l > 0.92 || l < 0.18) acento = Color.FromRgb(0x5A, 0x6B, 0xFF);
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            var forma = Estilos.Chaflan(3, 3, 58, 58, 13, 5);
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(0x55, acento.R, acento.G, acento.B)), new Pen(new SolidColorBrush(Color.FromArgb(0xD0, acento.R, acento.G, acento.B)), 1.6), forma);
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(11 + (i % 2) * 22, 11 + (i / 2) * 22, 20, 20);
                if (iconos != null && i < iconos.Count && iconos[i] != null) dc.DrawImage(iconos[i], r);
                else dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF)), null, new Rect(r.X + 3, r.Y + 3, 14, 14), 3, 3);
            }
        }
        var di = new DrawingImage(g);
        di.Freeze();
        return di;
    }
}

// ======================================================================= la barra de tareas de Windows
// Como hace un dock: se pone en "ocultar automáticamente" (libera el espacio) y además se vuelve invisible y
// transparente al mouse. Al salir se devuelve como estaba (se guarda en barra-de-tareas.txt por si Lateral se cierra mal).
static class BarraDeTareas
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string clase, string nombre);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr despues, string clase, string nombre);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint color, byte alfa, uint banderas);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint color, out byte alfa, out uint banderas);
    [StructLayout(LayoutKind.Sequential)]
    struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public Win.RECT rc; public IntPtr lParam; }
    [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);

    const long Fantasma = 0x80000 /* LAYERED */ | 0x20 /* TRANSPARENT */;
    static string Archivo { get { return System.IO.Path.Combine(Barra.Dir, "barra-de-tareas.txt"); } }

    public static List<IntPtr> Todas()
    {
        var l = new List<IntPtr>();
        var p = FindWindow("Shell_TrayWnd", null);
        if (p != IntPtr.Zero) l.Add(p);
        IntPtr h = IntPtr.Zero;
        while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) l.Add(h);
        return l;
    }

    static APPBARDATA Datos()
    {
        var d = new APPBARDATA();
        d.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        var t = Todas();
        d.hWnd = t.Count > 0 ? t[0] : IntPtr.Zero;
        return d;
    }

    static bool Autoocultar
    {
        get { var d = Datos(); return (SHAppBarMessage(4 /* ABM_GETSTATE */, ref d).ToUInt64() & 1) != 0; }
        set { var d = Datos(); d.lParam = new IntPtr(value ? 1 : 0); SHAppBarMessage(10 /* ABM_SETSTATE */, ref d); }
    }

    // ¿El cambio ni siquiera llegó? (algunos entornos no dejan tocar ventanas de otro proceso)
    public static bool SinCambios(IntPtr h) { return (GetWindowLongPtr(h, -20).ToInt64() & 0x80000) == 0; }

    public static bool EsFantasma(IntPtr h)
    {
        if ((GetWindowLongPtr(h, -20).ToInt64() & Fantasma) != Fantasma) return false;
        uint c, f; byte a;
        return GetLayeredWindowAttributes(h, out c, out a, out f) && a == 0 && (f & 2) != 0;
    }

    public static bool Fantasmear(IntPtr h, bool si)
    {
        long ex = GetWindowLongPtr(h, -20).ToInt64();
        if (si)
        {
            SetWindowLongPtr(h, -20, new IntPtr(ex | Fantasma));
            if (!SetLayeredWindowAttributes(h, 0, 0, 2 /* LWA_ALPHA */)) return false;
        }
        else if ((ex & Fantasma) != 0)
        {
            SetLayeredWindowAttributes(h, 0, 255, 2);
            SetWindowLongPtr(h, -20, new IntPtr(ex & ~Fantasma));
        }
        return !si || EsFantasma(h);
    }

    public static bool Escondida
    {
        get
        {
            var t = Todas();
            if (t.Count == 0) return true;
            foreach (var h in t) if (!EsFantasma(h)) return false;
            return Autoocultar;
        }
    }

    // Se puede llamar seguido: si el Explorador la volvió a mostrar, la esconde otra vez.
    public static void Esconder()
    {
        if (Escondida) return;
        var t = Todas();
        if (t.Count == 0) return;
        if (!File.Exists(Archivo))
        {
            try { File.WriteAllText(Archivo, Autoocultar ? "1" : "0"); }
            catch { return; }   // sin poder guardarla, no se esconde: no se podría devolver
        }
        if (!Autoocultar) Autoocultar = true;
        foreach (var h in t) if (!EsFantasma(h)) Fantasmear(h, true);
    }

    public static void Devolver()
    {
        if (!File.Exists(Archivo)) return;   // Lateral no la escondió
        foreach (var h in Todas()) Fantasmear(h, false);
        try
        {
            Autoocultar = File.ReadAllText(Archivo).Trim() == "1";
            File.Delete(Archivo);
        }
        catch { }
    }
}

partial class Barra
{
    // ---------------------------------------------------------------- atajo de teclado
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    const int IdAtajo = 0x4C41;   // "LA"
    bool atajoPuesto;
    public static string AtajoError;   // por qué no se pudo registrar (para Ajustes)

    public static readonly string[] Atajos = { "nada", "ctrl+alt+l", "win+alt+l", "ctrl+alt+espacio", "ctrl+shift+espacio" };
    public static string NombreAtajo(string a)
    {
        switch (a)
        {
            case "ctrl+alt+l": return "Ctrl + Alt + L";
            case "win+alt+l": return "Win + Alt + L";
            case "ctrl+alt+espacio": return T.X("Ctrl + Alt + Espacio", "Ctrl + Alt + Space");
            case "ctrl+shift+espacio": return T.X("Ctrl + Shift + Espacio", "Ctrl + Shift + Space");
            default: return T.X("Ninguno", "None");
        }
    }

    // Solo la barra 1 lo registra; muestra u oculta todas.
    public void RegistrarAtajo()
    {
        if (hwnd == IntPtr.Zero || Cfg.Numero != 1) return;
        if (atajoPuesto) { UnregisterHotKey(hwnd, IdAtajo); atajoPuesto = false; }
        AtajoError = null;
        uint mods = 0x4000 /* NOREPEAT */, vk = 0;
        switch (Cfg.Atajo)
        {
            case "ctrl+alt+l": mods |= 2 | 1; vk = 0x4C; break;
            case "win+alt+l": mods |= 8 | 1; vk = 0x4C; break;
            case "ctrl+alt+espacio": mods |= 2 | 1; vk = 0x20; break;
            case "ctrl+shift+espacio": mods |= 2 | 4; vk = 0x20; break;
            default: return;
        }
        atajoPuesto = RegisterHotKey(hwnd, IdAtajo, mods, vk);
        if (!atajoPuesto) AtajoError = T.X("Otra app ya usa esa combinación: elige otra.", "Another app already uses that shortcut: pick another one.");
    }

    void QuitarAtajo() { if (atajoPuesto && hwnd != IntPtr.Zero) UnregisterHotKey(hwnd, IdAtajo); atajoPuesto = false; }

    // Si alguna está escondida, salen todas; si todas están a la vista, se esconden.
    public static void AlternarTodas()
    {
        bool alguna = false;
        foreach (var x in Todas) if (!x.abierta || x.franja) alguna = true;
        foreach (var x in Todas.ToArray())
        {
            if (alguna) x.Mostrar(true);
            else { x.tMostrar.Stop(); x.Esconder(true); }
        }
    }

    // ---------------------------------------------------------------- apps abiertas
    static Dictionary<string, List<IntPtr>> abiertas = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
    static readonly List<string> ordenAbiertas = new List<string>();   // en el orden en que se abrieron (las nuevas al final)
    static string firmaAbiertas = "";
    static DispatcherTimer tAbiertas;
    readonly List<KeyValuePair<Elemento, FrameworkElement>> puntos = new List<KeyValuePair<Elemento, FrameworkElement>>();

    // Windows avisa cuando se abre, se cierra o pasa al frente una ventana (lo mismo que escucha su barra de tareas):
    // con eso los puntos y las apps abiertas se ponen al día al momento, sin recorrer todas las ventanas cada 1.5 s.
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr h);
    static int msgVentanas;
    static IntPtr ventanaDeAvisos;
    static DispatcherTimer tPronto, tLuego;

    void SeguirAbiertas()
    {
        if (ventanaDeAvisos == IntPtr.Zero && hwnd != IntPtr.Zero)
        {
            try
            {
                if (msgVentanas == 0) msgVentanas = Win.RegisterWindowMessage("SHELLHOOK");
                if (msgVentanas != 0 && RegisterShellHookWindow(hwnd)) ventanaDeAvisos = hwnd;
                else Log("ventanas: sin avisos de Windows, se revisan cada 1.5 s");
            }
            catch (Exception ex) { Log("ventanas: sin avisos de Windows (" + ex.Message + ")"); }
        }
        if (tAbiertas == null)
        {
            tAbiertas = new DispatcherTimer();
            tAbiertas.Tick += (s, e) => RevisarAbiertas();
            // Una ventana que aparece un poco después de abrirse (o cambia de título) se alcanza con un segundo vistazo.
            tPronto = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            tPronto.Tick += (s, e) => { tPronto.Stop(); RevisarAbiertas(); };
            tLuego = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            tLuego.Tick += (s, e) => { tLuego.Stop(); RevisarAbiertas(); };
            RevisarAbiertas();
        }
        // Con avisos queda un repaso cada 10 s por si alguno se pierde; sin ellos, como antes.
        tAbiertas.Interval = TimeSpan.FromMilliseconds(ventanaDeAvisos != IntPtr.Zero ? 10000 : 1500);
        tAbiertas.Start();
    }

    // La barra que recibía los avisos se cerró: los toma otra, o se vuelve a revisar cada 1.5 s.
    void DejarAbiertas()
    {
        if (ventanaDeAvisos != hwnd || hwnd == IntPtr.Zero) return;
        try { DeregisterShellHookWindow(hwnd); } catch { }
        ventanaDeAvisos = IntPtr.Zero;
        foreach (var x in Todas) if (x != this && x.hwnd != IntPtr.Zero && !x.FueraDePantalla) { x.SeguirAbiertas(); return; }
        if (tAbiertas != null) tAbiertas.Interval = TimeSpan.FromMilliseconds(1500);
    }

    // ¿Es un aviso de ventana abierta (1), cerrada (2), al frente (4, o 0x8004 en pantalla completa) o cambiada por otra (13)?
    public static bool AvisoDeVentana(int codigo)
    {
        int c = codigo & 0x7FFF;
        return c == 1 || c == 2 || c == 4 || c == 13;
    }

    static void AlAvisarVentana(int codigo)
    {
        if (tPronto == null) return;
        // Al frente (4): rara vez cambia qué apps hay abiertas; basta la revisión de después (alcanza a las ventanas
        // que se muestran tarde). Abierta, cerrada o cambiada: las dos.
        if ((codigo & 0x7FFF) != 4) { tPronto.Stop(); tPronto.Start(); }
        tLuego.Stop(); tLuego.Start();
    }

    public static void RevisarAbiertas()
    {
        bool alguna = false;
        foreach (var x in Todas) if (x.Cfg.Indicador || x.Cfg.Abiertas) alguna = true;
        if (!alguna) return;
        Dictionary<string, List<IntPtr>> nuevas;
        try { nuevas = Ventanas.Abiertas(); } catch { return; }
        var claves = new List<string>(nuevas.Keys);
        claves.Sort(StringComparer.OrdinalIgnoreCase);
        abiertas = nuevas;
        ordenAbiertas.RemoveAll(k => !nuevas.ContainsKey(k));
        foreach (var k in nuevas.Keys) if (!ordenAbiertas.Contains(k)) ordenAbiertas.Add(k);
        string firma = string.Join("|", claves);
        if (firma == firmaAbiertas) return;
        firmaAbiertas = firma;
        foreach (var x in Todas.ToArray())
        {
            if (x.Cfg.Abiertas && string.Join("|", x.ExesSueltas()) != x.firmaSueltas)
            {
                // Cambiaron las apps sueltas: se rehace la barra, salvo si estás moviendo algo o en un menú (se reintenta).
                if (x.arrastrando || x.menuAbierto || x.SelectorAbierto) firmaAbiertas = "";
                else x.Aplicar();
            }
            else x.PintarPuntos();
        }
    }

    // ---------------------------------------------------------------- apps abiertas que no están fijadas
    string firmaSueltas = "";
    readonly Dictionary<string, Elemento> sueltas = new Dictionary<string, Elemento>(StringComparer.OrdinalIgnoreCase);

    // Los programas abiertos que no tienen ícono en esta barra, en el orden en que se abrieron.
    List<string> ExesSueltas()
    {
        var r = new List<string>();
        if (!Cfg.Abiertas || vista) return r;
        var fijas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in Apps.Items) { var x = Ventanas.ExeDe(e); if (x != null) fijas.Add(x); }
        foreach (var k in ordenAbiertas)
        {
            if (fijas.Contains(k) || !abiertas.ContainsKey(k)) continue;
            bool fija = false;
            foreach (var f in fijas) if (Ventanas.MismaApp(f, k)) { fija = true; break; }
            if (fija) continue;
            string n = System.IO.Path.GetFileName(k).ToLowerInvariant();
            // Las apps de la Tienda viven dentro de ApplicationFrameHost (no tiene ícono propio); lo demás es de Windows.
            if (n == "applicationframehost.exe" || n == "textinputhost.exe" || Ventanas.EsMenuDeWindows("", k)) continue;   // por si no se halló la app del marco
            r.Add(k);
        }
        return r;
    }

    List<Elemento> Sueltas()
    {
        var r = new List<Elemento>();
        var exes = ExesSueltas();
        firmaSueltas = string.Join("|", exes);
        foreach (var exe in exes)
        {
            Elemento e;
            if (!sueltas.TryGetValue(exe, out e))
            {
                string nombre = null, aumid;
                List<IntPtr> vs;
                if (Ventanas.AumidDe.TryGetValue(exe, out aumid))
                {
                    // App de la Tienda: su ícono y su nombre como en el menú Inicio (el título de su ventana).
                    string ruta = @"shell:AppsFolder\" + aumid;
                    if (abiertas.TryGetValue(exe, out vs) && vs.Count > 0) nombre = Ventanas.Titulo(vs[0]);
                    if (string.IsNullOrWhiteSpace(nombre)) nombre = System.IO.Path.GetFileNameWithoutExtension(exe);
                    e = new Elemento { Nombre = nombre.Trim(), Ruta = ruta, Suelta = exe, Icono = Iconos.Guardar(ruta, Apps.CarpetaIconos) ?? Iconos.Guardar(exe, Apps.CarpetaIconos) ?? "" };
                }
                else
                {
                    try { nombre = FileVersionInfo.GetVersionInfo(exe).FileDescription; } catch { }
                    if (string.IsNullOrWhiteSpace(nombre)) nombre = System.IO.Path.GetFileNameWithoutExtension(exe);
                    e = new Elemento { Nombre = nombre.Trim(), Ruta = exe, Suelta = exe, Icono = Iconos.Guardar(exe, Apps.CarpetaIconos) ?? "" };
                }
                sueltas[exe] = e;
            }
            r.Add(e);
        }
        return r;
    }

    // La rayita que separa las apps fijas de las abiertas.
    FrameworkElement DivisionSueltas()
    {
        var linea = new Border { Height = 2, Margin = new Thickness(8, 0, 8, 0), Background = Pal.Separador, Opacity = Pal.Brillo ? 0.55 : 1, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border { Height = 16, Background = Casi, Child = linea };
        NuevoEfecto(b, false);
        return b;
    }

    void MenuSuelta(Elemento e)
    {
        var ops = new List<KeyValuePair<string, Action>>();
        ops.Add(Op(T.X("Fijar en la barra", "Pin to bar"), () =>
        {
            // Se fija con el mismo nombre e ícono que tenía (las de la Tienda, por su shell:AppsFolder).
            Apps.Agregar(new Elemento { Nombre = e.Nombre, Ruta = e.Ruta, Icono = e.Icono }, Apps.Items.Count);
            GuardarApps();
            Aplicar();
        }));
        OpsAbierta(e, ops);
        Menu(ops);
    }

    // Si la app tiene ventanas abiertas: cerrarlas o finalizar su proceso.
    void OpsAbierta(Elemento e, List<KeyValuePair<string, Action>> ops)
    {
        var l = VentanasDe(e);
        var exe = Ventanas.ExeDe(e);
        if (l == null || exe == null) return;
        ops.Add(Op(null, null));
        ops.Add(Op(l.Count > 1 ? T.X("Cerrar todas sus ventanas", "Close all its windows") : T.X("Cerrar ventana", "Close window"), () =>
        {
            foreach (var h in l.ToArray()) Ventanas.Cerrar(h);
            PedirEsconder();
        }));
        ops.Add(Op(T.X("Finalizar proceso", "End task"), () =>
        {
            Barra.Log("finalizar proceso: " + System.IO.Path.GetFileName(exe) + " (" + Ventanas.Finalizar(exe) + ")");
            PedirEsconder();
        }));
    }

    static List<IntPtr> VentanasDe(Elemento e)
    {
        var exe = Ventanas.ExeDe(e);
        if (exe == null) return null;
        List<IntPtr> l;
        if (abiertas.TryGetValue(exe, out l)) return l;
        foreach (var kv in abiertas) if (Ventanas.MismaApp(exe, kv.Key)) return kv.Value;   // Discord y otros con lanzador
        return null;
    }

    void PintarPuntos()
    {
        foreach (var kv in puntos) kv.Value.Visibility = Cfg.Indicador && VentanasDe(kv.Key) != null ? Visibility.Visible : Visibility.Collapsed;
    }

    // El puntito va del lado de la orilla de la pantalla.
    FrameworkElement Punto(Elemento e, int t)
    {
        bool afuera = Cfg.Lado == "derecha" || Cfg.Lado == "arriba";
        var p = new Ellipse
        {
            Width = 5, Height = 5, Fill = Pal.Texto, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = afuera ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Margin = afuera ? new Thickness(0, 0, -6, 0) : new Thickness(-6, 0, 0, 0),
            Visibility = Cfg.Indicador && VentanasDe(e) != null ? Visibility.Visible : Visibility.Collapsed
        };
        puntos.Add(new KeyValuePair<Elemento, FrameworkElement>(e, p));
        return p;
    }

    // Abrir una app que ya está abierta: trae su ventana (si así se eligió).
    bool TraerSiAbierta(Elemento e, bool admin)
    {
        if (admin || Cfg.AlClic != "traer") return false;
        var l = VentanasDe(e);
        if (l == null) return false;
        Ventanas.Traer(l);
        PedirEsconder();
        return true;
    }

    // ---------------------------------------------------------------- animación al abrir
    void AnimarAbrir(FrameworkElement b, Efecto ef)
    {
        switch (Cfg.Animacion)
        {
            case "rebote":
                if (Cfg.Zoom) { ef.S.ScaleX *= 0.82; ef.S.ScaleY = ef.S.ScaleX; ActivarEfecto(); }
                else
                {
                    var a = new DoubleAnimation(0.8, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut } };
                    Timeline.SetDesiredFrameRate(a, 60);
                    ef.S.BeginAnimation(ScaleTransform.ScaleXProperty, a);
                    ef.S.BeginAnimation(ScaleTransform.ScaleYProperty, a);
                }
                break;
            case "brillo":
                var c = new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(450)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                Timeline.SetDesiredFrameRate(c, 60);
                b.BeginAnimation(UIElement.OpacityProperty, c);
                break;
        }
    }

    // ---------------------------------------------------------------- pilas
    string CarpetaPilas { get { return System.IO.Path.Combine(Apps.Dir, Cfg.Numero <= 1 ? "pilas" : "pilas" + Cfg.Numero); } }

    public bool EsPila(Elemento e)
    {
        if (!EsCarpeta(e)) return false;
        string r = System.IO.Path.GetFullPath(RutaReal(e)).TrimEnd('\\') + "\\";
        return r.StartsWith(System.IO.Path.GetFullPath(CarpetaPilas).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    }

    public Elemento NuevaPila(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return null;
        Directory.CreateDirectory(CarpetaPilas);
        string dir = Accesos.Libre(CarpetaPilas, nombre.Trim(), "");
        Directory.CreateDirectory(dir);
        var e = new Elemento { Nombre = nombre.Trim(), Ruta = dir };
        Apps.Agregar(e, Apps.Items.Count);
        GuardarApps();
        Aplicar();
        return e;
    }

    void PedirNuevaPila()
    {
        menuAbierto = true;
        try { PedirNuevaPila2(); } finally { menuAbierto = false; PedirEsconder(); }
    }

    void PedirNuevaPila2()
    {
        string n = Pedir.Texto(T.X("Nueva pila", "New stack"), T.X("¿Cómo se llama la pila? Luego suelta apps sobre ella.", "Name the stack. Then drop apps on it."), T.X("Pila", "Stack"));
        if (n != null) NuevaPila(n);
    }

    // Agrega archivos a una pila: crea un acceso a cada uno (los .lnk y .url se copian tal cual).
    public int AgregarAPila(Elemento pila, IEnumerable<string> rutas)
    {
        string dir = RutaReal(pila);
        int n = 0;
        foreach (var r0 in rutas)
        {
            try
            {
                string r = Environment.ExpandEnvironmentVariables(r0).TrimEnd('\\');
                if (r.Length == 2 && r[1] == ':') r += "\\";
                string ext = System.IO.Path.GetExtension(r).ToLowerInvariant();
                string nombre = Directory.Exists(r) ? System.IO.Path.GetFileName(r.TrimEnd('\\')) : System.IO.Path.GetFileNameWithoutExtension(r);
                if (string.IsNullOrEmpty(nombre)) nombre = r.Substring(0, 1);
                if (ext == ".lnk" || ext == ".url") File.Copy(r, Accesos.Libre(dir, nombre, ext));
                else Accesos.Crear(Accesos.Libre(dir, nombre, ".lnk"), r);
                n++;
            }
            catch (Exception ex) { Log("error: no pude agregar " + r0 + " a la pila: " + ex.Message); }
        }
        Aplicar();
        return n;
    }

    // Mueve una app de la barra a una pila.
    void MoverAPila(Elemento e, Elemento pila)
    {
        if (AgregarAPila(pila, new[] { e.Ruta }) > 0) Quitar(e);
    }

    // Los primeros íconos de la pila, para su dibujo.
    List<ImageSource> IconosDePila(Elemento pila, int px)
    {
        var l = new List<ImageSource>();
        try
        {
            var archivos = new List<string>(Directory.GetFileSystemEntries(RutaReal(pila)));
            archivos.Sort(StringComparer.CurrentCultureIgnoreCase);
            foreach (var f in archivos)
            {
                if (l.Count >= 4) break;
                if ((File.GetAttributes(f) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                l.Add(global::Iconos.Miniatura(f, px));
            }
        }
        catch { }
        return l;
    }
}
