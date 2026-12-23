// Instalador de Lateral: un solo archivo (Lateral-Setup.exe) que trae adentro el zip del
// Release (recurso "paquete.zip"). Doble clic > Instalar: copia Lateral a tu usuario (sin permisos de administrador),
// crea los accesos del menú Inicio y del inicio de Windows, la registra en "Agregar o quitar programas" y la abre.
// Si ya estaba instalada, la actualiza en su misma carpeta sin tocar tus apps ni tus ajustes.
// Con /desinstalar (el acceso de "Agregar o quitar programas") la quita.
//   /probar <carpeta>   instala (o desinstala, con /desinstalar) ahí, sin accesos ni registro, y sale con 0 si salió bien
//   /vista <png>        dibuja la ventana en un PNG sin mostrarla
// Se compila con empaquetar.ps1 (C# 5 + WPF, el csc de .NET Framework que ya trae Windows).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalador de Lateral")]
[assembly: AssemblyProduct("Lateral")]
[assembly: AssemblyDescription("Instala Lateral, la barra lateral de apps para Windows")]

class Instalador : Window
{
    const string Clave = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Lateral";
    static readonly Color Claro = Color.FromRgb(0xC4, 0xCA, 0xDA), Rojo = Color.FromRgb(0xFF, 0x80, 0x80), Verde = Color.FromRgb(0x7D, 0xF0, 0xA8);
    static readonly Color[] Arcoiris = { Color.FromRgb(0xFF, 0x2D, 0x55), Color.FromRgb(0xFF, 0x9F, 0x0A), Color.FromRgb(0xFF, 0xE6, 0x20),
        Color.FromRgb(0x30, 0xE0, 0x6A), Color.FromRgb(0x20, 0xD5, 0xFF), Color.FromRgb(0x5A, 0x6B, 0xFF), Color.FromRgb(0xC0, 0x3B, 0xFF) };
    static readonly FontFamily Fuente = new FontFamily("Segoe UI");
    static readonly bool Ingles = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es";
    static string X(string es, string en) { return Ingles ? en : es; }

    readonly bool desinstalar, prueba;   // prueba: sin accesos, registro ni abrir Lateral (para las pruebas automáticas)
    readonly string dir;
    readonly StackPanel cuerpo = new StackPanel();
    readonly TextBlock estado;
    readonly CheckBox opcion;
    readonly Border boton;
    readonly TextBlock botonTexto;
    bool terminado, ocupado, actualiza;

    [STAThread]
    static int Main(string[] args)
    {
        bool des = false; string probar = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("/desinstalar", StringComparison.OrdinalIgnoreCase)) des = true;
            if (args[i].Equals("/probar", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) probar = args[i + 1];
        }
        if (args.Length == 2 && args[0].Equals("/vista", StringComparison.OrdinalIgnoreCase))
        {
            var v = new Instalador(false, Path.Combine(Path.GetTempPath(), "lateral_vista_" + Guid.NewGuid()), true);
            var c = (FrameworkElement)v.Content; v.Content = null;
            var b = new Border { Background = v.Background, Child = c };
            b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); b.Arrange(new Rect(b.DesiredSize)); b.UpdateLayout();
            var r = new RenderTargetBitmap((int)Math.Ceiling(b.ActualWidth), (int)Math.Ceiling(b.ActualHeight), 96, 96, PixelFormats.Pbgra32); r.Render(b);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(r));
            using (var fs = File.Create(args[1])) enc.Save(fs);
            return 0;
        }
        if (probar != null)
        {
            var w = new Instalador(des, probar, true);
            try { if (des) w.Quitar(true); else w.Instalar(true); return 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
        }
        return new Application().Run(new Instalador(des, null, false));
    }

    Instalador(bool desinstalar, string carpeta, bool prueba)
    {
        this.desinstalar = desinstalar; this.prueba = prueba;
        dir = carpeta != null ? Path.GetFullPath(carpeta) : desinstalar ? CarpetaDeEsteExe() : Destino();
        Title = desinstalar ? X("Desinstalar Lateral", "Uninstall Lateral") : X("Instalar Lateral", "Install Lateral");
        ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new LinearGradientBrush(Color.FromRgb(0x1E, 0x22, 0x2E), Color.FromRgb(0x0D, 0x0F, 0x15), 90);
        cuerpo.Margin = new Thickness(32, 24, 32, 24); cuerpo.Width = 380;
        Content = cuerpo;

        var ico = IconoDelPaquete();
        if (ico != null)
        {
            var img = new Image { Source = ico, Width = 88, Height = 88, Margin = new Thickness(0, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            cuerpo.Children.Add(img);
            try { Icon = ico; } catch { }
        }
        var titulo = Texto("Lateral", 34, Colors.White, true);
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i < Arcoiris.Length; i++) g.GradientStops.Add(new GradientStop(Arcoiris[i], i / (double)(Arcoiris.Length - 1)));
        titulo.Foreground = g;
        cuerpo.Children.Add(titulo);
        cuerpo.Children.Add(Texto(X("Tu barra lateral de apps y juegos", "Your side bar for apps and games"), 13, Claro, false));

        bool yaEsta = File.Exists(Path.Combine(dir, "Lateral.exe"));
        actualiza = yaEsta;
        cuerpo.Children.Add(Espacio(18));
        if (desinstalar)
        {
            cuerpo.Children.Add(Texto(X("Se quita del menú Inicio, del inicio de Windows y de tu computadora.", "It's removed from the Start menu, from Windows startup and from your computer."), 12.5, Colors.White, false));
            opcion = Casilla(X("Borrar también mis apps y ajustes", "Also delete my apps and settings"), false);
        }
        else
        {
            cuerpo.Children.Add(Texto(yaEsta ? X("Ya la tienes: se actualiza y tus apps se conservan.", "You already have it: it updates and keeps your apps.")
                : X("Se instala en tu usuario. No necesita permisos de administrador.", "It installs for your user. No administrator rights needed."), 12.5, Colors.White, false));
            opcion = Casilla(X("Abrirla al prender la computadora", "Open it when the computer starts"), !InicioApagado());
        }
        cuerpo.Children.Add(opcion);
        botonTexto = new TextBlock
        {
            Text = desinstalar ? X("Desinstalar", "Uninstall") : yaEsta ? X("Actualizar", "Update") : X("Instalar", "Install"),
            FontFamily = Fuente, FontWeight = FontWeights.SemiBold, FontSize = 17, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center
        };
        boton = new Border
        {
            Child = botonTexto, Background = new SolidColorBrush(Color.FromRgb(0x5A, 0x6B, 0xFF)), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(40, 9, 40, 9), Margin = new Thickness(0, 18, 0, 10), HorizontalAlignment = HorizontalAlignment.Center, Cursor = Cursors.Hand
        };
        boton.MouseEnter += (s, e) => boton.Background = new SolidColorBrush(Color.FromRgb(0x6E, 0x82, 0xFF));
        boton.MouseLeave += (s, e) => boton.Background = new SolidColorBrush(Color.FromRgb(0x5A, 0x6B, 0xFF));
        boton.MouseLeftButtonUp += (s, e) => { if (ocupado || !boton.IsEnabled) return; if (terminado) Close(); else Empezar(); };
        KeyDown += (s, e) => { if (e.Key == Key.Enter && !ocupado && boton.IsEnabled) { if (terminado) Close(); else Empezar(); } };
        cuerpo.Children.Add(boton);
        estado = Texto("", 12, Claro, false);
        cuerpo.Children.Add(estado);
        if (desinstalar && Path.GetFileName(dir) == "") { estado.Text = X("No encontré la carpeta de Lateral.", "Couldn't find Lateral's folder."); Habilitar(false); }
        if (EsCodigoFuente(dir)) { estado.Text = X("Esta carpeta tiene el código de Lateral: aquí se usan los scripts, no el instalador.", "This folder has Lateral's source code: use the scripts here, not the installer."); Habilitar(!desinstalar); }
    }

    void Habilitar(bool si) { boton.IsEnabled = si; boton.Opacity = si ? 1 : 0.5; }

    // ---------------------------------------------------------------- interfaz
    static TextBlock Texto(string t, double tam, Color c, bool negrita)
    {
        return new TextBlock { Text = t, FontFamily = Fuente, FontSize = tam, Foreground = new SolidColorBrush(c), FontWeight = negrita ? FontWeights.Bold : FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    }
    static FrameworkElement Espacio(double alto) { return new Border { Height = alto }; }
    static CheckBox Casilla(string t, bool marcada)
    {
        return new CheckBox { Content = new TextBlock { Text = t, FontFamily = Fuente, FontSize = 13, Foreground = Brushes.White }, IsChecked = marcada,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0), Cursor = Cursors.Hand, VerticalContentAlignment = VerticalAlignment.Center };
    }

    // El ícono grande de lateral.ico (dentro del paquete), para el encabezado.
    static BitmapSource IconoDelPaquete()
    {
        try
        {
            using (var zip = Paquete())
            {
                if (zip == null) return null;
                var e = zip.GetEntry("Lateral/lateral.ico");
                if (e == null) return null;
                var ms = new MemoryStream();
                using (var s = e.Open()) s.CopyTo(ms);
                ms.Position = 0;
                var dec = new IconBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                BitmapFrame mejor = null;
                foreach (var f in dec.Frames) if (mejor == null || f.PixelWidth > mejor.PixelWidth) mejor = f;
                if (mejor != null) mejor.Freeze();
                return mejor;
            }
        }
        catch { return null; }
    }

    static ZipArchive Paquete()
    {
        var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("paquete.zip");
        return s == null ? null : new ZipArchive(s, ZipArchiveMode.Read);
    }

    void Mostrar(string t, Color c) { if (prueba) return; Dispatcher.Invoke((Action)(() => { estado.Text = t; estado.Foreground = new SolidColorBrush(c); })); }

    void Empezar()
    {
        ocupado = true; Habilitar(false); opcion.IsEnabled = false;
        bool marcada = opcion.IsChecked == true;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            string error = null;
            try { if (desinstalar) Quitar(marcada); else Instalar(marcada); }
            catch (Exception ex) { error = ex.Message; }
            Dispatcher.Invoke((Action)(() =>
            {
                ocupado = false; Habilitar(true);
                if (error != null) { estado.Text = X("No se pudo: ", "Couldn't do it: ") + error; estado.Foreground = new SolidColorBrush(Rojo); opcion.IsEnabled = true; return; }
                terminado = true; botonTexto.Text = X("Cerrar", "Close");
                estado.Text = desinstalar ? X("Listo. Lateral se desinstaló.", "Done. Lateral was uninstalled.")
                    : actualiza ? X("¡Listo! Lateral se actualizó y tus apps siguen ahí.", "Done! Lateral was updated and your apps are still there.")
                    : X("¡Listo! Lateral está en el borde derecho: suelta ahí tus apps y juegos.\nCuando ya tenga apps se esconde en la orilla: acerca el mouse y sale.\nLa barra de arriba es Cenit, también de Lateral (se apaga en Ajustes).",
                        "Done! Lateral is on the right edge: drop your apps and games there.\nOnce it has apps it hides at the edge: move the mouse there and it slides out.\nThe bar at the top is Cenit, also part of Lateral (turn it off in Settings).");
                estado.Foreground = new SolidColorBrush(Verde);
                if (desinstalar) BorrarmeAlCerrar();
            }));
        });
    }

    // ---------------------------------------------------------------- dónde
    static string CarpetaDeEsteExe() { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); }
    static bool EsCodigoFuente(string d) { return File.Exists(Path.Combine(d, "Lateral.cs")); }
    static string Local { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lateral"); } }

    // Si ya está instalada (registro, o el acceso del menú Inicio), ahí mismo: así tus apps se conservan.
    // Si no, en la carpeta de programas de tu usuario.
    static string Destino()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Clave))
            {
                var d = k == null ? null : k.GetValue("InstallLocation") as string;
                if (!string.IsNullOrEmpty(d) && Directory.Exists(d) && !EsCodigoFuente(d)) return d;
            }
        }
        catch { }
        var t = DestinoDe(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Lateral.lnk"));
        if (t != null && File.Exists(t) && !EsCodigoFuente(Path.GetDirectoryName(t))) return Path.GetDirectoryName(t);
        return Local;
    }

    // ---------------------------------------------------------------- accesos (.lnk)
    static object Shell() { return Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); }
    static object Acceso(string ruta) { var sh = Shell(); return sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { ruta }); }
    static string DestinoDe(string lnk)
    {
        if (!File.Exists(lnk)) return null;
        string tmp = null;
        try
        {
            if (!lnk.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { tmp = Path.Combine(Path.GetTempPath(), "lateral_" + Guid.NewGuid() + ".lnk"); File.Copy(lnk, tmp); lnk = tmp; }
            var a = Acceso(lnk);
            return a.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, a, null) as string;
        }
        catch { return null; }
        finally { if (tmp != null) try { File.Delete(tmp); } catch { } }
    }
    static void CrearAcceso(string ruta, string exe, string carpeta)
    {
        var a = Acceso(ruta); var t = a.GetType();
        t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, a, new object[] { exe });
        t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, a, new object[] { carpeta });
        t.InvokeMember("Description", BindingFlags.SetProperty, null, a, new object[] { X("Abre Lateral, o sus Ajustes si ya está abierta", "Opens Lateral, or its Settings if it's already open") });
        t.InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
    }
    // ¿Es un acceso de ESTA instalación (o de una carpeta que ya no existe)?
    bool EsMio(string lnk)
    {
        var t = DestinoDe(lnk);
        if (t == null) return true;
        var d = Path.GetDirectoryName(t);
        return string.Equals(Path.GetFullPath(d).TrimEnd('\\'), Path.GetFullPath(dir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || !Directory.Exists(d);
    }
    static string Inicio { get { return Environment.GetFolderPath(Environment.SpecialFolder.Startup); } }

    // La tarea programada con la que Lateral abre al iniciar sesión (el mismo nombre que en ConWindows).
    static void BorrarTareaInicio()
    {
        try
        {
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), "/Delete /TN \"Lateral (" + Environment.UserName + ")\" /F")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(i)) { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit(15000); }
        }
        catch { }
    }
    static string Programas { get { return Environment.GetFolderPath(Environment.SpecialFolder.Programs); } }
    bool InicioApagado() { return File.Exists(Path.Combine(Inicio, "Lateral.lnk.desactivado")) && !File.Exists(Path.Combine(Inicio, "Lateral.lnk")); }

    // ---------------------------------------------------------------- cerrar la que está abierta
    // Primero le pide cerrarse; si no responde en 10 s, la cierra a la fuerza.
    void CerrarLateral()
    {
        var mias = new List<Process>();
        foreach (var n in new[] { "Lateral", "Lateral_nueva" })
            foreach (var p in Process.GetProcessesByName(n))
            {
                string ruta = null;
                try { ruta = p.MainModule.FileName; } catch { }
                if (ruta != null && string.Equals(Path.GetDirectoryName(ruta).TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) mias.Add(p);
            }
        if (mias.Count == 0) return;
        Mostrar(X("Cerrando tu Lateral...", "Closing your Lateral..."), Claro);
        try { using (var e = EventWaitHandle.OpenExisting(@"Local\LateralCerrar")) e.Set(); } catch { }
        foreach (var p in mias)
        {
            if (p.WaitForExit(10000)) continue;
            try { p.Kill(); p.WaitForExit(5000); } catch { }
        }
    }

    // ---------------------------------------------------------------- instalar
    void Instalar(bool conInicio)
    {
        if (EsCodigoFuente(dir)) throw new Exception(X("esta carpeta tiene el código de Lateral", "this folder has Lateral's source code"));
        using (var zip = Paquete())
        {
            if (zip == null) throw new Exception(X("el instalador está incompleto (no trae el paquete)", "the installer is incomplete (no package inside)"));
            Directory.CreateDirectory(dir);
            CerrarLateral();
            Mostrar(X("Copiando archivos...", "Copying files..."), Claro);
            string raiz = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            string exe = Path.Combine(dir, "Lateral.exe"), ant = Path.Combine(dir, "Lateral_anterior.exe");
            foreach (var e in zip.Entries)
            {
                if (!e.FullName.StartsWith("Lateral/", StringComparison.Ordinal) || e.FullName.EndsWith("/")) continue;
                string rel = e.FullName.Substring("Lateral/".Length).Replace('/', '\\');
                if (rel.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase)) continue;
                string dest = Path.GetFullPath(Path.Combine(dir, rel));
                if (!dest.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) continue;
                if (rel.Equals("Lateral.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(exe))
                {
                    if (File.Exists(ant)) File.Delete(ant);
                    File.Move(exe, ant);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                e.ExtractToFile(dest, true);
            }
            if (!File.Exists(exe)) { if (File.Exists(ant)) File.Move(ant, exe); throw new Exception(X("no se pudo copiar Lateral.exe", "couldn't copy Lateral.exe")); }
        }
        // El instalador se queda como desinstalador (lo usa "Agregar o quitar programas").
        string yo = Assembly.GetExecutingAssembly().Location, des = Path.Combine(dir, "desinstalar.exe");
        if (!string.Equals(Path.GetFullPath(yo), Path.GetFullPath(des), StringComparison.OrdinalIgnoreCase)) File.Copy(yo, des, true);

        if (prueba) return;
        Mostrar(X("Creando accesos...", "Creating shortcuts..."), Claro);
        string lat = Path.Combine(dir, "Lateral.exe");
        BorrarTareaInicio();   // si el inicio queda encendido, Lateral la vuelve a crear al abrir (ver ConWindows)
        foreach (var carpeta in new[] { Programas, Inicio })
            foreach (var viejo in new[] { "Lateral.lnk", "Lateral.lnk.desactivado" })
            {
                var r = Path.Combine(carpeta, viejo);
                if (File.Exists(r) && EsMio(r)) File.Delete(r);
            }
        CrearAcceso(Path.Combine(Programas, "Lateral.lnk"), lat, dir);
        string auto = Path.Combine(Inicio, "Lateral.lnk");
        CrearAcceso(auto, lat, dir);
        if (!conInicio) File.Move(auto, auto + ".desactivado");   // así se puede encender después desde Ajustes

        long bytes = 0;
        foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) bytes += new FileInfo(f).Length;
        using (var k = Registry.CurrentUser.CreateSubKey(Clave))
        {
            k.SetValue("DisplayName", "Lateral");
            k.SetValue("DisplayVersion", FileVersionInfo.GetVersionInfo(lat).FileVersion ?? "");
            k.SetValue("Publisher", "amper217");
            k.SetValue("DisplayIcon", lat);
            k.SetValue("InstallLocation", dir);
            k.SetValue("UninstallString", "\"" + des + "\" /desinstalar");
            k.SetValue("URLInfoAbout", "https://github.com/amper217/Lateral");
            k.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        Process.Start(new ProcessStartInfo(lat) { WorkingDirectory = dir });
    }

    // ---------------------------------------------------------------- desinstalar
    // Solo borra lo que instaló. Tus apps y ajustes se quedan, salvo que marques la casilla.
    void Quitar(bool datos)
    {
        if (EsCodigoFuente(dir)) throw new Exception(X("esta carpeta tiene el código de Lateral: no la toco", "this folder has Lateral's source code: I won't touch it"));
        CerrarLateral();
        if (!prueba)
        {
            foreach (var carpeta in new[] { Programas, Inicio })
                foreach (var n in new[] { "Lateral.lnk", "Lateral.lnk.desactivado" })
                {
                    var r = Path.Combine(carpeta, n);
                    if (File.Exists(r) && EsMio(r)) File.Delete(r);
                }
            try { Registry.CurrentUser.DeleteSubKey(Clave, false); } catch { }
            BorrarTareaInicio();
        }
        DevolverAlEscritorio();
        var archivos = new List<string> { "Lateral.exe", "Lateral_anterior.exe", "Lateral_nueva.exe", "lateral.ico", "LICENSE", "LEEME.txt", "README.txt", "log.txt" };
        var carpetas = new List<string>();
        if (datos)
        {
            archivos.AddRange(new[] { "lateral.txt", "lateral.txt.bak", "lateral.txt.tmp", "ajustes.txt", "ajustes.txt.bak", "ajustes.txt.tmp" });
            carpetas.Add("iconos");
        }
        foreach (var f in archivos) { var r = Path.Combine(dir, f); if (File.Exists(r)) File.Delete(r); }
        foreach (var c in carpetas) { var r = Path.Combine(dir, c); if (Directory.Exists(r)) Directory.Delete(r, true); }
    }

    // Los accesos que Lateral quitó del escritorio (carpeta escritorio\) vuelven a él: sin la barra no se verían en ninguna parte.
    void DevolverAlEscritorio()
    {
        string c = Path.Combine(dir, "escritorio");
        if (!Directory.Exists(c)) return;
        string esc = prueba ? Path.Combine(dir, "_escritorio_prueba") : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string pub = prueba ? esc : Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        string cp = Path.Combine(c, "publico");   // los que vinieron del escritorio público
        if (Directory.Exists(cp))
        {
            foreach (var f in Directory.GetFiles(cp)) if (!MoverA(f, pub)) MoverA(f, esc);
            try { Directory.Delete(cp); } catch { }
        }
        foreach (var f in Directory.GetFiles(c)) MoverA(f, esc);
        try { Directory.Delete(c); } catch { }   // solo si quedó vacía
        foreach (var e in new[] { esc, pub })
            try { SHChangeNotify(0x00001000 /* SHCNE_UPDATEDIR */, 0x0005 | 0x1000 /* SHCNF_PATHW | SHCNF_FLUSH */, e, null); } catch { }   // que el escritorio los muestre ya
    }

    static bool MoverA(string f, string carpeta)
    {
        try
        {
            Directory.CreateDirectory(carpeta);
            string n = Path.GetFileNameWithoutExtension(f), x = Path.GetExtension(f), d = Path.Combine(carpeta, n + x);
            for (int i = 2; File.Exists(d); i++) d = Path.Combine(carpeta, n + " (" + i + ")" + x);
            File.Move(f, d);
            return true;
        }
        catch { return false; }
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern void SHChangeNotify(int evento, uint banderas, string uno, string dos);

    // El desinstalador no se puede borrar a sí mismo mientras corre: lo borra un momento después de cerrarse,
    // y con él la carpeta si quedó vacía.
    void BorrarmeAlCerrar()
    {
        string yo = Assembly.GetExecutingAssembly().Location;
        if (!string.Equals(Path.GetFileName(yo), "desinstalar.exe", StringComparison.OrdinalIgnoreCase)) return;
        Closed += (s, e) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & del /f /q \"" + yo + "\" & rmdir \"" + dir + "\"")
                    { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            }
            catch { }
        };
    }
}
