// Pruebas sin ventanas. Cada una trabaja en la carpeta que le digas, la vacía primero,
// escribe resultado.txt ahí mismo y sale con código 1 si algo falló. Nunca usar una carpeta dentro de AppData.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

static partial class Pruebas
{
    static readonly List<string> res = new List<string>();
    static int fallas;

    public static void Ok(bool c, string texto)
    {
        res.Add((c ? "ok    " : "FALLA ") + texto);
        if (!c) fallas++;
    }

    static string Preparar(string dir)
    {
        dir = Path.GetFullPath(dir);
        string appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (dir.StartsWith(appdata, StringComparison.OrdinalIgnoreCase) || dir.StartsWith(local, StringComparison.OrdinalIgnoreCase))
            throw new Exception("no uses una carpeta de AppData para las pruebas: " + dir);
        if (File.Exists(Path.Combine(dir, "Lateral.cs"))) throw new Exception("esa es la carpeta del código");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        res.Clear(); fallas = 0;
        return dir;
    }

    static int Terminar(string dir, string nombre)
    {
        res.Insert(0, string.Format("{0} {1}: {2} comprobaciones, {3} fallas", DateTime.Now.ToString("s"), nombre, res.Count, fallas));
        File.WriteAllLines(Path.Combine(dir, "resultado.txt"), res.ToArray(), new UTF8Encoding(true));
        return fallas > 0 ? 1 : 0;
    }

    static int Fallo(string dir, string nombre, Exception ex)
    {
        res.Add("FALLA excepción: " + ex);
        fallas++;
        try { return Terminar(dir, nombre); } catch { return 1; }
    }

    static string Sys(string exe) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), exe); }

    // Un PNG de color liso, para íconos de prueba.
    static void Png(string ruta, Color c, int lado)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen()) dc.DrawRoundedRectangle(new SolidColorBrush(c), null, new Rect(0, 0, lado, lado), lado / 6.0, lado / 6.0);
        var r = new RenderTargetBitmap(lado, lado, 96, 96, PixelFormats.Pbgra32);
        r.Render(dv);
        global::Iconos.GuardarPng(r, ruta);
    }

    // Un .ico con un PNG adentro (así vienen los íconos de los juegos de Steam).
    static void Ico(string ruta, string png)
    {
        var d = File.ReadAllBytes(png);
        using (var f = new BinaryWriter(File.Create(ruta)))
        {
            f.Write((short)0); f.Write((short)1); f.Write((short)1);
            f.Write((byte)64); f.Write((byte)64); f.Write((byte)0); f.Write((byte)0); f.Write((short)1); f.Write((short)32);
            f.Write(d.Length); f.Write(22);
            f.Write(d);
        }
    }

    static void Acceso(string lnk, string destino)
    {
        var sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var a = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        a.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, a, new object[] { destino });
        a.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
    }

    static string Lineas(Lista l)
    {
        var sb = new StringBuilder();
        foreach (var e in l.Items) sb.Append(e.Linea()).Append('\n');
        return sb.ToString();
    }

    // El historial del portapapeles: solo la lista y el archivo (nunca toca el portapapeles de verdad).
    // Con los avisos de audio tomados, el volumen y las salidas se tienen que seguir leyendo igual (solo lecturas).
    static void ProbarAvisosDeAudio()
    {
        float n0, n1; bool m0, m1;
        bool habia = Volumen.Leer(out n0, out m0);
        int salidas = Salidas.Lista().Count;
        Salidas.UltimoError = null;
        bool avisos = AvisosDeAudio.Empezar();
        try
        {
            bool igual = true;
            for (int i = 0; i < 3; i++) igual &= Volumen.Leer(out n1, out m1) == habia && Salidas.Lista().Count == salidas;
            Ok(igual && Salidas.UltimoError == null, "con los avisos de audio activos (" + (avisos ? "sí" : "no hay") + "), el volumen y las salidas se siguen leyendo: " + Salidas.UltimoError);
        }
        finally { AvisosDeAudio.Terminar(); }
        Ok(Volumen.Leer(out n1, out m1) == habia && Salidas.Lista().Count == salidas && !AvisosDeAudio.Activos, "y al soltarlos, también");
    }

    // Los topes de consumo: las cuentas, el ajuste, y puestos de verdad sobre este mismo proceso de prueba.
    static void ProbarTopes(string dir)
    {
        Ok(Topes.Tasa(2, 12) == 1667 && Topes.Tasa(0.5, 2) == 2500 && Topes.Tasa(9, 4) == 10000 && Topes.Tasa(0.00001, 64) == 1 && Topes.Tasa(1, 0) == 10000,
            "la tasa de procesador va en centésimas de % de toda la PC, entre 1 y 10000");
        Ok(Topes.Red(12) == 2 && Topes.Red(4) == 2 && Topes.Red(2) == 1.5 && Topes.Red(1) == 0.75, "la red de seguridad son dos núcleos, o tres cuartos de la PC si tiene menos");
        Ok(!Topes.TocaReiniciar(4, 5, 600, true, false) && Topes.TocaReiniciar(5, 5, 31, true, false), "el vigilante reinicia tras cinco minutos seguidos por encima");
        Ok(!Topes.TocaReiniciar(9, 5, 600, false, false) && !Topes.TocaReiniciar(9, 5, 20, true, false), "pero nunca mientras la usas ni en su primera media hora");
        Ok(!Topes.TocaReiniciar(9, 5, 300, true, true) && Topes.TocaReiniciar(9, 5, 361, true, true), "y si ya venía de un reinicio, espera seis horas: no entra en bucle");

        File.Delete(Path.Combine(dir, "ajustes.txt")); File.Delete(Path.Combine(dir, "ajustes.txt.bak"));
        var c = new Config(dir);
        Ok(c.ConTopes, "de fábrica los topes van puestos");
        c.ConTopes = false; c.Guardar();
        Ok(!Config.Cargar(dir).ConTopes && File.ReadAllLines(Path.Combine(dir, "ajustes.txt")).Contains("topes=no"), "y «topes=no» en ajustes.txt los quita");

        // Los números: recomendados según la PC, o los que la persona puso a mano.
        var r4 = Topes.Recomendado(3900, 2); var r8 = Topes.Recomendado(8100, 4); var r32 = Topes.Recomendado(32500, 12);
        Ok(r4.MemoriaMB == 100 && r4.VigiaMB == 150 && r4.Decimas == 15 && r4.VigiaPct == 50 && r4.Eficiencia, "para 4 GB y 2 núcleos: 100 MB en reposo, 1.5 núcleos y reinicio a 150 MB");
        Ok(r8.MemoriaMB == 120 && r8.VigiaMB == 200 && r8.Decimas == 20, "para 8 GB y 4 núcleos: 120 MB, 2 núcleos y reinicio a 200 MB");
        Ok(r32.MemoriaMB == 120 && r32.VigiaMB == 250 && r32.Decimas == 20 && Topes.Recomendado(2000, 1).Decimas == 5, "para más memoria: 120 MB, 2 núcleos y reinicio a 250 MB; con un solo núcleo, medio");
        var cm = new Config(dir);
        Ok(Topes.De(cm, 3900, 2).VigiaMB == 150 && Topes.De(null, 8100, 4).MemoriaMB == 120, "en automático valen los recomendados");
        cm.TopesAMano = true; cm.TopeMemoria = 80; cm.TopeProcesador = 0; cm.VigiaProcesador = 30; cm.TopeEficiencia = false;
        cm.Guardar();
        var vm = Topes.De(Config.Cargar(dir), 3900, 2);
        Ok(vm.MemoriaMB == 80 && vm.Decimas == 0 && vm.VigiaPct == 30 && !vm.Eficiencia && vm.VigiaMB == 150, "a mano valen los de la persona (0 = sin ese tope), se guardan, y lo que no tocó sigue en lo recomendado");
        File.Delete(Path.Combine(dir, "ajustes.txt")); File.Delete(Path.Combine(dir, "ajustes.txt.bak"));
        File.Delete(Path.Combine(dir, "ajustes.txt")); File.Delete(Path.Combine(dir, "ajustes.txt.bak"));

        var este = Process.GetCurrentProcess();   // se guarda entero: si el recolector lo suelta, su identificador deja de valer
        IntPtr yo = este.Handle;
        long mem = Topes.MemoriaPropia();
        Ok(mem > (5L << 20) && Math.Abs(mem - Process.GetCurrentProcess().PrivateMemorySize64) < (30L << 20), "el vigilante lee la memoria propia: " + (mem >> 20) + " MB");
        Ok(!Topes.HayVentanaAjena(), "sin ventanas de Windows dentro de Lateral, nada impide el reposo");
        IntPtr ajena = VentanaFalsa.Aqui();
        Ok(Topes.HayVentanaAjena(), "una ventana de Windows dentro de Lateral (copiando archivos, Propiedades) lo impide");
        VentanaFalsa.Quitar(ajena);
        Ok(!Topes.HayVentanaAjena(), "y al cerrarse, ya no");

        int ecoAntes = Topes.Eficiencia(yo);
        Topes.Empezar();
        try
        {
            bool cpu = Topes.Aceptados.Contains("procesador sí"), eco = Topes.Aceptados.Contains("eficiencia sí"), ram = Topes.Aceptados.Contains("memoria sí");
            Ok(Topes.Puestos && !Topes.EnReposo, "recién puestos, Lateral está en uso; Windows aceptó: " + Topes.Aceptados);
            Ok(!cpu || Topes.EstaDentro(yo), "Lateral queda dentro de su trabajo con el tope de procesador");
            Ok(!eco || Topes.Eficiencia(yo) == 0, "en uso, sin modo eficiencia");
            Topes.Poner(true);
            Ok(Topes.EnReposo && (!eco || Topes.Eficiencia(yo) == 1), "en reposo, con modo eficiencia");
            var bloques = new List<byte[]>();
            for (int i = 0; i < 16; i++) { var b = new byte[10 << 20]; for (int j = 0; j < b.Length; j += 4096) b[j] = 1; bloques.Add(b); }
            long fisica = Process.GetCurrentProcess().WorkingSet64;
            Ok(!ram || fisica <= ((long)Topes.Ahora.MemoriaMB << 20) + (2L << 20), "en reposo la memoria física no pasa del tope aunque Lateral ocupe más: " + (fisica >> 20) + " MB de " + (Topes.MemoriaPropia() >> 20));
            // Lo que Lateral abre no hereda nada: ni el trabajo, ni la eficiencia, ni la prioridad.
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c pause") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true }))
            {
                System.Threading.Thread.Sleep(300);
                bool dentro = Topes.EstaDentro(p.Handle);
                int ecoHijo = Topes.Eficiencia(p.Handle);
                var prio = p.PriorityClass;
                try { p.Kill(); } catch { }
                Ok(!dentro && ecoHijo != 1 && prio == ProcessPriorityClass.Normal, "un programa abierto con Lateral en reposo no hereda nada (dentro=" + dentro + ", eficiencia=" + ecoHijo + ", prioridad=" + prio + ")");
            }
            Topes.Despertar();
            Ok(!Topes.EnReposo && (!eco || Topes.Eficiencia(yo) == 0), "al tocarla despierta al instante (reposo=" + Topes.EnReposo + ", eficiencia=" + Topes.Eficiencia(yo) + ")");
            for (int k = 0; k < bloques.Count; k++) for (int j = 0; j < bloques[k].Length; j += 4096) bloques[k][j] = 2;
            fisica = Process.GetCurrentProcess().WorkingSet64;
            Ok(fisica > ((long)Topes.Ahora.MemoriaMB << 20), "y en uso el tope de memoria física se quita (no hace paginar): " + (fisica >> 20) + " MB");
            bloques.Clear();
        }
        finally { Topes.Terminar(); }
        GC.Collect();
        Ok(!Topes.Puestos && Topes.Eficiencia(yo) == ecoAntes && Process.GetCurrentProcess().PriorityClass == ProcessPriorityClass.Normal, "al salir todo queda como Windows lo dio (eficiencia " + ecoAntes + " -> " + Topes.Eficiencia(yo) + ")");
        // Lo que hace la ventana de Ajustes: cambiar los números con los topes puestos, quitarlos y volverlos a poner.
        Topes.Arrancar();
        var ca = new Config(dir) { TopesAMano = true, TopeEficiencia = false, TopeMemoria = 0, TopeProcesador = 10, VigiaMemoria = 0, VigiaProcesador = 0 };
        Topes.Aplicar(ca);
        try
        {
            bool eco = Topes.Aceptados.Contains("eficiencia sí"), cpu = Topes.Aceptados.Contains("procesador sí");
            Topes.Poner(true);
            Ok(Topes.Puestos && Topes.Ahora.Decimas == 10 && Topes.Ahora.MemoriaMB == 0 && Topes.Eficiencia(yo) != 1, "desde Ajustes: con el modo eficiencia apagado, en reposo no se pone");
            ca.TopeEficiencia = true; ca.TopeMemoria = 80;
            Topes.Aplicar(ca);
            Ok(Topes.EnReposo && Topes.Ahora.MemoriaMB == 80 && (!eco || Topes.Eficiencia(yo) == 1), "y al encenderlo o mover un número vale en el momento, sin salir del reposo");
            ca.ConTopes = false;
            Topes.Aplicar(ca);
            Ok(!Topes.Puestos && !Topes.EnReposo && Topes.Eficiencia(yo) == ecoAntes, "al apagar «Limitar el consumo» se quitan");
            ca.ConTopes = true;
            Topes.Aplicar(ca);
            Ok(Topes.Puestos && !Topes.EnReposo && Topes.Aceptados.Contains("procesador sí") == cpu && (!cpu || Topes.EstaDentro(yo)), "y al encenderlo vuelven, con el mismo trabajo: " + Topes.Aceptados);
        }
        finally { Topes.Terminar(); }
        GC.KeepAlive(este);
    }

    // El orden del panel de carpeta, sobre archivos de verdad con tamaños y fechas puestos a mano.
    // El reproductor de Cenit: solo cuentas y nombres; nunca pausa ni cambia lo que suena de verdad.
    static void ProbarMusica()
    {
        var p = PistaDeMuestra();
        var t0 = DateTimeOffset.Now;
        p.Actualizado = t0;
        Ok(Musica.PosicionAhora(p, t0.AddSeconds(10)) == TimeSpan.FromSeconds(82), "sonando, el avance suma lo que pasó desde el último aviso de la app");
        p.Suena = false;
        Ok(Musica.PosicionAhora(p, t0.AddSeconds(10)) == TimeSpan.FromSeconds(72), "en pausa no avanza");
        p.Suena = true; p.Actualizado = new DateTimeOffset(1601, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Ok(Musica.PosicionAhora(p, t0) == TimeSpan.FromSeconds(72), "una app que no manda la hora del aviso no hace saltar la barra");
        p.Actualizado = t0; p.Posicion = TimeSpan.FromSeconds(220);
        Ok(Musica.PosicionAhora(p, t0.AddSeconds(30)) == p.Duracion, "y nunca pasa del final");
        Ok(BarraSuperior.Duracion(TimeSpan.FromSeconds(72)) == "1:12" && BarraSuperior.Duracion(TimeSpan.FromSeconds(3725)) == "1:02:05" && BarraSuperior.Duracion(TimeSpan.FromSeconds(-3)) == "0:00",
            "los tiempos se escriben 1:12 y 1:02:05");
        Ok(Musica.AppDe("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify").Nombre.StartsWith("Spotify"), "una app de la Tienda se nombra por su paquete");
        Ok(Musica.AppDe("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic").Nombre.Length > 0 && Musica.AppDe("").Nombre == "", "y una sin nada no truena");
        Ok(Musica.AppDe("308046B0AF4A39CB").Nombre.StartsWith("Firefox"), "Firefox se reconoce por su número");
        string que = "sin leer";
        try
        {
            var tarea = Musica.Ahora(true);
            var fin = DateTime.Now.AddSeconds(5);
            while (!tarea.IsCompleted && DateTime.Now < fin) Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
            que = !tarea.IsCompleted ? "tardó" : tarea.IsFaulted ? "error: " + tarea.Exception.InnerException.Message : tarea.Result == null ? "nada suena" : "algo suena";
            if (que == "algo suena")
            {
                var pista = tarea.Result;
                var app = Musica.AppDe(pista.App);
                var tp = Musica.Portada(pista, 168);
                fin = DateTime.Now.AddSeconds(5);
                while (!tp.IsCompleted && DateTime.Now < fin) Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                var img = tp.IsCompleted && !tp.IsFaulted ? tp.Result : null;
                que += string.Format(" en «{0}»{1}, {2}, {3}", app.Nombre, app.Ventana != IntPtr.Zero ? " con ventana" : "",
                    img == null ? "sin portada" : "portada " + img.PixelWidth + "x" + img.PixelHeight,
                    pista.Duracion.TotalSeconds >= 1 ? "dura " + BarraSuperior.Duracion(pista.Duracion) : "sin duración");
            }
        }
        catch (Exception ex) { que = "excepción: " + ex.Message; }
        Ok(!que.StartsWith("excepción") && !que.StartsWith("error"), "lo que suena de verdad se lee sin tocarlo (" + que + ")");
    }

    // Lo que se hizo para gastar menos.
    static void ProbarConsumo()
    {
        string f1 = Papelera.Firma(), f2 = Papelera.Firma();
        Ok(f1 != null && f1 == f2 && f1.Contains(":"), "la firma de la papelera se lee sin preguntarle a Windows y no cambia sola");
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++) Papelera.Firma();
        Ok(sw.ElapsedMilliseconds < 200, string.Format("y es barata: {0:0.00} ms", sw.ElapsedMilliseconds / 100.0));

        var px = new byte[256 * 256 * 4];
        var grande = BitmapSource.Create(256, 256, 96, 96, PixelFormats.Bgra32, null, px, 256 * 4);
        var chico = global::Iconos.Achicar(grande, 48);
        Ok(chico.PixelWidth == 48 && chico.PixelHeight == 48 && chico.IsFrozen && !(chico is TransformedBitmap), "el ícono de la app en Cenit se guarda a 48 px, en una copia suelta");
        Ok(global::Iconos.Achicar(chico, 48) == chico, "uno que ya es chico no se copia");
        var exe = Assembly.GetEntryAssembly().Location;
        var r = BarraSuperior.NombreDeApp(exe, "x");
        var b = r.Value as BitmapSource;
        Ok(b == null || (b.PixelWidth <= 48 && b.PixelHeight <= 48), "Cenit no guarda íconos de 256 px por cada app");
    }

    static void ProbarOrdenDeCarpeta(string dir)
    {
        string c = Path.Combine(dir, "orden");
        if (Directory.Exists(c)) Directory.Delete(c, true);
        Directory.CreateDirectory(c);
        var hace = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        Action<string, int, int> archivo = (nom, kb, dias) => { string r = Path.Combine(c, nom); File.WriteAllBytes(r, new byte[kb * 1024]); File.SetLastWriteTimeUtc(r, hace.AddDays(dias)); };
        archivo("Foto 10.png", 30, 1); archivo("Foto 2.png", 5, 9); archivo("foto 1.png", 1, 3); archivo("Árbol.txt", 50, 2); archivo("zeta.csv", 2, 5);
        Directory.CreateDirectory(Path.Combine(c, "Nueva")); Directory.SetLastWriteTimeUtc(Path.Combine(c, "Nueva"), hace.AddDays(20));
        Directory.CreateDirectory(Path.Combine(c, "Antes")); Directory.SetLastWriteTimeUtc(Path.Combine(c, "Antes"), hace.AddDays(-5));
        Func<string, bool, bool, string> orden = (o, inv, cp) => string.Join(" | ", Barra.OrdenarEntradas(new DirectoryInfo(c).EnumerateFileSystemInfos(), o, inv, cp).Select(f => f.Name));

        string n = orden("nombre", false, true);
        Ok(n == "Antes | Nueva | Árbol.txt | foto 1.png | Foto 2.png | Foto 10.png | zeta.csv", "por nombre como el Explorador: «Foto 2» antes que «Foto 10», sin mayúsculas y con los acentos en su lugar: " + n);
        n = orden("nombre", true, true);
        Ok(n == "Nueva | Antes | zeta.csv | Foto 10.png | Foto 2.png | foto 1.png | Árbol.txt", "un segundo clic lo pone Z→A (las carpetas siguen arriba): " + n);
        n = orden("fecha", false, false);
        Ok(n == "Nueva | Foto 2.png | zeta.csv | foto 1.png | Árbol.txt | Foto 10.png | Antes", "sin «Carpetas primero», por fecha van mezcladas: lo más nuevo, sea carpeta o archivo: " + n);
        n = orden("fecha", true, true);
        Ok(n == "Antes | Nueva | Foto 10.png | Árbol.txt | foto 1.png | zeta.csv | Foto 2.png", "y al revés, lo más viejo primero: " + n);
        n = orden("tamano", false, false);
        Ok(n == "Árbol.txt | Foto 10.png | Foto 2.png | zeta.csv | foto 1.png | Antes | Nueva", "por tamaño, del más grande al más chico; las carpetas (sin tamaño) al final si van mezcladas: " + n);
        n = orden("tipo", false, true);
        Ok(n == "Antes | Nueva | zeta.csv | foto 1.png | Foto 2.png | Foto 10.png | Árbol.txt", "por tipo, agrupado por extensión y dentro por nombre: " + n);
        Ok(Barra.ClaveNatural("v1.10") .CompareTo(Barra.ClaveNatural("v1.9")) > 0 && Barra.ClaveNatural("007") == Barra.ClaveNatural("7"), "los números se comparan por su valor (1.10 después de 1.9; 007 igual que 7)");

        // Una carpeta grande no traba el panel.
        string g = Path.Combine(dir, "grande");
        Directory.CreateDirectory(g);
        for (int i = 0; i < 3000; i++) File.WriteAllBytes(Path.Combine(g, "archivo " + i + ".txt"), new byte[0]);
        var sw = Stopwatch.StartNew();
        var todos = Barra.OrdenarEntradas(new DirectoryInfo(g).EnumerateFileSystemInfos(), "nombre", false, true);
        long ms = sw.ElapsedMilliseconds;
        Ok(todos.Count == 3000 && todos[2].Name == "archivo 2.txt" && todos[10].Name == "archivo 10.txt" && ms < 400, "3000 archivos se leen y se ordenan en " + ms + " ms");
        Directory.Delete(g, true);
        Directory.Delete(c, true);
    }

    static void ProbarPortapapeles(string dir)
    {
        string antes = Portapapeles.Carpeta;
        Portapapeles.Carpeta = dir;
        try
        {
            Portapapeles.Items.Clear();
            for (int i = 1; i <= 12; i++) Portapapeles.Agregar(Portapapeles.DeTexto("texto " + i));
            Ok(Portapapeles.Items.Count == 10 && Portapapeles.Items[0].Texto == "texto 12" && Portapapeles.Items[9].Texto == "texto 3", "guarda solo los últimos 10 copiados, lo más nuevo arriba");
            Portapapeles.Agregar(Portapapeles.DeTexto("texto 5"));
            Ok(Portapapeles.Items.Count == 10 && Portapapeles.Items[0].Texto == "texto 5", "copiar algo que ya estaba lo sube sin repetirlo");
            Ok(Portapapeles.DeTexto("   ") == null && Portapapeles.DeArchivos(new string[0]) == null, "lo vacío no se guarda");
            var fijo = Portapapeles.Items.First(x => x.Texto == "texto 4");
            Portapapeles.Fijar(fijo, true);
            Portapapeles.Agregar(Portapapeles.DeArchivos(new[] { @"C:\Prueba\uno.txt", @"C:\Prueba\dos.txt" }));
            var img = BitmapSource.Create(4, 3, 96, 96, PixelFormats.Bgra32, null, Enumerable.Repeat((byte)200, 4 * 4 * 3).ToArray(), 16);
            var ri = Portapapeles.DeImagen(img);
            Portapapeles.Agregar(ri);
            Ok(ri.Imagen != null && File.Exists(ri.Imagen) && ri.Imagen.StartsWith(Portapapeles.CarpetaRecientes, StringComparison.OrdinalIgnoreCase) && ri.Mini != null,
                "una imagen copiada va en PNG a recientes y en memoria solo queda la miniatura");
            var completa = Portapapeles.ImagenCompleta(ri);
            Ok(completa.PixelWidth == 4 && completa.PixelHeight == 3, "y se vuelve a leer completa al copiarla de nuevo");
            Portapapeles.Fijar(ri, true);
            Ok(File.Exists(Path.Combine(dir, "portapapeles", Path.GetFileName(ri.Imagen))) && Directory.GetFiles(Portapapeles.CarpetaRecientes, "*.png").Length == 0,
                "al fijarla su PNG pasa a la carpeta de lo fijado");
            Portapapeles.Agregar(Portapapeles.DeImagen(img));
            for (int i = 20; i < 40; i++) Portapapeles.Agregar(Portapapeles.DeTexto("más " + i));
            Ok(Portapapeles.Recientes.Count() == 10 && Portapapeles.Fijos.Count() == 2 && Portapapeles.Items.Contains(fijo), "lo fijado no se borra aunque copies mucho más");
            Ok(Portapapeles.Items.Count(x => x.Huella == Portapapeles.DeImagen(img).Huella) == 1, "la misma imagen copiada dos veces es una sola");
            Portapapeles.BorrarRecientes();
            Ok(Portapapeles.Items.Count == 2 && Portapapeles.Recientes.Count() == 0, "borrar recientes deja lo fijado");
            var multi = Portapapeles.DeTexto("con\nsalto de línea y ñ");
            Portapapeles.Agregar(multi); Portapapeles.Fijar(multi, true);
            Portapapeles.Cargar();
            Ok(Portapapeles.Items.Count == 3 && Portapapeles.Items.All(x => x.Fijo) && Portapapeles.Items.Any(x => x.Texto == "texto 4")
                && Portapapeles.Items.Any(x => x.Texto == "con\nsalto de línea y ñ") && Portapapeles.Items.Any(x => x.Tipo == "imagen" && x.Imagen != null && File.Exists(x.Imagen) && x.Mini != null),
                "lo fijado (texto, imagen) se guarda y se vuelve a leer al abrir");
            Ok(File.ReadAllLines(Path.Combine(dir, "portapapeles.txt")).Last() == Archivo.Fin, "portapapeles.txt termina en # fin");
            var im = Portapapeles.Items.First(x => x.Tipo == "imagen");
            Portapapeles.Fijar(im, false);
            Ok(Directory.GetFiles(Path.Combine(dir, "portapapeles"), "*.png").Length == 0 && File.Exists(im.Imagen) && Directory.GetFiles(Portapapeles.CarpetaRecientes, "*.png").Length == 1,
                "al desfijar una imagen su archivo vuelve a recientes");
            Portapapeles.BorrarRecientes();
            Ok(Directory.GetFiles(Portapapeles.CarpetaRecientes, "*.png").Length == 0, "borrar recientes borra también sus imágenes del disco");
            Portapapeles.Agregar(Portapapeles.DeImagen(img));
            Portapapeles.AlSalir();
            Ok(Directory.GetFiles(Portapapeles.CarpetaRecientes, "*.png").Length == 0, "al cerrar Lateral no queda ninguna imagen reciente en el disco");
            Portapapeles.Agregar(Portapapeles.DeImagen(img));
            Portapapeles.Cargar();
            Ok(Directory.GetFiles(Portapapeles.CarpetaRecientes, "*.png").Length == 0 && Portapapeles.Items.All(x => x.Tipo != "imagen"), "y si quedó alguna (un cierre brusco), se borra al abrir");
            Ok(Portapapeles.DeImagen(BitmapSource.Create(4000, 3, 96, 96, PixelFormats.Bgra32, null, new byte[4000 * 4 * 3], 16000)).Mini != null, "una imagen muy alargada también tiene miniatura");
            Portapapeles.Items.Clear();
            for (int i = 0; i < Portapapeles.MaxFijos; i++) { var r = Portapapeles.DeTexto("fijo " + i); Portapapeles.Agregar(r); Portapapeles.Fijar(r, true); }
            var extra = Portapapeles.DeTexto("uno más"); Portapapeles.Agregar(extra);
            Ok(!Portapapeles.Fijar(extra, true) && !extra.Fijo, "hay un tope de fijados");
        }
        finally { Portapapeles.Items.Clear(); Portapapeles.Carpeta = antes; }
    }

    // ================================================================ --prueba-datos
    // Los fondos de material y los stickers: van dentro del exe y se guardan bien en los ajustes.
    static void ProbarMateriales(string dir)
    {
        bool texturas = true;
        foreach (var m in Materiales.Todos)
        {
            var p = Estilos.Hacer(new Config(dir) { Estilo = m, Opacidad = 30 }, new TranslateTransform());
            var ib = p.Fondo as ImageBrush;
            if (ib == null || ib.Opacity < 1 || p.Filo == null || p.Base.A == 0) texturas = false;
        }
        Ok(texturas, "los 6 fondos de material traen su textura, sólida aunque la opacidad esté en 30 %");
        bool stickers = true;
        foreach (var v in Stickers.Versiones)
            foreach (var n in Stickers.Nombres)
            {
                var b = Stickers.Imagen(n, v);
                if (b == null || b.PixelHeight < 100 || (v == "pixel" && b.PixelWidth % 4 != 0)) stickers = false;
            }
        Ok(stickers, "los 16 stickers (8 ilustrados y 8 en pixel art) están dentro del programa");
        var c = new Config(dir);
        c.Linea("estilo=lava"); c.Linea("sticker=gaialith"); c.Linea("stickerVersion=pixel");
        var c2 = new Config(dir);
        foreach (var l in c.Lineas()) c2.Linea(l);
        Ok(c2.Estilo == "lava" && c2.Sticker == "gaialith" && c2.StickerVersion == "pixel", "el estilo de material y el sticker se guardan y se leen");
        c2.Linea("sticker=otro"); c2.Linea("stickerVersion=3d");
        Ok(c2.Sticker == "gaialith" && c2.StickerVersion == "pixel", "un sticker o un dibujo que no existe no se acepta");
        c2.Linea("sticker=");
        Ok(c2.Sticker == "" && !Stickers.Activo(c2), "sticker vacío = sin sticker");
        c2.Linea("sticker=marenova"); c2.Linea("lado=arriba");
        Ok(!Stickers.Activo(c2), "en la barra de arriba no sale el sticker");
        Ok(Paquetes.FamiliaDe("Claude_18.35363.2.0_x64__pzs8sxrjxfjjc") == "Claude_pzs8sxrjxfjjc" && Paquetes.FamiliaDe("raro") == null
            && Paquetes.Estable(@"C:\Windows\notepad.exe") == null && Paquetes.Estable(@"C:\Program Files\WindowsApps\NoExiste_1.0.0.0_x64__abc\app.exe") == null,
            "las apps de la Tienda se reconocen por su familia, sin la versión");
        string ds = @"C:\Users\x\AppData\Local\Discord\";
        Ok(Ventanas.MismaApp(ds + "Discord.exe", ds + @"app-1.0.9272\Discord.exe") && Ventanas.MismaApp(ds + "Update.exe", ds + @"app-1.0.9272\Discord.exe")
            && !Ventanas.MismaApp(ds + "Discord.exe", @"C:\Otra\app-1.0\Discord.exe") && !Ventanas.MismaApp(@"C:\Windows\notepad.exe", ds + @"app-1.0.9272\Discord.exe")
            && !Ventanas.MismaApp(ds + "Discord.exe", ds + @"otra\Discord.exe"),
            "Discord abierto se reconoce aunque su acceso abra el lanzador");
        // Un acceso soltado desde el escritorio pasa a la carpeta de Lateral y vuelve al quitarlo (en carpetas de prueba).
        string escAntes = DelEscritorio.Escritorio, pubAntes = DelEscritorio.Publico, raiz = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lateral_esc_" + Guid.NewGuid().ToString("N"));
        try
        {
            string esc = System.IO.Path.Combine(raiz, "Escritorio"), lat = System.IO.Path.Combine(raiz, "Lateral");
            Directory.CreateDirectory(esc); Directory.CreateDirectory(lat);
            DelEscritorio.Escritorio = esc;
            string acc = System.IO.Path.Combine(esc, "Juego.lnk"), doc = System.IO.Path.Combine(esc, "notas.txt");
            File.WriteAllText(acc, "x"); File.WriteAllText(doc, "x");
            Ok(DelEscritorio.EnElEscritorio(acc) && !DelEscritorio.EnElEscritorio(doc) && !DelEscritorio.EnElEscritorio(System.IO.Path.Combine(lat, "Juego.lnk")),
                "solo los accesos sueltos en el escritorio se quitan de ahí");
            string g = DelEscritorio.Guardar(acc, lat);
            Ok(g != null && !File.Exists(acc) && File.Exists(g) && DelEscritorio.EsGuardado(g, lat) && !DelEscritorio.EsGuardado(acc, lat),
                "el acceso del escritorio pasa a la carpeta escritorio de Lateral");
            File.WriteAllText(acc, "otro");   // mientras, apareció otro con el mismo nombre en el escritorio
            string v = DelEscritorio.Devolver(g);
            Ok(v != null && !File.Exists(g) && File.Exists(acc) && System.IO.Path.GetFileName(v) == "Juego (2).lnk",
                "al quitarlo de la barra vuelve al escritorio sin pisar otro con su nombre");
            // Uno del escritorio público (lo que un instalador deja "para todos") también sale, y vuelve allá.
            string pub = System.IO.Path.Combine(raiz, "Publico");
            Directory.CreateDirectory(pub);
            DelEscritorio.Publico = pub;
            string pacc = System.IO.Path.Combine(pub, "Remoto.lnk");
            File.WriteAllText(pacc, "x");
            string pg = DelEscritorio.EnElEscritorio(pacc) ? DelEscritorio.Guardar(pacc, lat) : null;
            Ok(pg != null && !File.Exists(pacc) && DelEscritorio.EsGuardado(pg, lat) && pg.StartsWith(DelEscritorio.CarpetaPublico(lat), StringComparison.OrdinalIgnoreCase),
                "un acceso del escritorio público también sale y se guarda aparte");
            string pv = DelEscritorio.Devolver(pg);
            Ok(pv != null && File.Exists(pacc) && !File.Exists(System.IO.Path.Combine(esc, "Remoto.lnk")),
                "el del escritorio público vuelve al público, no al de la persona");
        }
        finally { DelEscritorio.Escritorio = escAntes; DelEscritorio.Publico = pubAntes; try { Directory.Delete(raiz, true); } catch { } }
        // Pantalla completa: un video de Opera/Chrome sigue marcado como maximizado; Codex maximizado no se confunde.
        var monPc = new Win.RECT { L = 0, T = 0, R = 1920, B = 1080 };
        var exacta = new Win.RECT { L = 0, T = 0, R = 1920, B = 1080 };
        var maxi = new Win.RECT { L = -9, T = -9, R = 1929, B = 1089 };
        var chica = new Win.RECT { L = 100, T = 100, R = 900, B = 700 };
        Ok(Barra.EsPantallaCompleta(true, 0x170B0000, exacta, monPc, 2)            // Opera con un video de YouTube
            && Barra.EsPantallaCompleta(false, 0x160B0000, exacta, monPc, 0)      // un juego en ventana sin bordes
            && Barra.EsPantallaCompleta(true, 0x17CF0000, maxi, monPc, 3)         // un juego de verdad (Direct3D)
            && !Barra.EsPantallaCompleta(true, 0x170B0000, maxi, monPc, 2)        // maximizada sin título que se sale del monitor
            && !Barra.EsPantallaCompleta(true, 0x170B0000, exacta, monPc, 0)      // maximizada justa, pero Windows no ve pantalla completa
            && !Barra.EsPantallaCompleta(true, 0x17CF0000, maxi, monPc, 2)        // maximizada normal, con barra de título
            && !Barra.EsPantallaCompleta(false, 0x160B0000, chica, monPc, 2),     // sin título pero chica
            "un video en pantalla completa se reconoce aunque el navegador siga maximizado, y una app maximizada no");
        // La tarea de inicio: abre este .exe con --inicio, sin límite de tiempo, con prioridad normal y solo para esta persona.
        string tx = ConWindows.TareaXml(@"C:\Prog & Co\Lateral.exe", @"PC\Ana");
        Ok(tx.Contains("<Command>C:\\Prog &amp; Co\\Lateral.exe</Command>") && tx.Contains("<Arguments>--inicio</Arguments>")
            && tx.Contains("<WorkingDirectory>C:\\Prog &amp; Co</WorkingDirectory>") && tx.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>")
            && tx.Contains("<Priority>4</Priority>") && tx.Contains("<LogonTrigger><Enabled>true</Enabled><UserId>PC\\Ana</UserId>")
            && tx.Contains("<RunLevel>LeastPrivilege</RunLevel>") && !tx.Contains("& Co"),
            "la tarea de inicio abre Lateral al iniciar sesión, sin límite de tiempo y sin pedir administrador");
        // Con una app de la Tienda que trae Windows (la Calculadora), una ruta de una versión vieja se pasa a su dirección fija.
        string calc = Paquetes.ExeDe("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App");
        if (calc != null && calc.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            var partes = calc.Split('\\');
            int k = Array.FindIndex(partes, x => x.Equals("WindowsApps", StringComparison.OrdinalIgnoreCase)) + 1;
            var vieja = (string[])partes.Clone();
            vieja[k] = "Microsoft.WindowsCalculator_1.0.0.0_x64__8wekyb3d8bbwe";
            Ok(Paquetes.Estable(string.Join("\\", vieja)) == @"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
                "una app de la Tienda que se actualizó se sigue encontrando");
        }
        var c3 = new Config(dir);
        bool deFabrica = c3.IconoBandeja;
        c3.Linea("iconoBandeja=no");
        Ok(deFabrica && !c3.IconoBandeja && Array.IndexOf(c3.Lineas(), "iconoBandeja=no") >= 0, "el ícono de la bandeja viene encendido y se puede apagar");
    }

    public static int Datos(string dirArg)
    {
        string dir = null;
        try
        {
            dir = Preparar(dirArg);
            // Ajustes: por defecto, guardar y leer.
            var c = Config.Cargar(dir);
            Ok(c.Estilo == "rgb" && c.Tamano == 52 && c.Esconder && !c.Actualizar && c.Lado == "derecha", "sin ajustes.txt usa los valores por defecto");
            c.Estilo = "neon"; c.Acento = "#12AB34"; c.Tamano = 64; c.Lado = "izquierda"; c.Velocidad = 9.5; c.Nombres = "siempre"; c.Monitor = "\\\\.\\DISPLAY2"; c.Zoom = false;
            c.Guardar();
            var c2 = Config.Cargar(dir);
            Ok(c2.Estilo == "neon" && c2.Acento == "#12AB34" && c2.Tamano == 64 && c2.Lado == "izquierda" && c2.Velocidad == 9.5 && c2.Nombres == "siempre"
                && c2.Monitor == "\\\\.\\DISPLAY2" && !c2.Zoom, "los ajustes se guardan y se leen igual");
            Ok(File.Exists(Path.Combine(dir, "ajustes.txt")) && !File.Exists(Path.Combine(dir, "ajustes.txt.tmp")), "no queda el archivo temporal");

            // Líneas malas: se ignoran y se queda el valor por defecto.
            File.WriteAllLines(Path.Combine(dir, "ajustes.txt"), new[] { "estilo=morado", "tamano=999", "zoom=quizas", "basura sin igual", "=sin clave",
                "opacidad=-5", "acento=#XYZ123", "lado=izquierda", "velocidad=abc", "retrasoMostrar=200", Archivo.Fin });
            var c3 = Config.Cargar(dir);
            Ok(c3.Estilo == "rgb" && c3.Tamano == 52 && c3.Zoom && c3.Opacidad == 90 && c3.Acento == "#6E82FF" && c3.Velocidad == 6, "las líneas malas se ignoran");
            Ok(c3.Lado == "izquierda" && c3.RetrasoMostrar == 200, "las líneas buenas junto a las malas sí se leen");

            // Archivo cortado: se usa el .bak.
            var c4 = Config.Cargar(dir); c4.Estilo = "gx"; c4.Guardar();
            c4.Estilo = "claro"; c4.Guardar();   // ahora el .bak tiene gx
            Cortar(Path.Combine(dir, "ajustes.txt"));
            Ok(Config.Cargar(dir).Estilo == "gx", "ajustes.txt cortado: se lee el .bak");

            // Restablecer.
            var c5 = Config.Cargar(dir); c5.UltimaBusqueda = new DateTime(2026, 1, 2); c5.Tamano = 40; c5.Restablecer();
            Ok(c5.Tamano == 52 && c5.Estilo == "rgb" && c5.UltimaBusqueda == new DateTime(2026, 1, 2), "restablecer vuelve a lo de fábrica (menos la última búsqueda)");

            // El borde animado: de fábrica solo con la barra abierta; los ajustes de antes (sin versión) se pasan a eso.
            Ok(new Config(dir).Animar == "abierta", "de fábrica el borde solo se anima con la barra abierta");
            File.WriteAllLines(Path.Combine(dir, "ajustes.txt"), new[] { "estilo=rgb", "animar=siempre", Archivo.Fin });
            var cAnim = Config.Cargar(dir);
            Ok(cAnim.Animar == "abierta", "unos ajustes de una versión anterior con «Siempre» pasan a «Solo abierta»");
            cAnim.Animar = "siempre"; cAnim.Guardar();
            Ok(Config.Cargar(dir).Animar == "siempre" && File.ReadAllLines(Path.Combine(dir, "ajustes.txt")).Contains("version=" + Config.VersionActual), "y si después eliges «Siempre», se respeta");
            File.WriteAllLines(Path.Combine(dir, "ajustes.txt"), new[] { "animar=nunca", Archivo.Fin });
            Ok(Config.Cargar(dir).Animar == "nunca", "«Nunca» no se toca al actualizar");
            File.Delete(Path.Combine(dir, "ajustes.txt")); File.Delete(Path.Combine(dir, "ajustes.txt.bak"));

            // El muelle: avanza según el tiempo que pasó y baja de ritmo si la PC no alcanza.
            Ok(Math.Abs(Barra.AvanceDeMuelle(1000.0 / 60) - 0.3) < 1e-9, "el muelle avanza 0.3 por cada cuadro de 60 por segundo");
            Ok(Math.Abs(Barra.AvanceDeMuelle(2000.0 / 60) - (1 - 0.7 * 0.7)) < 1e-9, "un paso del doble de tiempo avanza lo mismo que dos pasos seguidos");
            Ok(Barra.AvanceDeMuelle(100000) < 1 && Barra.AvanceDeMuelle(0) > 0, "y nunca se pasa de su destino ni se queda parado");
            Ok(Barra.IntervaloDeMuelle(false).TotalMilliseconds >= 15 && Barra.IntervaloDeMuelle(true).TotalMilliseconds >= 30, "el muelle no pasa de unos 60 pasos por segundo (30 en una PC lenta)");
            Ok(!Barra.MuelleLento(false, 0.35) && Barra.MuelleLento(false, 0.9) && Barra.MuelleLento(true, 0.45) && !Barra.MuelleLento(true, 0.15),
                "baja a 30 si Lateral ocupa más de 0.6 de un núcleo y solo vuelve a 60 cuando le sobra");
            Ok(Barra.AvisoDeVentana(1) && Barra.AvisoDeVentana(2) && Barra.AvisoDeVentana(4) && Barra.AvisoDeVentana(0x8004) && Barra.AvisoDeVentana(13) && !Barra.AvisoDeVentana(6) && !Barra.AvisoDeVentana(12),
                "los avisos de ventana abierta, cerrada o al frente ponen al día los puntos; los demás no");

            // Apps: agregar, guardar y leer.
            var l = Lista.Cargar(dir);
            Ok(!l.Existia && l.Items.Count == 0, "sin lateral.txt es la primera vez");
            l.Agregar(l.Crear(Sys("notepad.exe")), 0);
            l.Agregar(Elemento.Sep(), 1);
            l.Agregar(l.Crear(Sys("cmd.exe")), 2);
            l.Agregar(l.Crear(Environment.GetFolderPath(Environment.SpecialFolder.Windows)), 0);
            Ok(l.Items.Count == 4 && l.Items[0].Nombre.Equals("Windows", StringComparison.OrdinalIgnoreCase) && l.Items[1].Nombre == "notepad" && l.Items[2].Separador, "agregar en un lugar");
            Ok(File.Exists(l.RutaIcono(l.Items[1])) && File.Exists(l.RutaIcono(l.Items[0])), "cada app nueva tiene su ícono en la caché");
            l.Guardar();
            var l2 = Lista.Cargar(dir);
            Ok(l2.Existia && Lineas(l2) == Lineas(l), "las apps se guardan y se leen igual");

            // Reordenar y quitar.
            l2.Mover(3, 0);
            Ok(l2.Items[0].Nombre == "cmd" && l2.Items[1].Nombre.Equals("Windows", StringComparison.OrdinalIgnoreCase), "reordenar hacia arriba");
            l2.Mover(0, 3);
            Ok(l2.Items[3].Nombre == "cmd" && l2.Items[0].Nombre.Equals("Windows", StringComparison.OrdinalIgnoreCase), "reordenar hacia abajo");
            l2.Mover(0, 9); l2.Mover(-1, 0);
            Ok(l2.Items.Count == 4, "mover fuera de rango no hace nada");
            string icoNotepad = l2.RutaIcono(l2.Items[1]);
            l2.Items.Add(new Elemento { Nombre = "otro notepad", Icono = l2.Items[1].Icono, Ruta = Sys("notepad.exe") });
            l2.Quitar(1);
            Ok(File.Exists(icoNotepad), "quitar una app deja el ícono si otra lo usa");
            l2.Quitar(l2.Items.Count - 1);
            Ok(!File.Exists(icoNotepad) && l2.Items.Count == 3, "quitar la última que lo usaba borra el ícono");
            l2.Quitar(0); l2.Quitar(0);
            Ok(l2.Items.Count == 1 && l2.Items[0].Nombre == "cmd", "quitar un separador");

            // Líneas malas en lateral.txt.
            File.WriteAllLines(Path.Combine(dir, "lateral.txt"), new[] { "# comentario", "solo|dos", "a|b|", "x|y|C:\\z|w", "Bueno|b.png|C:\\bueno.exe", "---", "", "   ", "Otro||C:\\otro.exe", Archivo.Fin });
            var l3 = Lista.Cargar(dir);
            Ok(l3.Items.Count == 3 && l3.Items[0].Nombre == "Bueno" && l3.Items[1].Separador && l3.Items[2].Icono == "", "las líneas malas de lateral.txt se ignoran");

            // lateral.txt cortado: se usa el .bak.
            var l4 = new Lista(dir); l4.Items.Add(new Elemento { Nombre = "A", Ruta = "C:\\a.exe" }); l4.Guardar();
            l4.Items.Add(new Elemento { Nombre = "B", Ruta = "C:\\b.exe" }); l4.Items.Add(new Elemento { Nombre = "C", Ruta = "C:\\c.exe" }); l4.Guardar();
            Cortar(Path.Combine(dir, "lateral.txt"));
            var l5 = Lista.Cargar(dir);
            Ok(l5.Items.Count == 1 && l5.Items[0].Nombre == "A", "lateral.txt cortado: se leen las apps del .bak");
            File.Delete(Path.Combine(dir, "lateral.txt.bak"));
            Ok(Lista.Cargar(dir).Items.Count >= 0, "cortado y sin .bak: no truena");
            Ok(new Elemento { Ruta = "C:\\no\\existe.exe" }.Falta &&!new Elemento { Ruta = Sys("notepad.exe") }.Falta
                && !new Elemento { Ruta = "steam://rungameid/123" }.Falta && !new Elemento { Ruta = "%WINDIR%\\notepad.exe" }.Falta, "sabe qué apps ya no existen");

            // Importar la barra.txt vieja.
            string vieja = Path.Combine(dir, "barra-vieja");
            Directory.CreateDirectory(Path.Combine(vieja, "iconos"));
            Png(Path.Combine(vieja, "iconos", "Juego.png"), Colors.OrangeRed, 128);
            Png(Path.Combine(vieja, "absoluto.png"), Colors.SeaGreen, 128);
            File.WriteAllLines(Path.Combine(vieja, "barra.txt"), new[] {
                "# Nombre|icono|ruta", "ocultar=0", "borde=#22AAFF", "velocidad=8",
                "Juego|iconos\\Juego.png|" + Sys("notepad.exe"),
                "Absoluto|" + Path.Combine(vieja, "absoluto.png") + "|" + Sys("cmd.exe"),
                "---",
                "Sin ícono|iconos\\noexiste.png|" + Sys("notepad.exe"),
                "Rota|x.png|" }, new UTF8Encoding(true));
            var l6 = new Lista(Path.Combine(dir, "importada"));
            var c6 = new Config(l6.Dir);
            int n = l6.Importar(Path.Combine(vieja, "barra.txt"), c6);
            Ok(n == 3 && l6.Items.Count == 4 && l6.Items[2].Separador, "importa 3 apps y el separador de barra.txt");
            Ok(!c6.Esconder && c6.Estilo == "neon" && c6.Acento == "#22AAFF" && c6.Velocidad == 8, "importa ocultar, borde y velocidad");
            bool iconosCopiados = true;
            foreach (var e in l6.Items) if (!e.Separador && (!File.Exists(l6.RutaIcono(e)) || !l6.RutaIcono(e).StartsWith(l6.CarpetaIconos))) iconosCopiados = false;
            Ok(iconosCopiados, "los íconos quedan copiados en su caché (y el que faltaba se saca del exe)");
            Ok(l6.Items[0].Icono != l6.Items[3].Icono, "dos apps con la misma ruta no comparten el ícono importado");
            var px = PixelCentral(l6.RutaIcono(l6.Items[0]));
            Ok(px.R > 200 && px.G < 120, "el ícono importado es el de la barra vieja");

            // Exportar y volver a importar en otra barra: mismas apps, separadores, íconos y "como administrador".
            l6.Items[1].Admin = true;
            string exportada = Path.Combine(dir, "exportada", "mis apps.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(exportada));
            int ne = l6.Exportar(exportada);
            var l7 = new Lista(Path.Combine(dir, "reimportada"));
            int ni = l7.Importar(exportada, null);
            bool iguales = ne == 3 && ni == 3 && l7.Items.Count == l6.Items.Count;
            for (int i = 0; iguales && i < l6.Items.Count; i++)
                iguales = l7.Items[i].Separador == l6.Items[i].Separador && l7.Items[i].Nombre == l6.Items[i].Nombre
                    && l7.Items[i].Ruta == l6.Items[i].Ruta && l7.Items[i].Admin == l6.Items[i].Admin;
            Ok(iguales, "exportar y volver a importar deja la misma barra");
            Ok(File.Exists(Path.Combine(dir, "exportada", "mis apps_iconos", l6.Items[0].Icono)) && !File.ReadAllText(exportada).Contains(l6.CarpetaIconos),
                "los íconos se exportan a su carpeta, con rutas relativas");
            var px7 = PixelCentral(l7.RutaIcono(l7.Items[0]));
            Ok(px7.R > 200 && px7.G < 120, "el ícono reimportado es el mismo");

            // Actualizador: firmas, versiones e instalar encima.
            ProbarActualizador(dir);
            ProbarPortapapeles(dir);
            ProbarAvisosDeAudio();
            ProbarTopes(dir);
            ProbarOrdenDeCarpeta(dir);
            ProbarConsumo();
            ProbarMusica();
            ProbarMateriales(dir);
        }
        catch (Exception ex) { return Fallo(dir ?? dirArg, "prueba-datos", ex); }
        return Terminar(dir, "prueba-datos");
    }

    static void Cortar(string ruta)
    {
        var b = File.ReadAllBytes(ruta);
        var m = new byte[b.Length / 2];
        Array.Copy(b, m, m.Length);
        File.WriteAllBytes(ruta, m);
    }

    static Color PixelCentral(string png)
    {
        var bi = new BitmapImage();
        using (var f = File.OpenRead(png)) { bi.BeginInit(); bi.StreamSource = f; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); }
        var c = new FormatConvertedBitmap(bi, PixelFormats.Bgra32, null, 0);
        var px = new byte[4];
        c.CopyPixels(new Int32Rect(c.PixelWidth / 2, c.PixelHeight / 2, 1, 1), px, 4, 0);
        return Color.FromArgb(px[3], px[2], px[1], px[0]);
    }

    static void ProbarActualizador(string dir)
    {
        var paquete = Encoding.UTF8.GetBytes("un zip cualquiera");
        using (var rsa = Actualizador.NuevoRsa())
        {
            string pub = rsa.ToXmlString(false);
            var firma = rsa.SignData(paquete, "SHA256");
            Ok(Actualizador.FirmaValida(paquete, firma, pub), "una firma buena se acepta");
            paquete[0] ^= 1;
            Ok(!Actualizador.FirmaValida(paquete, firma, pub), "un zip cambiado después de firmar se rechaza");
            paquete[0] ^= 1;
            using (var otra = Actualizador.NuevoRsa())
                Ok(!Actualizador.FirmaValida(paquete, otra.SignData(paquete, "SHA256"), pub), "una firma de otra llave se rechaza");
            Ok(!Actualizador.FirmaValida(paquete, firma, ""), "sin llave pública no se acepta nada");
        }
        Ok(!string.IsNullOrEmpty(Actualizador.LlavePublica), "trae la llave pública del autor");
        Ok(Actualizador.LeerVersion("v1.2") > new Version(1, 1, 0, 0) && Actualizador.LeerVersion("basura") == null, "lee el número de versión de GitHub");
        string inst = Path.Combine(dir, "instalada"), nueva = Path.Combine(dir, "nueva", "Lateral");
        Directory.CreateDirectory(inst); Directory.CreateDirectory(nueva);
        File.WriteAllText(Path.Combine(inst, "Lateral.exe"), "vieja");
        File.WriteAllText(Path.Combine(inst, "lateral.txt"), "mis apps");
        File.WriteAllText(Path.Combine(nueva, "Lateral.exe"), "nueva");
        File.WriteAllText(Path.Combine(nueva, "LEEME.txt"), "léeme");
        string err = Actualizador.Instalar(nueva, inst);
        Ok(err == null && File.ReadAllText(Path.Combine(inst, "Lateral.exe")) == "nueva" && File.ReadAllText(Path.Combine(inst, "Lateral_anterior.exe")) == "vieja",
            "la actualización deja el exe nuevo y guarda el anterior");
        Ok(File.ReadAllText(Path.Combine(inst, "lateral.txt")) == "mis apps" && File.Exists(Path.Combine(inst, "LEEME.txt")), "la actualización no toca tus apps");
    }

    // ================================================================ --prueba-iconos
    public static int Iconos(string dirArg)
    {
        string dir = null;
        try
        {
            dir = Preparar(dirArg);
            string cache = Path.Combine(dir, "iconos"), fuentes = Path.Combine(dir, "fuentes");
            Directory.CreateDirectory(fuentes);
            var casos = new List<KeyValuePair<string, string>>();
            casos.Add(new KeyValuePair<string, string>("exe (notepad.exe)", Sys("notepad.exe")));
            string lnk = Path.Combine(fuentes, "Bloc de notas.lnk");
            Acceso(lnk, Sys("notepad.exe"));
            casos.Add(new KeyValuePair<string, string>("acceso .lnk", lnk));
            string urlEpic = Path.Combine(fuentes, "Juego de Epic.url");
            File.WriteAllLines(urlEpic, new[] { "[InternetShortcut]", "URL=com.epicgames.launcher://apps/prueba?action=launch", "IconIndex=0", "IconFile=" + Sys("cmd.exe") });
            casos.Add(new KeyValuePair<string, string>(".url estilo Epic (IconFile = un .exe)", urlEpic));
            string png = Path.Combine(fuentes, "rojo.png"), ico = Path.Combine(fuentes, "juego.ico");
            Png(png, Color.FromRgb(0xE0, 0x20, 0x30), 64);
            Ico(ico, png);
            string urlSteam = Path.Combine(fuentes, "Juego de Steam.url");
            File.WriteAllLines(urlSteam, new[] { "[InternetShortcut]", "URL=steam://rungameid/123", "IconIndex=0", "IconFile=" + ico });
            casos.Add(new KeyValuePair<string, string>(".url estilo Steam (IconFile = un .ico)", urlSteam));
            casos.Add(new KeyValuePair<string, string>("carpeta", Environment.GetFolderPath(Environment.SpecialFolder.Windows)));
            casos.Add(new KeyValuePair<string, string>("imagen PNG (Cambiar ícono)", png));
            casos.Add(new KeyValuePair<string, string>("archivo .txt", Path.Combine(dir, "resultado_previo.txt")));
            File.WriteAllText(Path.Combine(dir, "resultado_previo.txt"), "hola");
            foreach (var c in casos)
            {
                var sw = Stopwatch.StartNew();
                string nombre = global::Iconos.Guardar(c.Value, cache);
                sw.Stop();
                string ruta = nombre == null ? null : Path.Combine(cache, nombre);
                bool ok = ruta != null && File.Exists(ruta);
                int lado = 0; double lleno = 0;
                if (ok) Medir(ruta, out lado, out lleno);
                Ok(ok && lado >= 32 && lleno > 0.15, string.Format("{0}: {1} ({2} px, {3:P0} con dibujo, {4} ms)", c.Key, nombre ?? "sin ícono", lado, lleno, sw.ElapsedMilliseconds));
                if (ok) File.Copy(ruta, Path.Combine(dir, Limpio(c.Key) + ".png"), true);
            }
            var rojo = PixelCentral(Path.Combine(dir, Limpio(casos[3].Key) + ".png"));
            Ok(rojo.R > 180 && rojo.G < 90, "el .url de Steam usa el .ico de su IconFile");
            var sw2 = Stopwatch.StartNew();
            var b = global::Iconos.Cargar(Path.Combine(dir, Limpio(casos[0].Key) + ".png"), 64);
            sw2.Stop();
            Ok(b != null && b.PixelWidth == 64 && b.IsFrozen, string.Format("cargar un ícono de la caché a 64 px ({0} ms)", sw2.ElapsedMilliseconds));
        }
        catch (Exception ex) { return Fallo(dir ?? dirArg, "prueba-iconos", ex); }
        return Terminar(dir, "prueba-iconos");
    }

    static string Limpio(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s) sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
        return sb.ToString();
    }

    // Lado del PNG y qué parte tiene dibujo (no transparente).
    static void Medir(string ruta, out int lado, out double lleno)
    {
        var bi = new BitmapImage();
        using (var f = File.OpenRead(ruta)) { bi.BeginInit(); bi.StreamSource = f; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); }
        var c = new FormatConvertedBitmap(bi, PixelFormats.Bgra32, null, 0);
        lado = c.PixelWidth;
        var px = new byte[c.PixelWidth * c.PixelHeight * 4];
        c.CopyPixels(px, c.PixelWidth * 4, 0);
        int n = 0;
        for (int i = 3; i < px.Length; i += 4) if (px[i] > 16) n++;
        lleno = n / (double)(c.PixelWidth * c.PixelHeight);
    }

    // ================================================================ --vista
    // Un PNG por estilo con las tres formas a la derecha y a la izquierda, abierta y escondida (la franja).
    public static int Vista(string dirArg)
    {
        string dir = null;
        try
        {
            dir = Preparar(dirArg);
            var apps = Muestra(Path.Combine(dir, "_datos"));
            foreach (var estilo in Config.Estilos)
            {
                var fila = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10) };
                foreach (var lado in new[] { "derecha", "izquierda" })
                    foreach (var forma in Config.Formas)
                    {
                        var c = new Config(apps.Dir) { Estilo = estilo, Forma = forma, Lado = lado, Acento = "#28D7C4" };
                        var celda = new StackPanel { Margin = new Thickness(8, 0, 8, 0) };
                        celda.Children.Add(new TextBlock { Text = forma + " · " + lado, Foreground = Brushes.White, FontSize = 12, Margin = new Thickness(0, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Center });
                        var par = new StackPanel { Orientation = Orientation.Horizontal };
                        var abierta = Abierta(c, apps);
                        var franja = Franja(c, apps);
                        if (lado == "derecha") { par.Children.Add(abierta); par.Children.Add(franja); }
                        else { par.Children.Add(franja); par.Children.Add(abierta); }
                        celda.Children.Add(par);
                        fila.Children.Add(celda);
                    }
                Guardar(Fondo(fila, estilo), Path.Combine(dir, "vista_" + estilo + ".png"));
            }
            // Detalles: primera vez, nombres siempre visibles e íconos grandes, y la app que falta.
            var otras = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10) };
            var vacia = new Lista(Path.Combine(dir, "_vacia"));
            otras.Children.Add(Abierta(new Config(vacia.Dir), vacia));
            otras.Children.Add(Abierta(new Config(apps.Dir) { Estilo = "oscuro", Forma = "redondeada", Nombres = "siempre", Tamano = 40 }, apps));
            otras.Children.Add(Abierta(new Config(apps.Dir) { Estilo = "claro", Forma = "redondeada", Tamano = 72, Opacidad = 100 }, apps));
            otras.Children.Add(Abierta(new Config(apps.Dir) { Estilo = "neon", Acento = "#FF7A1A", Tamano = 32, Opacidad = 60 }, apps));
            Guardar(Fondo(otras, "otras"), Path.Combine(dir, "vista_otras.png"));
            // El efecto muelle con el mouse sobre el tercer ícono, en varios estilos y a los dos lados.
            var muelle = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10) };
            muelle.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "rgb" }, apps, 2));
            muelle.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "cristal", Acento = "#8E5CFF", Tamano = 40 }, apps, 4));
            muelle.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "cristal_blanco", Forma = "redondeada", Lado = "izquierda" }, apps, 1));
            Guardar(Fondo(muelle, "muelle"), Path.Combine(dir, "vista_muelle.png"));
            // Barras de arriba y abajo (se arman verticales y se giran), una con el efecto muelle.
            var horizontales = new StackPanel { Margin = new Thickness(10) };
            horizontales.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "aurora", Lado = "arriba" }, apps, -1));
            horizontales.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "cristal_oscuro", Acento = "#FF4FA8", Lado = "abajo", Nombres = "siempre", Tamano = 44 }, apps, -1));
            horizontales.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "cristal_blanco", Forma = "redondeada", Lado = "abajo" }, apps, 2));
            Guardar(Fondo(horizontales, "horizontal"), Path.Combine(dir, "vista_horizontal.png"));
            // Los fondos de material, con su mueble y un sticker (ilustrado y pixel art, intercalados).
            var materiales = new StackPanel { Margin = new Thickness(10) };
            for (int m = 0; m < Materiales.Todos.Length; m++)
                materiales.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = Materiales.Todos[m], Forma = "redondeada", Lado = "abajo",
                    Sticker = Stickers.Nombres[m], StickerVersion = m % 2 == 0 ? "ilustrado" : "pixel" }, apps, -1));
            materiales.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "metal", Lado = "arriba" }, apps, -1));
            var paradas = new StackPanel { Orientation = Orientation.Horizontal };
            paradas.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "madera", Lado = "derecha", Sticker = "arboreo" }, apps, -1));
            paradas.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "hielo", Forma = "redondeada", Lado = "izquierda", Sticker = "tempestad", StickerVersion = "pixel" }, apps, 2));
            paradas.Children.Add(ConMuelle(new Config(apps.Dir) { Estilo = "lava", Lado = "derecha", Sticker = "solarion", StickerVersion = "pixel" }, apps, 3));
            materiales.Children.Add(paradas);
            Guardar(Fondo(materiales, "materiales"), Path.Combine(dir, "vista_materiales.png"));
            // La ventana de Ajustes, en español y en inglés.
            foreach (var idioma in new[] { "es", "en" })
            {
                var c = new Config(apps.Dir) { Estilo = idioma == "es" ? "rgb" : "neon", Idioma = idioma };
                T.Idioma = idioma;
                var v = new VentanaAjustes(new Barra(c, apps, true));
                var cont = v.Captura(idioma == "es" ? "apariencia" : "posicion");
                var marco = new Border { Background = v.Background, Width = 860, Height = 700, Child = cont };
                TextElement.SetForeground(marco, v.Foreground); TextElement.SetFontFamily(marco, v.FontFamily); TextElement.SetFontSize(marco, v.FontSize);
                Guardar(marco, Path.Combine(dir, "vista_ajustes_" + idioma + ".png"));
            }
            {
                // Apariencia con un fondo de material y el sticker encendido, entera.
                T.Idioma = "es";
                var v = new VentanaAjustes(new Barra(new Config(apps.Dir) { Estilo = "madera", Idioma = "es", Sticker = "solarion" }, apps, true));
                var cont = v.Captura("apariencia");
                var marco = new Border { Background = v.Background, Width = 860, Height = 2000, Child = cont };
                TextElement.SetForeground(marco, v.Foreground); TextElement.SetFontFamily(marco, v.FontFamily); TextElement.SetFontSize(marco, v.FontSize);
                Guardar(marco, Path.Combine(dir, "vista_ajustes_sticker.png"));
            }
            {
                // La página de Cenit, entera.
                T.Idioma = "es";
                var v = new VentanaAjustes(new Barra(new Config(apps.Dir) { Estilo = "rgb", Idioma = "es" }, apps, true));
                var cont = v.Captura("cenit");
                var marco = new Border { Background = v.Background, Width = 860, Height = 1500, Child = cont };
                TextElement.SetForeground(marco, v.Foreground); TextElement.SetFontFamily(marco, v.FontFamily); TextElement.SetFontSize(marco, v.FontSize);
                Guardar(marco, Path.Combine(dir, "vista_cenit.png"));
            }
            {
                // La página General con los topes de consumo puestos a mano.
                T.Idioma = "es";
                var rec = Topes.Recomendado(Topes.RamDeLaPC(), Environment.ProcessorCount);
                var c = new Config(apps.Dir) { Estilo = "rgb", Idioma = "es", TopesAMano = true, TopeMemoria = rec.MemoriaMB, TopeProcesador = rec.Decimas, VigiaMemoria = rec.VigiaMB, VigiaProcesador = rec.VigiaPct };
                var v = new VentanaAjustes(new Barra(c, apps, true));
                var cont = v.Captura("general");
                var marco = new Border { Background = v.Background, Width = 860, Height = 1050, Child = cont };
                TextElement.SetForeground(marco, v.Foreground); TextElement.SetFontFamily(marco, v.FontFamily); TextElement.SetFontSize(marco, v.FontSize);
                Guardar(marco, Path.Combine(dir, "vista_general.png"));
            }
            foreach (var sec in new[] { "barras", "cenit", "apariencia", "posicion", "apps", "general" })
            {
                // Cada página de Ajustes entera, para la guía de uso (docs\guia_uso).
                T.Idioma = "es";
                var v = new VentanaAjustes(new Barra(new Config(apps.Dir) { Estilo = "rgb", Idioma = "es" }, apps, true));
                var cont = v.Captura(sec);
                var marco = new Border { Background = v.Background, Width = 860, Height = 3000, Child = cont };
                TextElement.SetForeground(marco, v.Foreground); TextElement.SetFontFamily(marco, v.FontFamily); TextElement.SetFontSize(marco, v.FontSize);
                Guardar(marco, Path.Combine(dir, "vista_pagina_" + sec + ".png"));
            }
            {
                // La página de Apps: agregar, importar y exportar.
                T.Idioma = "es";
                var v = new VentanaAjustes(new Barra(new Config(apps.Dir) { Estilo = "rgb", Idioma = "es" }, apps, true));
                var cont = v.Captura("apps");
                var marco = new Border { Background = v.Background, Width = 860, Height = 700, Child = cont };
                TextElement.SetForeground(marco, v.Foreground); TextElement.SetFontFamily(marco, v.FontFamily); TextElement.SetFontSize(marco, v.FontSize);
                Guardar(marco, Path.Combine(dir, "vista_apps.png"));
            }
            {
                // El reproductor de Cenit con una canción de mentira, en un estilo oscuro y uno claro.
                T.Idioma = "es";
                var fila = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var estilo in new[] { "rgb", "cristal_blanco" })
                {
                    var b = new Barra(new Config(apps.Dir) { Estilo = estilo, Idioma = "es" }, apps, true);
                    var sup = new BarraSuperior(b, true);
                    var caja = sup.ArmarReproductor();
                    sup.MostrarPista(PistaDeMuestra(), DateTimeOffset.Now);
                    sup.MostrarApp(new Musica.App { Nombre = "Reproductor" });
                    sup.MostrarPortada(PortadaDeMuestra());
                    fila.Children.Add(new Border { Margin = new Thickness(10), Child = caja });
                }
                Guardar(Fondo(fila, "rgb"), Path.Combine(dir, "vista_reproductor.png"));
            }
            T.Idioma = "auto";
            res.Add("vistas en " + dir);
        }
        catch (Exception ex) { return Fallo(dir ?? dirArg, "vista", ex); }
        return Terminar(dir, "vista");
    }

    // --demo <carpeta> [estilo] [lado]: una barra de verdad en la pantalla por 8 segundos, abierta y con apps de Windows,
    // con su propia carpeta (no toca la tuya). Sirve para ver el vidrio difuminado, que solo existe en el escritorio real.
    public static int Demo(string dir, string estilo, string lado, string forma = "punta", string abrir = "")
    {
        dir = Preparar(dir);
        var apps = Muestra(dir);
        Elemento carpeta = null;
        if (abrir == "carpeta") { carpeta = apps.Crear(CarpetaDeMuestra(dir)); apps.Agregar(carpeta, 0); }
        var c = new Config(dir) { Estilo = estilo, Lado = lado, Forma = forma, Esconder = false, Acento = "#8E5CFF", Tamano = 40 };
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var b = new Barra(c, apps, false);
        b.Iniciar(false, false, false);
        b.Show();
        if (carpeta != null) Barra.Despues(1200, () => b.AbrirCarpeta(carpeta));
        Barra.Despues(8000, Barra.Salir);
        app.Run();
        return 0;
    }

    // Una carpeta con fotos, documentos y una subcarpeta, para el panel de carpetas.
    public static string CarpetaDeMuestra(string dir)
    {
        string c = Path.Combine(dir, "Proyectos");
        Directory.CreateDirectory(Path.Combine(c, "Fotos"));
        Directory.CreateDirectory(Path.Combine(c, "Facturas"));
        var colores = new[] { Color.FromRgb(0xFF, 0x7A, 0x1A), Color.FromRgb(0x2E, 0x9B, 0xFF), Color.FromRgb(0x8E, 0x5C, 0xFF), Color.FromRgb(0x22, 0xC5, 0x7A) };
        for (int i = 0; i < colores.Length; i++)
        {
            var dv = new DrawingVisual();
            using (var g = dv.RenderOpen())
            {
                g.DrawRectangle(new LinearGradientBrush(colores[i], Colors.White, 45), null, new Rect(0, 0, 160, 120));
                g.DrawEllipse(Brushes.White, null, new Point(40 + 20 * i, 40), 18, 18);
            }
            var bmp = new RenderTargetBitmap(160, 120, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            global::Iconos.GuardarPng(bmp, Path.Combine(c, "Foto " + (i + 1) + ".png"));
        }
        File.WriteAllText(Path.Combine(c, "Notas.txt"), "Lateral");
        File.WriteAllText(Path.Combine(c, "Presupuesto.csv"), "a,b 1,2");
        File.WriteAllText(Path.Combine(c, "Fotos", "Viaje.txt"), "viaje");
        string oculto = Path.Combine(c, "oculto.txt");   // escribir encima de un oculto falla: solo la primera vez
        if (!File.Exists(oculto)) { File.WriteAllText(oculto, ""); File.SetAttributes(oculto, FileAttributes.Hidden); }
        return c;
    }

    // Unas apps de Windows para las vistas y la prueba de CPU (más una que ya no existe).
    public static Lista MuestraPublica(string dir) { return Muestra(dir); }

    static Lista Muestra(string dir)
    {
        var l = new Lista(dir);
        foreach (var exe in new[] { "notepad.exe", "cmd.exe", "taskmgr.exe", "mspaint.exe", "calc.exe", "control.exe" })
            if (File.Exists(Sys(exe))) l.Agregar(l.Crear(Sys(exe)), l.Items.Count);
        l.Agregar(Elemento.Sep(), 3);
        l.Agregar(l.Crear(Environment.GetFolderPath(Environment.SpecialFolder.Windows)), l.Items.Count);
        l.Items.Add(new Elemento { Nombre = "Juego borrado", Ruta = "C:\\no\\existe\\juego.exe" });
        l.Guardar();
        return l;
    }

    static FrameworkElement Abierta(Config c, Lista apps)
    {
        var b = new Barra(c, apps, true);
        b.Flujo.Y = 0.12;
        var caja = b.Caja;
        ((Panel)caja.Parent).Children.Remove(caja);
        return new Border { Child = caja, Margin = new Thickness(Barra.MargenFuera) };
    }

    static FrameworkElement ConMuelle(Config c, Lista apps, int indice)
    {
        var b = new Barra(c, apps, true);
        b.Flujo.Y = 0.12;
        var caja = b.Caja;
        ((Panel)caja.Parent).Children.Remove(caja);
        var borde = new SinRecorte { Child = caja, Margin = new Thickness(b.Fuera) };
        if (b.Horizontal) borde.LayoutTransform = new RotateTransform(-90);   // como la gira Colocar()
        borde.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        borde.Arrange(new Rect(borde.DesiredSize));
        borde.UpdateLayout();
        if (indice >= 0) b.EfectoEn(indice);
        return borde;
    }

    // Escondida: solo se ve la franja de 9 px, pegada al borde del monitor.
    static FrameworkElement Franja(Config c, Lista apps)
    {
        var b = new Barra(c, apps, true);
        b.Flujo.Y = 0.12;
        var caja = b.Caja;
        ((Panel)caja.Parent).Children.Remove(caja);
        caja.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        caja.Arrange(new Rect(caja.DesiredSize));
        bool izq = c.Lado == "izquierda";
        var lienzo = new Canvas { Width = Barra.Asoma, Height = caja.Height, ClipToBounds = true };
        Canvas.SetLeft(caja, izq ? Barra.Asoma - caja.Width : 0);
        lienzo.Children.Add(caja);
        // El borde del monitor: una línea gris para ver dónde termina la pantalla.
        var borde = new Border { Width = 2, Background = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)) };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, Barra.MargenFuera, 6, Barra.MargenFuera), VerticalAlignment = VerticalAlignment.Top };
        if (izq) { sp.Children.Add(borde); sp.Children.Add(lienzo); } else { sp.Children.Add(lienzo); sp.Children.Add(borde); }
        return sp;
    }

    static FrameworkElement Fondo(FrameworkElement contenido, string estilo)
    {
        // Un fondo de escritorio con dos colores, para que se note la transparencia.
        var g = new LinearGradientBrush(Color.FromRgb(0x1E, 0x3A, 0x5F), Color.FromRgb(0x6B, 0x3F, 0x6E), 20);
        if (estilo == "claro") g = new LinearGradientBrush(Color.FromRgb(0x5B, 0x8F, 0xC9), Color.FromRgb(0xC9, 0x9B, 0xB8), 20);
        return new Border { Background = g, Child = contenido };
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
    // Una ventana que no es de Lateral: el escritorio.
    public static IntPtr Escritorio() { var h = GetShellWindow(); return h != IntPtr.Zero ? h : GetDesktopWindow(); }

    // Deja correr lo pendiente (cierres, animaciones) un rato.
    public static void Bombear(int ms)
    {
        var fin = DateTime.Now.AddMilliseconds(ms);
        do { Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { })); System.Threading.Thread.Sleep(10); }
        while (DateTime.Now < fin);
    }

    // Una canción de mentira para la vista previa y las pruebas del reproductor (nunca toca lo que suena de verdad).
    public static Musica.Pista PistaDeMuestra()
    {
        return new Musica.Pista
        {
            Titulo = "Un título larguísimo de canción que antes se comía media Cenit (versión extendida en vivo)",
            Artista = "Artista de ejemplo", Album = "Álbum de ejemplo", Suena = true,
            Duracion = TimeSpan.FromSeconds(225), Posicion = TimeSpan.FromSeconds(72), Actualizado = DateTimeOffset.Now,
            PuedeAnterior = true, PuedeSiguiente = true, PuedePausar = true, PuedeAleatorio = true, PuedeRepetir = true, PuedeBuscar = true,
            Aleatorio = true, Repetir = 2
        };
    }

    static BitmapSource PortadaDeMuestra()
    {
        var dv = new DrawingVisual();
        using (var g = dv.RenderOpen())
        {
            g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x5A, 0x6B, 0xFF), Color.FromRgb(0xC2, 0x3B, 0xFF), 45), null, new Rect(0, 0, 168, 168));
            g.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x60, 255, 255, 255)), null, new Point(84, 84), 46, 46);
            g.DrawEllipse(new SolidColorBrush(Color.FromArgb(0xA0, 20, 20, 40)), null, new Point(84, 84), 12, 12);
        }
        var r = new RenderTargetBitmap(168, 168, 96, 96, PixelFormats.Pbgra32);
        r.Render(dv);
        r.Freeze();
        return r;
    }

    public static void Guardar(FrameworkElement v, string ruta)
    {
        v.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        v.Arrange(new Rect(v.DesiredSize));
        v.UpdateLayout();
        var r = new RenderTargetBitmap((int)Math.Ceiling(v.ActualWidth), (int)Math.Ceiling(v.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        global::Iconos.GuardarPng(r, ruta);
    }

    // ================================================================ --prueba-cpu
    // La abre fuera de la pantalla con apps de muestra y mide la CPU de este proceso en cada estado.
    public static int Cpu(string dirArg)
    {
        string dir = null;
        try
        {
            dir = Preparar(dirArg);
            var apps = Muestra(dir);
            var c = new Config(dir) { Estilo = "rgb", Esconder = true, Animar = "siempre" };
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var b = new Barra(c, apps, false);
            b.Iniciar(true, false, false);
            var yo = Process.GetCurrentProcess();
            TimeSpan cpu0 = TimeSpan.Zero; DateTime t0 = DateTime.Now;
            Action inicio = () => { yo.Refresh(); cpu0 = yo.TotalProcessorTime; t0 = DateTime.Now; };
            Func<string, string> fin = nombre =>
            {
                yo.Refresh();
                double p = (yo.TotalProcessorTime - cpu0).TotalMilliseconds / (DateTime.Now - t0).TotalMilliseconds / Environment.ProcessorCount * 100;
                string s = string.Format("{0}: {1:N2} % CPU, memoria {2:N0} MB (privada {3:N0} MB)", nombre, p, yo.WorkingSet64 / 1048576.0, yo.PrivateMemorySize64 / 1048576.0);
                res.Add(s);
                return s;
            };
            BarraSuperior sup = null;
            Action<bool, bool, bool> cenit = (musica, uso, gpu) =>
            {
                c.SupMusica = musica; c.SupCpu = c.SupRam = c.SupVel = c.SupDisco = uso; c.SupGpu = c.SupVram = gpu;
                sup.Aplicar(); Barra.Adelgazar(); inicio();
            };
            var pasos = new List<KeyValuePair<int, Action>>
            {
                new KeyValuePair<int, Action>(2500, () => { Barra.Adelgazar(); inicio(); }),
                new KeyValuePair<int, Action>(8000, () => { fin("rgb escondida (franja, 4 cuadros/s)"); b.Mostrar(false); inicio(); }),
                new KeyValuePair<int, Action>(8000, () => { fin("rgb abierta (20 cuadros/s)"); c.Estilo = "gx"; b.Aplicar(); b.Esconder(false); Barra.Adelgazar(); inicio(); }),
                new KeyValuePair<int, Action>(8000, () => { fin("gx escondida (sin animación)"); b.Mostrar(false); inicio(); }),
                new KeyValuePair<int, Action>(8000, () => { fin("gx abierta (sin animación)"); c.Estilo = "rgb"; c.Animar = "abierta"; b.Aplicar(); b.Esconder(false); Barra.Adelgazar(); inicio(); }),
                new KeyValuePair<int, Action>(8000, () =>
                {
                    fin("rgb escondida con «Animar borde: solo abierta»");
                    // Cenit, con sus relojes andando (fuera de la pantalla, sin apartar espacio).
                    c.Estilo = "gx"; c.Animar = "siempre"; b.Aplicar(); b.Esconder(false);
                    c.Superior = true; c.SupApp = true; c.SupSistema = true; c.SupFecha = true;
                    sup = new BarraSuperior(b, true); sup.Show(); sup.ArrancarRelojes();
                    cenit(false, false, false);
                }),
                new KeyValuePair<int, Action>(8000, () => { fin("Cenit sola (hora, red, volumen)"); cenit(true, false, false); }),
                new KeyValuePair<int, Action>(8000, () => { fin("Cenit + música"); cenit(true, true, false); }),
                new KeyValuePair<int, Action>(8000, () => { fin("Cenit + música + CPU, RAM, red y disco"); cenit(true, true, true); }),
                new KeyValuePair<int, Action>(8000, () => { fin("Cenit + todo, al encender la GPU (carga los contadores una vez)"); inicio(); }),
                new KeyValuePair<int, Action>(20000, () => { fin("Cenit + todo, ya andando (20 s)"); sup.Close(); app.Shutdown(); }),
            };
            int k = 0;
            Action siguiente = null;
            siguiente = () =>
            {
                if (k >= pasos.Count) return;
                var p = pasos[k++];
                Barra.Despues(p.Key, () => { p.Value(); siguiente(); });
            };
            b.Loaded += (s, e) => siguiente();
            app.Run(b);
        }
        catch (Exception ex) { return Fallo(dir ?? dirArg, "prueba-cpu", ex); }
        return Terminar(dir, "prueba-cpu");
    }
}

// ======================================================================= --prueba-barra
// La barra de verdad, fuera de la pantalla: soltar archivos, reordenar, quitar, esconderse a la franja.
partial class Barra
{
    public void Autoprueba(Action<bool, string> ok, string dir)
    {
        Func<int> ancho = () => { Win.RECT r; Win.GetWindowRect(hwnd, out r); return r.R - r.L; };
        int franjaPx = (int)Math.Round(Asoma * escala);
        ok(franja && !abierta, "arranca escondida");
        ok(ancho() == franjaPx, string.Format("escondida, la ventana mide la franja ({0} px)", ancho()));
        Mostrar(false);
        ok(!franja && abierta && ancho() > 60, string.Format("abierta, la ventana mide la barra completa ({0} px)", ancho()));

        int n = Apps.Items.Count;
        string lnk = Path.Combine(dir, "Soltado.lnk"), carpeta = Path.Combine(dir, "Carpeta soltada");
        Directory.CreateDirectory(carpeta);
        var sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var a = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        a.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, a, new object[] { Path.Combine(Environment.SystemDirectory, "notepad.exe") });
        a.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
        AgregarArchivos(new[] { lnk, carpeta }, 1);
        ok(Apps.Items.Count == n + 2 && Apps.Items[1].Ruta == lnk && Apps.Items[2].Ruta == carpeta && Apps.Items[1].Nombre == "Soltado", "soltar dos archivos los agrega donde cayeron");
        ok(File.ReadAllText(Apps.Ruta).Contains(lnk), "y quedan guardados en lateral.txt");
        ok(panel.Children.Count == Apps.Items.Count, "la barra muestra todas las apps");

        panel.UpdateLayout();
        var primero = (FrameworkElement)panel.Children[0];
        string nombre = Apps.Items[0].Nombre;
        ok(Indice(-5) == 0 && Indice(panel.ActualHeight + 50) == panel.Children.Count, "dónde cae algo soltado arriba y abajo de todo");
        Reordenar(primero, panel.ActualHeight + 10);
        ok(Apps.Items[Apps.Items.Count - 1].Nombre == nombre && panel.Children[panel.Children.Count - 1] == primero && primero.Parent == panel, "arrastrar la primera hasta abajo");
        Reordenar(primero, 1);
        ok(Apps.Items[0].Nombre == nombre && panel.Children[0] == primero, "y de regreso hasta arriba");
        var tercero = (FrameworkElement)panel.Children[3];
        double y = tercero.TranslatePoint(new Point(0, tercero.ActualHeight * 0.75), panel).Y;
        Reordenar(primero, y);
        ok(panel.Children.IndexOf(primero) == 3 && Apps.Items[3].Nombre == nombre, "arrastrarla a media barra la deja donde la sueltas");
        bool mismoOrden = true;
        for (int i = 0; i < panel.Children.Count; i++) if (((FrameworkElement)panel.Children[i]).Tag != Apps.Items[i]) mismoOrden = false;
        ok(mismoOrden, "la barra y la lista quedan en el mismo orden");
        bool efectoEnOrden = efectos.Count > 0;
        for (int i = 0; i < efectos.Count; i++) if (panel.Children.IndexOf(efectos[i].El) != i) efectoEnOrden = false;
        ok(efectoEnOrden, "el efecto muelle sigue el orden nuevo (crece el ícono que está bajo el mouse)");
        GuardarApps();
        var leida = Lista.Cargar(Apps.Dir);
        ok(leida.Items[3].Nombre == nombre && leida.Items.Count == Apps.Items.Count, "el orden nuevo se guarda");

        Quitar(Apps.Items[1]);
        ok(Apps.Items.Count == n + 1 && panel.Children.Count == n + 1, "quitar una app");
        AgregarSeparador(2);
        ok(Apps.Items[2].Separador && panel.Children.Count == n + 2, "agregar un separador");

        Esconder(false);
        ok(franja && !abierta && ancho() == franjaPx, "se esconde a la franja");
        bool sueltos = true;
        foreach (var kv in imagenes) if (kv.Key.Source != null) sueltos = false;
        ok(sueltos, "escondida suelta los íconos");
        Aplicar();
        sueltos = imagenes.Count > 0;
        foreach (var kv in imagenes) if (kv.Key.Source != null) sueltos = false;
        ok(sueltos && iconosHechos.Count == 0, "rehacerla escondida (abrir o cerrar una app) no carga íconos que nadie ve");
        Mostrar(false);
        bool cargados = true;
        foreach (var kv in imagenes) if (kv.Key.Source == null) cargados = false;
        ok(cargados && abierta && ancho() > 60, "al abrirse los vuelve a cargar");
        var antes = new Dictionary<Image, ImageSource>();
        foreach (var kv in imagenes) antes[kv.Key] = kv.Key.Source;
        int guardados = iconosHechos.Count;
        Aplicar();
        bool mismos = guardados > 0;
        var fuentes = new HashSet<ImageSource>(antes.Values);
        int reusados = 0;
        foreach (var kv in imagenes) if (fuentes.Contains(kv.Key.Source)) reusados++;
        ok(mismos && reusados >= guardados, string.Format("rehacerla abierta reutiliza los {0} íconos ya leídos (no los vuelve a leer del disco)", reusados));

        Cfg.Lado = "izquierda"; Aplicar(); Esconder(false);
        ok(franja && ancho() == franjaPx && Math.Abs(mover.X - XFranja) < 0.01, "a la izquierda también se esconde a la franja");
        Mostrar(false);
        ok(Math.Abs(mover.X) < 0.01 && ancho() > 60, "y se abre");

        // Efecto muelle: con el mouse sobre un ícono crece a 1.8x y sobresale hacia la pantalla, el de junto a 1.4x,
        // no se enciman, todo cabe en la ventana y al salir el mouse vuelven a su tamaño.
        foreach (var lado in new[] { "derecha", "izquierda", "arriba", "abajo" })
            foreach (int tam in new[] { 32, 52, 72 })
            {
                Cfg.Lado = lado; Cfg.Tamano = tam; Aplicar(); Mostrar(false); UpdateLayout();
                int k = -1;
                for (int i = 0; i + 1 < efectos.Count; i++) if (efectos[i].Icono && efectos[i + 1].Icono) { k = i; break; }
                var el = efectos[k].El;
                mouseY = el.TranslatePoint(new Point(0, el.ActualHeight / 2), panel).Y;
                AplicarEfecto(1); UpdateLayout();
                // En la barra vertical que se arma (giro) se revisa el orden y que sobresalga; en la ventana, que quepa.
                Func<int, Visual, Rect> caja = (i, en) => efectos[i].El.TransformToAncestor(en).TransformBounds(new Rect(0, 0, efectos[i].El.ActualWidth, efectos[i].El.ActualHeight));
                Rect r = caja(k, giro), v = caja(k + 1, giro), w = caja(k, raiz);
                double orillaCaja = OrillaIzq ? Canvas.GetLeft(Caja) + Caja.ActualWidth : Canvas.GetLeft(Caja);
                bool sobresale = OrillaIzq ? r.Right > orillaCaja + 10 : r.Left < orillaCaja - 10;
                bool hor = lado == "arriba" || lado == "abajo";
                ok(Math.Abs(efectos[k].S.ScaleX - ZoomMax) < 0.01 && Math.Abs(efectos[k + 1].S.ScaleX - (1 + (ZoomMax - 1) / 2)) < 0.01 && sobresale
                    && r.Bottom <= v.Top + 0.5 && w.Left >= -0.5 && w.Right <= raiz.Width + 0.5 && w.Top >= -0.5 && w.Bottom <= raiz.Height + 0.5
                    && (hor ? raiz.Width > raiz.Height : raiz.Height > raiz.Width),
                    string.Format("muelle {0} {1} px: crece a {2:0.##}x, el vecino a {3:0.##}x, sobresale y cabe ({4:0},{5:0}–{6:0},{7:0} en {8:0}×{9:0} px)",
                        lado, tam, efectos[k].S.ScaleX, efectos[k + 1].S.ScaleX, w.Left, w.Top, w.Right, w.Bottom, raiz.Width, raiz.Height));
                mouseY = double.NaN; AplicarEfecto(1);
                bool igual = true;
                foreach (var ef in efectos) if (ef.S.ScaleX != 1 || ef.T.Y != 0) igual = false;
                ok(igual, "muelle " + lado + " " + tam + " px: al salir el mouse todo vuelve a su tamaño");
            }
        Cfg.Tamano = 52;

        // Barras de arriba y abajo: la ventana es ancha y escondida se vuelve una franja de 9 px de alto.
        Func<Win.RECT> rect = () => { Win.RECT q; Win.GetWindowRect(hwnd, out q); return q; };
        foreach (var lado in new[] { "arriba", "abajo" })
        {
            Cfg.Lado = lado; Aplicar(); Mostrar(false);
            var q = rect();
            ok(q.R - q.L > q.B - q.T && q.B - q.T > 60, string.Format("barra {0}: abierta es ancha ({1}×{2} px)", lado, q.R - q.L, q.B - q.T));
            Esconder(false);
            q = rect();
            ok(franja && q.B - q.T == franjaPx && q.R - q.L > 100, string.Format("barra {0}: escondida es una franja de {1} px de alto", lado, q.B - q.T));
            Mostrar(false);
        }
        Cfg.Lado = "derecha"; Aplicar();

        Cfg.Esconder = false; Aplicar(); Esconder(false);
        ok(abierta && !franja, "con «siempre visible» no se esconde");
        Cfg.Esconder = true;
        while (Apps.Items.Count > 0) Apps.Quitar(0);
        Aplicar(); Esconder(false);
        ok(abierta && !franja && panel.Children.Count == 1, "sin apps no se esconde y muestra «Suelta aquí tus apps»");
    }

    // Para las vistas: el efecto muelle como si el mouse estuviera sobre el elemento "indice".
    public void EfectoEn(int indice)
    {
        var el = efectos[indice].El;
        mouseY = el.TranslatePoint(new Point(0, el.ActualHeight / 2), panel).Y;
        AplicarEfecto(1);
    }

    // La ventana de Ajustes sin mostrarla: cada clic cambia la barra al momento.
    public void PruebaAjustes(Action<bool, string> ok)
    {
        Apps = Muestra2(Apps.Dir);
        Cfg.Restablecer(); Cfg.Idioma = "es"; Cfg.Esconder = true;
        Aplicar();
        var v = new VentanaAjustes(this);
        Ajustes = v;
        Func<int> ancho = () => { Win.RECT r; Win.GetWindowRect(hwnd, out r); return r.R - r.L; };
        Mostrar(false);
        int antes = ancho();
        v.IrA("posicion");
        ok(Pruebas.Clic(v.Contenido, "Izquierda") && Cfg.Lado == "izquierda", "Ajustes: el lado cambia a la izquierda");
        v.IrA("apariencia");
        ok(Pruebas.Clic(v.Contenido, "Gamer GX") && Cfg.Estilo == "gx" && !Pal.Animado && !tRgb.IsEnabled, "Ajustes: el estilo GX no anima el borde");
        ok(Pruebas.Clic(v.Contenido, "Aurora") && Cfg.Estilo == "aurora" && Pal.Animado && Pruebas.Buscar(v.Contenido, "Velocidad del degradado") != null && Pruebas.Buscar(v.Contenido, "Color de acento") == null,
            "Ajustes: Aurora corre y trae su velocidad, sin color de acento");
        ok(Pruebas.Clic(v.Contenido, "Cristal blanco") && Cfg.Estilo == "cristal_blanco" && !Pal.Animado && Pruebas.Buscar(v.Contenido, "Color de acento") != null, "Ajustes: Cristal blanco usa el color de acento");
        ok(Pruebas.Clic(v.Contenido, "Neón") && Cfg.Estilo == "neon" && Pruebas.Buscar(v.Contenido, "Color de acento") != null, "Ajustes: con el estilo Neón aparece el color de acento");
        ok(Pruebas.Clic(v.Contenido, "Madera") && Cfg.Estilo == "madera" && Pal.Fondo is ImageBrush && Pruebas.Buscar(v.Contenido, "Color de acento") == null
            && Pruebas.Buscar(v.Contenido, "Opacidad del fondo") == null, "Ajustes: Madera es sólida, sin opacidad ni color de acento");
        {
            int sinSticker = ancho();
            Cfg.Sticker = Stickers.Nombres[0]; Aplicar(); v.Rehacer();
            ok(ancho() >= sinSticker, string.Format("Ajustes: con sticker la ventana tiene lugar para él ({0} → {1} px)", sinSticker, ancho()));
            ok(Pruebas.Clic(v.Contenido, "Gaialith") && Cfg.Sticker == "gaialith" && Pruebas.Clic(v.Contenido, "Pixel art") && Cfg.StickerVersion == "pixel",
                "Ajustes: se elige el sticker y su dibujo");
            Cfg.Sticker = ""; Cfg.StickerVersion = "ilustrado"; Aplicar(); v.Rehacer();
        }
        ok(Pruebas.Clic(v.Contenido, "Neón") && Cfg.Estilo == "neon", "Ajustes: de vuelta a Neón");
        ok(Pruebas.Clic(v.Contenido, "Siempre") && Cfg.Nombres == "siempre" && ancho() > antes, string.Format("Ajustes: con nombres siempre visibles la barra se ensancha ({0} → {1} px)", antes, ancho()));
        Cfg.Tamano = 72; CambiarAjustes();
        int grande = ancho();
        Cfg.Tamano = 32; CambiarAjustes();
        ok(ancho() < grande, string.Format("Ajustes: el tamaño de los íconos cambia la barra ({0} → {1} px)", grande, ancho()));
        v.IrA("cenit");
        ok(v.Seccion == "cenit" && Pruebas.Buscar(v.Contenido, "Mostrar Cenit") != null && Pruebas.Buscar(v.Contenido, "App de enfrente") != null && Pruebas.Buscar(v.Contenido, "Uso de la GPU") != null,
            "Ajustes: Cenit tiene su página, junto a las barras");
        v.IrA("general");
        v.IrA("cenit");
        Cfg.CenitLinea = "#000000"; Cfg.CenitFondo = "#FFFFFF"; Cfg.CenitEstilo = "claro";
        ok(Pruebas.Clic(v.Contenido, "Aurora") && Cfg.CenitEstilo == "aurora" && Cfg.CenitLinea == "" && Cfg.CenitFondo == "", "Ajustes: elegir un estilo de Cenit quita los colores sueltos para que se vea");
        Cfg.CenitEstilo = "rgb";
        v.IrA("general");
        ok(Pruebas.Buscar(v.Contenido, "Mostrar Cenit") == null, "Ajustes: Cenit ya no está en General");
        ok(Pruebas.Clic(v.Contenido, "English") && T.Ingles && v.Title == "Lateral — Settings", "Ajustes: cambia a inglés al momento");
        ok(Pruebas.Clic(v.Contenido, "Español") && !T.Ingles, "Ajustes: y de regreso a español");
        var recTopes = Topes.Recomendado(Topes.RamDeLaPC(), Environment.ProcessorCount);
        ok(Pruebas.Buscar(v.Contenido, "Limitar el consumo") != null && Pruebas.Buscar(v.Contenido, "Automáticos") != null && Pruebas.Buscar(v.Contenido, "Procesador como máximo") == null,
            "Ajustes: General tiene los topes de consumo, automáticos de fábrica");
        ok(Pruebas.Clic(v.Contenido, "A mano") && Cfg.TopesAMano && Cfg.TopeMemoria == recTopes.MemoriaMB && Cfg.TopeProcesador == recTopes.Decimas && Cfg.VigiaMemoria == recTopes.VigiaMB
            && Pruebas.Buscar(v.Contenido, "Procesador como máximo") != null && Pruebas.Buscar(v.Contenido, "Memoria física en reposo") != null,
            "Ajustes: «A mano» muestra cada valor y empieza desde lo recomendado para esta PC");
        ok(Pruebas.Clic(v.Contenido, "Automáticos") && !Cfg.TopesAMano && Pruebas.Buscar(v.Contenido, "Procesador como máximo") == null, "Ajustes: y «Automáticos» los vuelve a guardar");
        v.IrA("barras");
        ok(Pruebas.Clic(v.Contenido, "Restablecer ajustes") && Cfg.Estilo == "neon", "Ajustes: restablecer pide un segundo clic");
        ok(Pruebas.Clic(v.Contenido, "¿Seguro?") && Cfg.Estilo == "rgb" && Cfg.Lado == "derecha" && Cfg.Tamano == 52, "Ajustes: con el segundo clic se restablece");
        ok(Apps.Items.Count > 0, "Ajustes: restablecer no borra tus apps");
        foreach (var e in Config.Estilos)
            foreach (var f in Config.Formas) { Cfg.Estilo = e; Cfg.Forma = f; Aplicar(); }
        ok(true, "Ajustes: todos los estilos y formas se aplican sin errores");
        Cfg.Tamano = 60; Cfg.Estilo = "cristal"; CambiarAjustes();

        // Vidrio de verdad (Windows 11 con transparencia): una ventana difuminada justo detrás de la barra abierta.
        bool puede = VidrioPosible && TransparenciaDeWindows();
        Mostrar(false); raiz.UpdateLayout(); ActualizarVidrio();
        ok(Pal.Vidrio == puede && VidrioVisible == puede, "Cristal: " + (puede ? "el vidrio difuminado está detrás de la barra abierta" : "en este Windows se dibuja sólido, sin vidrio"));
        if (puede)
        {
            Win.RECT rb, rv; Win.GetWindowRect(hwnd, out rb); Win.GetWindowRect(vidrio.Handle, out rv);
            ok(rb.L == rv.L && rb.T == rv.T && rb.R == rv.R && rb.B == rv.B, "el vidrio ocupa el mismo lugar que la barra");
            foreach (var f in Config.Formas) { Cfg.Forma = f; Aplicar(); Mostrar(false); }
            ok(VidrioVisible && vidrioFondo != null && vidrioFondo.Clip != null, "el vidrio se recorta con cada forma");
            Ajustes = null; Esconder(false);   // con Ajustes abierto la barra no se esconde
            ok(franja && !VidrioVisible, "escondida, el vidrio también se esconde");
            Mostrar(false); Ajustes = v;
            ok(VidrioVisible, "y vuelve al abrirse");
        }
        v.IrA("apariencia"); v.Rehacer();
        ok(Pruebas.Buscar(v.Contenido, "Difuminar lo de atrás") != null, "Ajustes: los cristales traen «Difuminar lo de atrás»");
        Cfg.Difuminar = false; CambiarAjustes();
        ok(!Pal.Vidrio && !VidrioVisible, "sin «Difuminar» no hay vidrio");
        Cfg.Difuminar = true; CambiarAjustes();
        ok(Pal.Vidrio == puede, "y vuelve al encenderlo");

        // Ajustes minimizada (p. ej. con «Mostrar escritorio») ya no impide que la barra se esconda.
        ok(AjustesALaVista, "con Ajustes a la vista la barra no se esconde");
        v.WindowState = WindowState.Minimized;
        ok(!AjustesALaVista, "con Ajustes minimizada la barra sí puede esconderse");
        v.WindowState = WindowState.Normal;
        ok(Math.Abs(Estilos.Radio(70, 600) - 21) < 0.01 && Estilos.Radio(200, 600) == 22 && Estilos.Radio(10, 600) == 8, "las esquinas redondeadas crecen con el grueso de la barra");

        // Agregar una carpeta desde Ajustes escribiendo su ruta.
        v.IrA("apps");
        ok(Pruebas.Buscar(v.Contenido, "Suelta aquí carpetas o archivos") != null, "Ajustes › Apps tiene dónde soltar carpetas");
        int nAntes = Apps.Items.Count;
        ok(v.AgregarRuta("  ") != null && v.AgregarRuta(@"C:\no\existe\esta\carpeta") != null && Apps.Items.Count == nAntes, "una ruta vacía o que no existe no agrega nada");
        string carpetaRuta = Path.Combine(Apps.Dir, "carpeta por ruta");
        Directory.CreateDirectory(carpetaRuta);
        ok(v.AgregarRuta("\"" + carpetaRuta + "\\\"") == null && Apps.Items.Count == nAntes + 1 && EsCarpeta(Apps.Items[nAntes]), "escribir la ruta de una carpeta (con comillas) la agrega al final");
        Apps.Quitar(nAntes);
        GuardarApps();
        Aplicar();

        // Accesos especiales: la Papelera y PowerShell (normal y como administrador).
        int n0 = Apps.Items.Count;
        ok(Pruebas.Clic(v.Contenido, "Papelera") && Apps.Items.Count == n0 + 1 && Apps.Items[n0].EsPapelera && !Apps.Items[n0].Falta && Apps.Tiene("papelera"),
            "Ajustes: «Papelera» la agrega a la barra");
        ok(papeleraImg != null && Papelera.Elementos() >= 0, "la papelera de la barra sabe si tiene algo");
        ok(Pruebas.Clic(v.Contenido, "PowerShell (admin)") && Apps.Items.Count == n0 + 2 && Apps.Items[n0 + 1].Admin && Apps.Tiene("powershell_admin") && !Apps.Tiene("powershell"),
            "Ajustes: «PowerShell (admin)» la agrega para abrirse como administrador");
        var leido = Elemento.Leer(Apps.Items[n0 + 1].Linea());
        ok(Apps.Items[n0 + 1].Linea().EndsWith("|admin") && leido != null && leido.Admin && Elemento.Leer("a||b.exe") != null && !Elemento.Leer("a||b.exe").Admin,
            "«siempre como administrador» se guarda en lateral.txt y las líneas viejas se siguen leyendo");
        ok(Pruebas.Clic(v.Contenido, "PowerShell") && Apps.Items.Count == n0 + 3 && !Apps.Items[n0 + 2].Admin && File.Exists(Apps.RutaIcono(Apps.Items[n0 + 2])),
            "Ajustes: «PowerShell» la agrega con su ícono");
        Apps.Quitar(n0 + 2); Apps.Quitar(n0 + 1); Apps.Quitar(n0); GuardarApps(); Aplicar();

        // Los .url se abren por su dirección (sin el manejador de Windows, que toca Favoritos).
        string urlPrueba = Path.Combine(Apps.Dir, "juego.url");
        File.WriteAllLines(urlPrueba, new[] { "[{000214A0-0000-0000-C000-000000000046}]", "Prop3=19,0", "[InternetShortcut]", "IDList=", "URL=com.epicgames.launcher://apps/fortnite?action=launch", "IconIndex=0" });
        ok(Accesos.UrlDe(urlPrueba) == "com.epicgames.launcher://apps/fortnite?action=launch" && Accesos.UrlDe(Path.Combine(Apps.Dir, "no-existe.url")) == null && Accesos.UrlDe(@"C:\Windows\notepad.exe") == null,
            "un .url se lee por su dirección");
        try { File.Delete(urlPrueba); } catch { }

        // Más accesos especiales (sin abrirlos: bloquearían o apagarían la computadora).
        int n1 = Apps.Items.Count;
        ok(Pruebas.Clic(v.Contenido, "Bloquear") && Apps.Items.Count == n1 + 1 && Apps.Items[n1].Ruta == "lateral:bloquear" && !Apps.Items[n1].Falta && Apps.Tiene("bloquear"),
            "Ajustes: «Bloquear» se agrega como acceso especial");
        bool yaPanel = Apps.Tiene("panel");
        bool clicTerminal = Pruebas.Clic(v.Contenido, "Terminal");
        ok(clicTerminal && Apps.Tiene("terminal") && Apps.Items.Count == n1 + 2 && (!yaPanel || Pruebas.Buscar(v.Contenido, "Panel de control ✓") != null),
            "Ajustes: «Terminal» se agrega y lo que ya está en la barra sale con ✓");
        ok(Lista.Especiales[0] == "inicio" && Lista.Especiales[1] == "buscar" && Lista.NombreEspecial("inicio") != Lista.NombreEspecial("buscar")
            && Especial.Dibujo("lateral:inicio", Colors.White) is DrawingImage && Especial.Glifo("lateral:buscar") == "\uE721"
            && Apps.CrearEspecial("inicio").Ruta == "lateral:inicio" && !Apps.CrearEspecial("buscar").Falta,
            "Inicio de Windows y Buscar se pueden agregar (sin pulsarlos: abrirían el menú de verdad)");
        ok(Especial.Dibujo("lateral:apagar", Colors.White) is DrawingImage && Especial.Glifo("lateral:terminal") == "\uE756", "los accesos especiales tienen su dibujo");
        Apps.Quitar(n1 + 1); Apps.Quitar(n1); GuardarApps(); Aplicar();

        // Pilas: varias apps en un ícono.
        string bloc = Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\notepad.exe");
        var pila = NuevaPila("Pila de prueba");
        ok(pila != null && EsPila(pila) && Directory.Exists(RutaReal(pila)) && Apps.Items.Contains(pila), "«Nueva pila» crea su carpeta y la pone en la barra");
        ok(AgregarAPila(pila, new[] { bloc, Apps.Dir }) == 2 && Directory.GetFiles(RutaReal(pila), "*.lnk").Length == 2, "soltar apps sobre la pila crea un acceso a cada una");
        string lnkBloc = Directory.GetFiles(RutaReal(pila), "notepad*.lnk").FirstOrDefault();
        ok(lnkBloc != null && string.Equals(Accesos.Destino(lnkBloc), bloc, StringComparison.OrdinalIgnoreCase), "el acceso de la pila apunta a la app");
        var suelta = new Elemento { Nombre = "Bloc suelto", Ruta = bloc };
        Apps.Agregar(suelta, 0); Aplicar();
        MoverAPila(suelta, pila);
        ok(!Apps.Items.Contains(suelta) && Directory.GetFiles(RutaReal(pila)).Length == 3, "«Mover a la pila» la saca de la barra y la mete en la pila");
        Cfg.Carpetas = "explorador";
        Abrir(pila, false);
        ok(CarpetaAbierta && CarpetaElementos == 3, "una pila se abre en su panel aunque las carpetas vayan al Explorador");
        CerrarCarpeta(); Cfg.Carpetas = "barra";
        ok(!EsPila(new Elemento { Nombre = "x", Ruta = Apps.Dir }), "una carpeta cualquiera no es pila");
        Apps.Quitar(Apps.Items.IndexOf(pila)); GuardarApps(); Aplicar();
        try { Directory.Delete(RutaReal(pila), true); } catch { }

        // Apps abiertas: el puntito.
        ok(Ventanas.Abiertas() != null && string.Equals(Ventanas.ExeDe(new Elemento { Nombre = "b", Ruta = bloc }), bloc, StringComparison.OrdinalIgnoreCase)
            && Ventanas.ExeDe(new Elemento { Nombre = "c", Ruta = @"C:\Windows\explorer.exe" }) == null, "sabe qué programa abre cada app (el Explorador no cuenta)");
        string lnkPrueba = Path.Combine(Apps.Dir, "Bloc acceso.lnk");
        Accesos.Crear(lnkPrueba, bloc);
        ok(string.Equals(Ventanas.ExeDe(new Elemento { Nombre = "d", Ruta = lnkPrueba }), bloc, StringComparison.OrdinalIgnoreCase), "y sigue los accesos .lnk hasta su programa");
        var conPunto = new Elemento { Nombre = "Bloc", Ruta = bloc };
        Apps.Agregar(conPunto, 0); Cfg.Indicador = true; Aplicar();
        var antesAbiertas = abiertas;
        abiertas = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase) { { bloc, new List<IntPtr> { new IntPtr(1) } } };
        PintarPuntos();
        bool visto = puntos.Any(kv => kv.Key == conPunto && kv.Value.Visibility == Visibility.Visible);
        Cfg.Indicador = false; PintarPuntos();
        bool oculto = puntos.All(kv => kv.Value.Visibility != Visibility.Visible);
        ok(visto && oculto, "el puntito sale en las apps abiertas y se apaga desde Ajustes");

        // Arrastrar un archivo hasta una app abierta: en el centro de su ícono no se ancla, sale su ventana.
        ok(Barra.CentroDeIcono(26, 52) && !Barra.CentroDeIcono(6, 52) && !Barra.CentroDeIcono(47, 52) && !Barra.CentroDeIcono(0, 0), "el centro de un ícono es «sobre la app»; sus orillas, «entre dos íconos»");
        panel.UpdateLayout();
        var iconoBloc = efectos.First(x => x.El.Tag == conPunto).El;
        var hvR = VentanaFalsa.Crear(true);
        abiertas = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase) { { bloc, new List<IntPtr> { hvR } } };
        Func<double, Func<FrameworkElement, Point>> desde = fy => el => iconoBloc.TranslatePoint(new Point(iconoBloc.ActualWidth / 2, iconoBloc.ActualHeight * fy), el);
        bool enCentro = ArrastreSobre(desde(0.5), 0);
        ok(enCentro && resorteEn == conPunto && tResorte.IsEnabled && marca.Visibility != Visibility.Visible, "un archivo arrastrado al centro de una app abierta no se ancla: corre la espera para sacar su ventana");
        VentanaFalsa.Minimizar(hvR);
        bool minimizada = Ventanas.Minimizada(hvR);
        SaltarResorte();
        ok(minimizada && !Ventanas.Minimizada(hvR) && !tResorte.IsEnabled, "al pasar la espera sale su ventana, aunque estuviera minimizada");
        bool enOrilla = ArrastreSobre(desde(0.05), iconoBloc.TranslatePoint(new Point(0, 2), panel).Y);
        ok(!enOrilla && resorteEn == null && !tResorte.IsEnabled && marca.Visibility == Visibility.Visible, "en la orilla del ícono sale la raya para anclar, como antes");
        abiertas = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
        ok(ArrastreSobre(desde(0.5), 0) && !tResorte.IsEnabled, "sobre una app cerrada tampoco se ancla, y no hay ventana que sacar");
        Resorte(null);
        marca.Visibility = Visibility.Collapsed;
        VentanaFalsa.Destruir(hvR);
        abiertas = antesAbiertas; Cfg.Indicador = true;
        Apps.Quitar(0); Aplicar();

        // Las apps de la Tienda dentro de un marco (Calculadora, Configuración) se ven como su propio programa.
        var marcos = Ventanas.Abiertas().Keys.Where(k => k.EndsWith(@"\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)).ToList();
        ok(marcos.Count == 0, "las apps de la Tienda no se juntan todas en ApplicationFrameHost");
        Log("apps de la Tienda halladas: " + string.Join(", ", Ventanas.AumidDe.Select(kv => System.IO.Path.GetFileName(kv.Key) + "=" + kv.Value)));

        // Apps abiertas sin fijar: salen al final (como la barra de tareas), y no se repiten si ya están fijadas.
        var antesOrden = new List<string>(ordenAbiertas);
        string suelto = Path.Combine(Environment.SystemDirectory, "charmap.exe");   // uno que la barra de prueba no tiene
        abiertas = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase) { { suelto, new List<IntPtr> { new IntPtr(1) } } };
        ordenAbiertas.Clear(); ordenAbiertas.Add(suelto);
        Cfg.Abiertas = true; Aplicar();
        var ultimo = panel.Children[panel.Children.Count - 1] as FrameworkElement;
        bool sale = ExesSueltas().Count == 1 && ultimo != null && ultimo.Tag is Elemento && ((Elemento)ultimo.Tag).Suelta != null;
        // Pueden ir antes del último grupo (tras el último separador), y arrastrar sigue contando solo las fijas.
        Apps.Agregar(Elemento.Sep(), Apps.Items.Count);
        var ultimoFijo = new Elemento { Nombre = "Final", Ruta = bloc };
        Apps.Agregar(ultimoFijo, Apps.Items.Count);
        Cfg.AbiertasLugar = 1; Aplicar();
        int iSuelta = -1, iFinal = -1;
        for (int i = 0; i < panel.Children.Count; i++)
        {
            var t = ((FrameworkElement)panel.Children[i]).Tag as Elemento;
            if (t != null && t.Suelta != null) iSuelta = i;
            if (t == ultimoFijo) iFinal = i;
        }
        bool enMedio = iSuelta >= 0 && iSuelta < iFinal && Fija(panel.Children.Count) == Apps.Items.Count && Fija(iFinal) == Apps.Items.IndexOf(ultimoFijo);
        Apps.Quitar(Apps.Items.IndexOf(ultimoFijo)); Apps.Quitar(Apps.Items.Count - 1);
        Cfg.AbiertasLugar = 0; Aplicar();
        ok(enMedio, "las apps abiertas pueden ir antes del último grupo");
        Apps.Agregar(new Elemento { Nombre = "Mapa", Ruta = suelto }, 0); Aplicar();
        bool noRepite = ExesSueltas().Count == 0;
        Apps.Quitar(0);
        Cfg.Abiertas = false; Aplicar();
        bool apagada = ExesSueltas().Count == 0;
        ok(sale && noRepite && apagada, "las apps abiertas sin fijar salen al final y no repiten las fijas");
        abiertas = antesAbiertas; ordenAbiertas.Clear(); ordenAbiertas.AddRange(antesOrden); Aplicar();
        try { File.Delete(lnkPrueba); } catch { }

        // Finalizar proceso: termina solo los procesos de ese .exe (una copia de ping, para no tocar nada del usuario),
        // y nunca el Explorador.
        string copia = Path.Combine(Path.GetTempPath(), "lateral_fin_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), copia);
        var pp = Process.Start(new ProcessStartInfo(copia, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
        System.Threading.Thread.Sleep(300);
        int fin = Ventanas.Finalizar(copia);
        bool murio = pp.WaitForExit(3000);
        ok(fin == 1 && murio, "Finalizar proceso termina los procesos de esa app");
        ok(Ventanas.Finalizar(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) == 0, "Finalizar proceso nunca toca el Explorador");
        if (!murio) try { pp.Kill(); } catch { }
        for (int i = 0; i < 20; i++) { try { File.Delete(copia); break; } catch { System.Threading.Thread.Sleep(100); } }

        // Una app de la Tienda (shell:AppsFolder) se reconoce por el .exe de su paquete. La Calculadora viene con Windows.
        string calc = Ventanas.ExeDe(new Elemento { Nombre = "Calculadora", Ruta = @"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" });
        if (calc == null) Log("aviso: no hay Calculadora de la Tienda: no se pudo probar una app de la Tienda");
        else ok(calc.EndsWith("CalculatorApp.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(calc), "una app de la Tienda se reconoce por el .exe de su paquete");
        if (calc != null) ok(Iconos.Extraer(@"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App") != null, "una app de la Tienda tiene su ícono");
        ok(Ventanas.ExeDe(new Elemento { Nombre = "x", Ruta = @"shell:AppsFolder\NoExiste_123!App" }) == null, "una app de la Tienda que no está instalada no rompe nada");

        // El selector de ventanas: una ventana de mentira de otro proceso (el mismo .exe que estas pruebas).
        var hv = VentanaFalsa.Crear(true);
        var eSel = new Elemento { Nombre = "Prueba", Ruta = System.Reflection.Assembly.GetExecutingAssembly().Location };
        Apps.Agregar(eSel, 0); Cfg.VistaVentanas = true; Aplicar(); Mostrar(false);
        var bSel = panel.Children.OfType<Border>().First(x => x.Tag == eSel);
        bool laVe = false;
        for (int i = 0; i < 20 && !laVe; i++) { List<IntPtr> lv; laVe = Ventanas.Abiertas().TryGetValue(Ventanas.ExeDe(eSel), out lv) && lv.Contains(hv); if (!laVe) System.Threading.Thread.Sleep(100); }
        MostrarSelector(eSel, bSel);
        ok(laVe && SelectorAbierto && SelectorTarjetas == 1 && Ventanas.Titulo(hv) == "Lateral prueba", "el selector muestra una tarjeta por ventana de la app");
        ok(SelectorVivas == 1, "Windows dibuja la vista en vivo de la ventana");
        // Para mirarlo a ojo: LATERAL_FOTO_SELECTOR=archivo deja el selector abierto 3 s y anota dónde quedó.
        string foto = Environment.GetEnvironmentVariable("LATERAL_FOTO_SELECTOR");
        if (!string.IsNullOrEmpty(foto) && selectorCaja != null)
        {
            var a0 = selectorCaja.PointToScreen(new Point(0, 0));
            var a1 = selectorCaja.PointToScreen(new Point(selectorCaja.ActualWidth, selectorCaja.ActualHeight));
            File.WriteAllText(foto, (int)a0.X + " " + (int)a0.Y + " " + (int)(a1.X - a0.X) + " " + (int)(a1.Y - a0.Y));
            var marco = new DispatcherFrame();
            var tf = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            tf.Tick += (s, ev) => { tf.Stop(); marco.Continue = false; };
            tf.Start();
            Dispatcher.PushFrame(marco);
        }
        PedirEsconder();
        ok(!tEsconder.IsEnabled, "con el selector abierto la barra no se esconde");
        CerrarVentanaDelSelector(hv);
        bool cerrada = false;
        for (int i = 0; i < 40 && !cerrada; i++) { System.Threading.Thread.Sleep(50); cerrada = !Ventanas.Existe(hv); }
        ok(cerrada, "la ✕ de la tarjeta cierra la ventana");
        CerrarSelector();
        ok(!SelectorAbierto && SelectorTarjetas == 0, "el selector se cierra y suelta sus vistas");
        Cfg.VistaVentanas = false;
        PasarSobre(bSel, eSel);
        ok(!tSelector.IsEnabled, "el selector se apaga desde Ajustes");
        Cfg.VistaVentanas = true;
        VentanaFalsa.Destruir(hv);
        Apps.Quitar(Apps.Items.IndexOf(eSel)); Aplicar();

        // La barra superior: reloj, app de enfrente, volumen y batería (sin reservar espacio en las pruebas).
        var cs = Cfg.Copia();
        cs.Sup24 = true; cs.SupSegundos = false; cs.SupFecha = true;
        var t0 = new DateTime(2026, 12, 5, 19, 5, 9);
        string idiomaAntes = T.Idioma; T.Idioma = "es";
        string h24 = BarraSuperior.Hora(t0, cs);
        cs.SupSegundos = true; string hSeg = BarraSuperior.Hora(t0, cs);
        cs.Sup24 = false; cs.SupSegundos = false; cs.SupFecha = false; string h12 = BarraSuperior.Hora(t0, cs);
        cs.SupFecha = true; cs.Sup24 = true; cs.CenitFecha = "numero"; string hNum = BarraSuperior.Hora(t0, cs);
        cs.CenitFecha = "larga"; string hLarga = BarraSuperior.Hora(t0, cs);
        cs.CenitFecha = "dia"; cs.SupFecha = false; cs.Sup24 = false;
        ok(hNum.StartsWith(T.Ingles ? t0.ToString("MM/dd") : t0.ToString("dd/MM")) && hLarga.Length > hNum.Length, "Cenit: la fecha en números o larga (" + hNum + " · " + hLarga + ")");
        ok(h24.EndsWith("19:05") && h24.StartsWith("Sáb 5 dic") && hSeg.EndsWith("19:05:09") && h12 == "7:05 p. m.", "la barra superior da la fecha y la hora como se eligió (" + h24 + ")");
        T.Idioma = idiomaAntes;
        ok(BarraSuperior.GlifoVolumen(0.5f, true) == "\uE74F" && BarraSuperior.GlifoVolumen(0.2f, false) == "\uE993" && BarraSuperior.GlifoVolumen(0.9f, false) == "\uE995"
            && BarraSuperior.GlifoBateria(50, false) == "\uEBA5" && BarraSuperior.GlifoBateria(100, true) == "\uEBB5", "los íconos de volumen y batería siguen el nivel");
        var nb = BarraSuperior.NombreDeApp(bloc, "Sin título: Bloc de notas");
        ok(!string.IsNullOrEmpty(nb.Key) && nb.Key.Length <= 40 && nb.Value != null, "la app de enfrente se nombra con su programa (" + nb.Key + ")");
        float nivel; bool mudo;
        bool hayAudio = Volumen.Leer(out nivel, out mudo);
        ok(!hayAudio || (nivel >= 0 && nivel <= 1), "el volumen de Windows se lee bien (" + (hayAudio ? ((int)(nivel * 100)) + " %" : "sin audio") + ")");
        string tipoRed = Red.Tipo();
        ok(tipoRed == "wifi" || tipoRed == "cable" || tipoRed == "nada", "la red se reconoce (" + tipoRed + ")");
        var salidas = Salidas.Lista();
        ok(salidas.Count(x => x.Predeterminada) <= 1 && salidas.All(x => !string.IsNullOrEmpty(x.Id) && !string.IsNullOrEmpty(x.Nombre))
            && (salidas.Count < 2 || Salidas.Siguiente(salidas) != salidas.First(x => x.Predeterminada)),
            "las salidas de audio se leen sin cambiarlas (" + string.Join(", ", salidas.Select(x => x.Nombre + (x.Predeterminada ? "*" : "")).ToArray()) + ")");
        ok(BarraSuperior.GlifoSalida(3) == "\uE7F6" && BarraSuperior.GlifoSalida(5) == "\uE7F6" && BarraSuperior.GlifoSalida(1) == "\uE7F5", "el botón de salida dibuja audífonos o altavoz");
        var cfgSup = Cfg.Copia();
        Cfg.Superior = true; Cfg.SupApp = true; Cfg.SupMusica = false; Cfg.SupSistema = false; Cfg.SupFecha = true; Cfg.Sup24 = true; Cfg.SupSegundos = false;
        var sup = new BarraSuperior(this, true);
        sup.Show();
        ok(sup.TextoReloj.Length > 4 && sup.Ve("app") && !sup.Ve("musica") && !sup.Ve("red") && !sup.Ve("volumen") && !sup.Ve("bateria") && sup.Ve("reloj"),
            "la barra superior muestra solo lo que se eligió");
        Cfg.SupSistema = true; sup.Aplicar();
        ok(sup.Ve("red") && sup.Ve("volumen") && sup.Ve("bateria") == Bateria.Hay && sup.Ve("ocultos") && sup.Ve("salida") == (salidas.Count >= 2), "y se enciende al momento desde Ajustes");
        Cfg.SupOcultos = false; Cfg.SupAudio = false; sup.Aplicar();
        ok(!sup.Ve("ocultos") && !sup.Ve("salida"), "los íconos ocultos y el botón de audio se pueden apagar");
        Cfg.SupOcultos = true; Cfg.SupAudio = true; sup.Aplicar();
        ok(sup.Ve("portapapeles"), "el botón del portapapeles viene encendido");
        Cfg.SupMusica = true; sup.Aplicar();
        ok(sup.MusicaAncho == BarraSuperior.AnchoMusica, "el título de la música tiene tope de ancho: no se monta sobre lo del centro");
        sup.AbrirReproductor();
        ok(sup.ReproAbierto && sup.RelojReproAndando, "clic en la música abre el reproductor y lo va leyendo");
        ok(sup.MostrarPista(Pruebas.PistaDeMuestra(), DateTimeOffset.Now) && !sup.MostrarPista(null, DateTimeOffset.Now) && sup.MostrarPista(Pruebas.PistaDeMuestra(), DateTimeOffset.Now),
            "el reproductor muestra una canción, «No está sonando nada» y otra vez la canción");
        sup.CerrarReproductor();
        ok(!sup.ReproAbierto && !sup.RelojReproAndando, "cerrado no queda nada andando");
        Cfg.SupMusica = false; sup.Aplicar();
        Cfg.SupPortapapeles = false; sup.Aplicar();
        ok(!sup.Ve("portapapeles"), "y se puede apagar");
        Cfg.SupPortapapeles = true; sup.Aplicar();
        ok(!sup.Ve("recursos"), "el uso de la PC viene apagado");
        Cfg.SupCpu = Cfg.SupRam = Cfg.SupGpu = Cfg.SupVram = Cfg.SupVel = Cfg.SupDisco = true; sup.Aplicar();
        ok(sup.Ve("cpu") && sup.Ve("ram") && sup.Ve("gpu") && sup.Ve("vram") && sup.Ve("vel") && sup.Ve("disco"), "CPU, RAM, GPU, VRAM, red y disco se encienden");
        Cfg.SupGpu = false; Cfg.SupVel = false; sup.Aplicar();
        ok(sup.Ve("cpu") && !sup.Ve("gpu") && !sup.Ve("vel") && sup.Ve("disco"), "y cada uno se apaga por separado");
        Cfg.SupGpu = true; Cfg.SupVel = true; sup.Aplicar();
        ok(sup.LugarDe("app") == "izquierda" && sup.LugarDe("reloj") == "derecha" && sup.LugarDe("uso") == "derecha", "Cenit: cada parte en su lugar de siempre");
        Cfg.LugarUso = "centro"; Cfg.LugarReloj = "izquierda"; sup.Aplicar();
        ok(sup.LugarDe("uso") == "centro" && sup.LugarDe("reloj") == "izquierda" && sup.LugarDe("bandeja") == "derecha", "Cenit: el uso de la PC y la hora se mueven al centro o a la izquierda");
        Cfg.LugarUso = "derecha"; Cfg.LugarReloj = "derecha"; sup.Aplicar();
        Cfg.CenitEstilo = "oscuro"; Cfg.CenitFondo = "#FFFFFF"; Cfg.CenitTransparencia = 50; sup.Aplicar();
        var cf = sup.ColorDeFondo; var pt = sup.PincelTexto as SolidColorBrush;
        ok(cf.R == 255 && cf.G == 255 && cf.B == 255 && cf.A > 100 && cf.A < 140 && pt != null && pt.Color.R < 80, "Cenit: su color de fondo y su transparencia (fondo blanco a medias, letras oscuras)");
        Cfg.CenitEstilo = "barra"; Cfg.CenitFondo = ""; Cfg.CenitTransparencia = 0; sup.Aplicar();
        ok(sup.ColorDeFondo.A == ((SolidColorBrush)Pal.Fondo).Color.A, "Cenit: sin colores propios usa los de la barra 1");
        Cfg.CenitEstilo = "cristal_blanco"; sup.Aplicar();
        var pb = sup.PincelTexto as SolidColorBrush;
        ok(sup.ColorDeFondo.R > 200 && pb != null && pb.Color.R < 80, "Cenit: en Cristal blanco el fondo es claro y las letras oscuras");
        Cfg.CenitTexto = "#FF0000"; sup.Aplicar();
        pb = sup.PincelTexto as SolidColorBrush;
        ok(pb != null && pb.Color == Color.FromRgb(0xFF, 0, 0), "Cenit: el color de las letras se elige");
        Cfg.CenitTexto = ""; Cfg.CenitEstilo = "barra"; sup.Aplicar();
        // Forma, letra, línea y esconderse sola.
        Cfg.CenitIsla = true; Cfg.CenitRadio = 12; Cfg.CenitAlto = 36; Cfg.CenitLetra = 15; Cfg.CenitNegritas = true; Cfg.CenitLineaGrosor = 0; sup.Aplicar();
        ok(sup.Forma(), "Cenit flotante: esquinas, sombra, letra grande en negritas y sin línea");
        Cfg.CenitIsla = false; Cfg.CenitAlto = 30; Cfg.CenitLetra = 12; Cfg.CenitNegritas = false; Cfg.CenitLineaGrosor = 2; sup.Aplicar();
        ok(sup.FormaNormal(), "Cenit vuelve a su forma de siempre");
        Cfg.CenitEsconder = true; sup.Aplicar();
        ok(sup.Escondida, "Cenit: con esconderse sola queda escondida si el mouse no está encima");
        Cfg.CenitEsconder = false; sup.Aplicar();
        ok(!sup.Escondida, "Cenit: y sin esconderse sola se queda a la vista");
        // Temas: guardar, copiar para otra PC, pegar y borrar.
        string dirTemas = Path.Combine(Path.GetTempPath(), "lateral_temas_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dirTemas);
        TemasCenit.Carpeta = dirTemas;
        var ct = new Config(dirTemas, 1) { CenitEstilo = "neon", CenitIsla = true, CenitFuente = "Cascadia Mono", CenitLetra = 14, SupApp = false };
        string datosTema = ct.TemaCenit();
        TemasCenit.Guardar("Mío|raro", datosTema);
        var pr = TemasCenit.Propios();
        string nT, dT;
        bool pegado = TemasCenit.DeTexto(TemasCenit.ParaCopiar("Mío", datosTema), out nT, out dT);
        var otra = new Config(dirTemas, 1);
        otra.PonerTemaCenit(datosTema);
        ok(pr.Count == 1 && pr[0].Key == "Mío raro" && pegado && nT == "Mío" && dT == datosTema && datosTema.IndexOf("supApp", StringComparison.Ordinal) < 0
            && otra.CenitEstilo == "neon" && otra.CenitIsla && otra.CenitFuente == "Cascadia Mono" && otra.CenitLetra == 14 && otra.SupApp,
            "Cenit: un tema se guarda, se copia para otra PC y se pone (solo el aspecto)");
        TemasCenit.Borrar("Mío raro");
        string n2, d2;
        ok(TemasCenit.Propios().Count == 0 && !TemasCenit.DeTexto("hola", out n2, out d2), "Cenit: los temas se borran y un texto cualquiera no se pega");
        TemasCenit.Carpeta = null;
        try { Directory.Delete(dirTemas, true); } catch { }
        Recursos.Leer(true, true, true, true, true, true);
        System.Threading.Thread.Sleep(1100);
        var rec = Recursos.Leer(true, true, true, true, true, true);
        ok(rec.Cpu >= 0 && rec.Cpu <= 100 && rec.RamTotal > 0 && rec.RamUsada > 0 && rec.RamUsada <= rec.RamTotal && rec.DiscoTotal > 0 && rec.DiscoLibre <= rec.DiscoTotal
            && rec.Bajada >= 0 && rec.Subida >= 0 && rec.Gpu <= 100 && (rec.VramTotal == 0 || rec.VramUsada <= rec.VramTotal),
            "el uso de la PC se lee (CPU " + Recursos.Porcentaje(rec.Cpu) + ", RAM " + Recursos.Memoria(rec.RamUsada, rec.RamTotal) + ", GPU " + Recursos.Porcentaje(rec.Gpu)
            + ", VRAM " + Recursos.Memoria(rec.VramUsada, rec.VramTotal) + ", red " + Recursos.Velocidad(rec.Bajada) + "/" + Recursos.Velocidad(rec.Subida) + ", " + rec.Disco + " " + Recursos.Libre(rec.DiscoLibre) + ")");
        ok(Recursos.Velocidad(2048) == "2 KB/s" && Recursos.Velocidad(3.2 * 1024 * 1024) == "3.2 MB/s" && Recursos.Velocidad(250.0 * 1024 * 1024) == "250 MB/s"
            && Recursos.Memoria((ulong)(9.8 * 1073741824.0), 17045651456UL) == "9.8/16 GB" && Recursos.Porcentaje(-1) == "–" && Recursos.Porcentaje(12.4) == "12%",
            "el uso de la PC se escribe corto");
        string fotoSup = Environment.GetEnvironmentVariable("LATERAL_FOTO_SUPERIOR");
        if (!string.IsNullOrEmpty(fotoSup))
        {
            Cfg.SupMusica = true; sup.Aplicar();
            sup.Left = 60; sup.Top = 300; sup.Width = 1500;
            File.WriteAllText(fotoSup, "60 300 1500 30");
            var marcoS = new DispatcherFrame();
            var tfs = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            tfs.Tick += (s, ev) => { tfs.Stop(); marcoS.Continue = false; };
            tfs.Start();
            Dispatcher.PushFrame(marcoS);
        }
        sup.Close();
        Cfg.Superior = cfgSup.Superior; Cfg.SupApp = cfgSup.SupApp; Cfg.SupMusica = cfgSup.SupMusica; Cfg.SupSistema = cfgSup.SupSistema;
        Cfg.SupFecha = cfgSup.SupFecha; Cfg.Sup24 = cfgSup.Sup24; Cfg.SupSegundos = cfgSup.SupSegundos; Cfg.SupOcultos = cfgSup.SupOcultos; Cfg.SupAudio = cfgSup.SupAudio;
        Cfg.SupCpu = cfgSup.SupCpu; Cfg.SupRam = cfgSup.SupRam; Cfg.SupGpu = cfgSup.SupGpu; Cfg.SupVram = cfgSup.SupVram; Cfg.SupVel = cfgSup.SupVel; Cfg.SupDisco = cfgSup.SupDisco;
        string dirSup = Path.Combine(Path.GetTempPath(), "lateral_sup_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dirSup);
        var cg = new Config(dirSup, 1); cg.Superior = true; cg.Sup24 = false; cg.SupMusica = false; cg.SupGpu = true; cg.Reservar = true; cg.LugarMusica = "centro"; cg.CenitEstilo = "neon"; cg.CenitFondo = "#123456"; cg.CenitTransparencia = 30; cg.Guardar();
        var cl = Config.Cargar(dirSup, 1);
        ok(new Config(dirSup, 1).Reservar == false, "apartar el espacio viene apagado");
        ok(new Config(dirSup, 1).Superior && !new Config(dirSup, 1).Abiertas, "Cenit viene encendida y las apps sueltas apagadas");
        ok(cl.Superior && !cl.Sup24 && !cl.SupMusica && cl.SupFecha && cl.SupGpu && !cl.SupCpu && cl.Reservar && cl.LugarMusica == "centro" && cl.LugarApp == "izquierda" && cl.CenitEstilo == "neon" && cl.CenitFondo == "#123456" && cl.CenitTransparencia == 30 && cl.CenitLinea == "", "los ajustes de la barra superior se guardan");
        File.WriteAllLines(Path.Combine(dirSup, "ajustes.txt"), new[] { "estilo=aurora", "cenitEstilo=barra", "# fin" });
        ok(Config.Cargar(dirSup, 1).CenitEstilo == "aurora" && new Config(dirSup, 1).CenitEstilo == "rgb", "Cenit: el estilo «como la barra 1» de antes se vuelve el estilo de la barra");
        try { Directory.Delete(dirSup, true); } catch { }
        ok(BarraSuperior.Actual == null, "en las pruebas la barra superior no reserva espacio en la pantalla");
        ok(Ventanas.EsMenuDeWindows("Windows.UI.Core.CoreWindow", @"C:\Windows\SystemApps\Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy\StartMenuExperienceHost.exe")
            && Ventanas.EsMenuDeWindows("Windows.UI.Core.CoreWindow", @"C:\Windows\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\SearchHost.exe")
            && Ventanas.EsMenuDeWindows("Shell_TrayWnd", @"C:\Windows\explorer.exe")
            && !Ventanas.EsMenuDeWindows("UnrealWindow", @"C:\Juegos\FortniteClient-Win64-Shipping.exe")
            && !Ventanas.EsMenuDeWindows("Chrome_WidgetWin_1", @"C:\Program Files\Google\Chrome\Application\chrome.exe")
            && !Ventanas.EsMenuDeWindows("", null),
            "con un juego en pantalla completa, la tecla Windows (Inicio, búsqueda) trae las barras");

        // Separación, grosor del borde y el atajo que muestra u oculta.
        Cfg.Separacion = 10; Aplicar();
        var primerBoton = panel.Children.OfType<Border>().FirstOrDefault(x => x.Tag is Elemento && !((Elemento)x.Tag).Separador);
        ok(primerBoton != null && primerBoton.Margin.Top == 5, "la separación entre íconos se aplica");
        Cfg.Separacion = 2; Aplicar();
        var cb = Cfg.Copia(); cb.Borde = 4; cb.Estilo = "oscuro";
        ok(Estilos.Hacer(cb, new TranslateTransform()).Grosor == 4, "el grosor del borde se puede elegir");
        var ajustesAntes = Ajustes; Ajustes = null;
        Cfg.Esconder = true; Mostrar(false);
        AlternarTodas();
        bool seEscondio = !abierta;
        AlternarTodas();
        ok(seEscondio && abierta && !franja, "el atajo esconde las barras y las vuelve a sacar");
        Ajustes = ajustesAntes;

        // Esconder la barra de tareas: se prueba en una ventana de mentira, nunca en la de verdad.
        var falsa = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("Lateral prueba barra de tareas") { WindowStyle = unchecked((int)0x80000000), Width = 1, Height = 1 });
        IntPtr hf = falsa.Handle;
        bool fantasma = BarraDeTareas.Fantasmear(hf, true) && BarraDeTareas.EsFantasma(hf);
        bool sinPermiso = !fantasma && BarraDeTareas.SinCambios(hf);
        bool devuelta = BarraDeTareas.Fantasmear(hf, false) && !BarraDeTareas.EsFantasma(hf);
        VentanaFalsa.Destruir(hf);
        if (sinPermiso) Log("aviso: este entorno no deja cambiar ventanas de otro proceso; no se pudo probar esconder la barra de tareas");
        else ok(fantasma && devuelta && !BarraDeTareas.Todas().Contains(hf), "esconder y devolver una barra de tareas funciona (en una ventana de prueba de otro proceso)");

        // Si no caben: achicarse o desplazarse.
        int nAp = Apps.Items.Count;
        for (int k = 0; k < 10; k++) Apps.Items.Add(new Elemento { Nombre = "app " + k, Ruta = @"C:\Windows\notepad.exe" });
        Cfg.Tamano = 72; Cfg.Desborde = "achicar"; Aplicar();
        ok(tam < 72 && (desborde == 0 || tam <= 20), "con muchas apps los íconos se achican hasta caber o hasta su mínimo (" + tam + " px, " + Apps.Items.Count + " apps, sobra " + desborde + ")");
        Cfg.Desborde = "desplazar"; Aplicar();
        ok(tam == 72 && desborde > 0, "con «se desplazan» quedan de su tamaño y se recorren con la rueda");
        Apps.Items.RemoveRange(nAp, 10);
        Cfg.Tamano = 52; Cfg.Desborde = "achicar"; Aplicar();

        // Varias barras: añadir una (va a la orilla libre, con sus propios archivos), cambiarla de lado y quitarla.
        string dir = Apps.Dir;
        v.IrA("barras");
        ok(Pruebas.Clic(v.Contenido, "+ Añadir barra") && Todas.Count == 2, "Ajustes: «Añadir barra» crea una segunda barra");
        var nueva = Todas.Find(x => x != this);
        ok(nueva != null && nueva.Cfg.Numero == 2 && nueva.Cfg.Lado != Cfg.Lado && File.Exists(Path.Combine(dir, "ajustes2.txt")) && nueva.Apps.Items.Count == 0,
            "la barra nueva va en otra orilla, sin apps y con su ajustes2.txt (" + (nueva != null ? nueva.Cfg.Lado : "") + ")");
        ok(Pruebas.Buscar(v.Contenido, "Barra 2 · " + (nueva != null && nueva.Cfg.Lado == "izquierda" ? "Izquierda" : "Abajo")) != null, "Ajustes muestra la pestaña de la barra 2 y la elige");
        v.IrA("posicion");
        ok(Pruebas.Buscar(v.Contenido, "Barra 2 · ") != null, "con varias barras, arriba se elige cuál se ajusta");
        ok(Pruebas.Clic(v.Contenido, "Abajo") && nueva.Cfg.Lado == "abajo", "la barra 2 se pasa abajo");
        Win.RECT qr; Win.GetWindowRect(nueva.hwnd, out qr);
        ok(qr.R - qr.L > qr.B - qr.T, string.Format("abajo, su ventana es ancha ({0}×{1} px)", qr.R - qr.L, qr.B - qr.T));
        ok(!Pruebas.Clic(v.Contenido, Cfg.Lado == "derecha" ? "Derecha" : "Izquierda") || nueva.Cfg.Lado == "abajo", "no puede tomar la orilla de la barra 1");
        nueva.AgregarArchivos(new[] { Path.Combine(Environment.SystemDirectory, "notepad.exe") }, 0);
        ok(File.Exists(Path.Combine(dir, "lateral2.txt")) && Directory.Exists(Path.Combine(dir, "iconos2")) && Apps.Items.Count > 0 && Lista.Cargar(dir).Items.Count == Apps.Items.Count,
            "sus apps van a lateral2.txt e iconos2, sin tocar las de la barra 1");
        v.IrA("barras");
        ok(Pruebas.Clic(v.Contenido, "Quitar esta barra") && Pruebas.Clic(v.Contenido, "¿Seguro?") && Todas.Count == 1 && !File.Exists(Path.Combine(dir, "ajustes2.txt"))
            && !File.Exists(Path.Combine(dir, "lateral2.txt")) && !Directory.Exists(Path.Combine(dir, "iconos2")), "«Quitar esta barra» (dos clics) la cierra y borra sus archivos");
        ok(Pruebas.Buscar(v.Contenido, "Barra 1 · ") != null, "y Ajustes vuelve a la barra 1");
    }

    static Lista Muestra2(string dir) { return Pruebas.MuestraPublica(dir); }

    // Panel de carpetas: abre la carpeta junto a la barra, entra a una subcarpeta, regresa y se cierra.
    // Arrastrar un ícono a otra barra (la otra, sin ventana: sin pantalla cae al final). Al terminar todo queda como estaba.
    public void PruebaOtraBarra(Action<bool, string> ok, string dir)
    {
        var sinPunto = new Point(double.NaN, double.NaN);
        var l2 = new Lista(dir, 2);
        var otra = new Barra(new Config(dir, 2) { Estilo = "rgb" }, l2, true);
        Directory.CreateDirectory(Apps.CarpetaIconos);
        File.WriteAllText(Path.Combine(Apps.CarpetaIconos, "viajera.png"), "x");
        var e = new Elemento { Nombre = "Viajera", Icono = "viajera.png", Ruta = Path.Combine(Environment.SystemDirectory, "notepad.exe") };
        Apps.Agregar(e, Apps.Items.Count);
        string nombre = e.Nombre, icono = e.Icono;
        int n = Apps.Items.Count;
        ok(PasarA(otra, e, sinPunto) && Apps.Items.Count == n - 1 && !Apps.Items.Contains(e) && l2.Items.Count == 1 && l2.Items[0].Nombre == nombre
            && File.Exists(Path.Combine(l2.CarpetaIconos, icono)) && File.ReadAllText(l2.Ruta).Contains(nombre),
            "una app arrastrada a otra barra pasa allá con su ícono");
        var pila = NuevaPila("Pila viajera");
        File.WriteAllText(Path.Combine(pila.Ruta, "dentro.txt"), "x");
        string vieja = pila.Ruta;
        ok(PasarA(otra, pila, sinPunto) && !Directory.Exists(vieja) && l2.Items.Count == 2 && otra.EsPila(l2.Items[1])
            && File.Exists(Path.Combine(l2.Items[1].Ruta, "dentro.txt")) && !Apps.Items.Contains(pila),
            "una pila pasa a la otra barra con lo que tiene adentro");
        ok(otra.PasarA(this, l2.Items[0], sinPunto) && l2.Items.Count == 1 && Apps.Items.Count == n && Apps.Items[n - 1].Nombre == nombre,
            "y se puede regresar");
        Apps.Quitar(n - 1);
        try { Directory.Delete(l2.Items[0].Ruta, true); } catch { }
        GuardarApps();
        Aplicar();
    }

    public void PruebaCarpeta(Action<bool, string> ok, string dir)
    {
        string c = Pruebas.CarpetaDeMuestra(dir);
        var e = Apps.Crear(c);
        Apps.Agregar(e, 0); Aplicar(); Mostrar(false);
        ok(EsCarpeta(e) && Cfg.Carpetas == "barra", "una carpeta en la barra se reconoce como carpeta");
        Abrir(e, false);
        ok(CarpetaAbierta && CarpetaActual == c, "abrirla muestra el panel con sus archivos, sin el Explorador");
        ok(CarpetaElementos == 8, "el panel trae 2 carpetas y 6 archivos, sin los ocultos (" + CarpetaElementos + ")");
        var primera = carpetaLista.Children.OfType<Border>().First();
        ok((string)primera.Tag == Path.Combine(c, "Facturas"), "las carpetas van primero, por nombre");
        ok(menuAbierto, "con el panel abierto la barra no se esconde");
        var fotos = carpetaLista.Children.OfType<Border>().First(x => (string)x.Tag == Path.Combine(c, "Fotos"));
        fotos.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        ok(CarpetaActual == Path.Combine(c, "Fotos") && CarpetaElementos == 1 && carpetaAtras.Visibility == Visibility.Visible, "una subcarpeta se abre dentro del panel, con «‹» para regresar");
        carpetaAtras.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        ok(CarpetaActual == c && carpetaAtras.Visibility == Visibility.Collapsed, "«‹» regresa a la carpeta de arriba");
        ok(carpetaCuenta.Text == "2 carpetas · 6 archivos", "el panel dice cuántas carpetas y archivos tiene (" + carpetaCuenta.Text + ")");
        Cfg.PanelOcultos = true; LlenarCarpeta(c);
        ok(CarpetaElementos == 9, "con «Mostrar archivos ocultos» sale también el oculto");
        Cfg.PanelOcultos = false; Cfg.PanelOrden = "tipo"; LlenarCarpeta(c);
        var porTipo = carpetaLista.Children.OfType<Border>().Select(x => Path.GetFileName((string)x.Tag)).ToList();
        ok(porTipo.IndexOf("Presupuesto.csv") < porTipo.IndexOf("Foto 1.png") && porTipo.IndexOf("Fotos") < porTipo.IndexOf("Presupuesto.csv"), "ordenar por tipo deja las carpetas primero y agrupa por extensión");
        Cfg.PanelOrden = "nombre"; LlenarCarpeta(c);
        // El orden se cambia en el propio panel.
        var chips = carpetaOrden.Children.OfType<Border>().ToList();
        ok(chips.Count == 5 && Pruebas.Buscar(carpetaOrden, "Ordenar:") != null && Pruebas.Buscar(carpetaOrden, "✓ Carpetas primero") != null, "el panel de la carpeta tiene su fila para ordenar, con «Carpetas primero»");
        chips[3].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        var porTam = carpetaLista.Children.OfType<Border>().Select(x => (string)x.Tag).ToList();
        var tams = porTam.Where(File.Exists).Select(x => new FileInfo(x).Length).ToList();
        ok(Cfg.PanelOrden == "tamano" && Directory.Exists(porTam[0]) && tams.Count > 2 && Enumerable.Range(1, tams.Count - 1).All(i => tams[i - 1] >= tams[i]),
            "un clic en «Tamaño» ordena al momento: carpetas primero y luego del archivo más grande al más chico");
        OrdenarCarpeta("tamano");
        ok(Cfg.PanelOrden == "tamano" && Cfg.PanelInverso && Pruebas.Buscar(carpetaOrden, "Más chico") != null, "otro clic en el mismo lo invierte, y lo dice («Más chico»)");
        OrdenarCarpeta("fecha");
        ok(Cfg.PanelOrden == "fecha" && !Cfg.PanelInverso && CarpetaActual == c && CarpetaElementos == 8, "pasar a otro orden empieza en su sentido natural, sin cerrar la carpeta");
        carpetaOrden.Children.OfType<Border>().Last().RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        var mezcla = carpetaLista.Children.OfType<Border>().Select(x => (string)x.Tag).ToList();
        ok(!Cfg.PanelCarpetasPrimero && Pruebas.Buscar(carpetaOrden, "Carpetas primero") != null && mezcla.Count == 8, "«Carpetas primero» se apaga con un clic en el panel");
        CarpetasPrimero(true);
        OrdenarCarpeta("nombre");
        ok(Cortable("brand_input.json").Contains("_​") && Cortable("miArchivo").Contains("​A"), "los nombres largos se parten en _ . - y en las mayúsculas, no a media palabra");
        var panel = carpeta.Child as FrameworkElement;
        panel.UpdateLayout();
        var rp = new Rect(carpeta.HorizontalOffset, carpeta.VerticalOffset, panel.ActualWidth, panel.ActualHeight);
        var rb = EnPantalla(Caja);
        bool pegado = Cfg.Lado == "izquierda" ? rp.Left >= rb.Right - 1 : Cfg.Lado == "derecha" ? rp.Right <= rb.Left + 1 : Cfg.Lado == "abajo" ? rp.Bottom <= rb.Top + 1 : rp.Top >= rb.Bottom - 1;
        ok(pegado || FueraDePantalla, "el panel va junto a la barra, sin taparla");
        var facturas = carpetaLista.Children.OfType<Border>().First();
        ok(global::Iconos.Automatico(e.Ruta, e.Icono) && ((Image)((StackPanel)facturas.Child).Children[0]).Source is DrawingImage,
            "las carpetas llevan el dibujo de Lateral, no el ícono de Windows");
        ok(!global::Iconos.Automatico(e.Ruta, "otro.png"), "un ícono puesto a mano se respeta");
        Emergentes.SinGancho = true;   // se decide con ClicEn: los clics de verdad de quien usa la PC no cuentan
        carpeta.StaysOpen = true;
        Emergentes.ClicEn(Pruebas.Escritorio()); Pruebas.Bombear(300);
        ok(CarpetaAbierta, "mientras sale el menú de Windows o se arrastra un archivo, un clic afuera no cierra la carpeta");
        carpeta.StaysOpen = false;
        carpetaCerrar.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        ok(!CarpetaAbierta && !menuAbierto && CarpetaActual == null, "al cerrarse, la barra puede volver a esconderse");
        Menu(new List<KeyValuePair<string, Action>> { Op("Uno", () => { }), Op("Dos", () => { }) });
        ok(menuAbierto, "el clic derecho abre su menú");
        Emergentes.ClicEn(new System.Windows.Interop.WindowInteropHelper(this).Handle); Pruebas.Bombear(300);
        ok(menuAbierto, "un clic en la propia barra no lo cierra por este lado (de eso ya se encarga la barra)");
        Emergentes.ClicEn(Pruebas.Escritorio()); Pruebas.Bombear(400);
        ok(!menuAbierto && !Emergentes.Escuchando, "un clic en el escritorio u otra app cierra el menú, y se deja de escuchar el mouse");
        Emergentes.SinGancho = false;
        Menu(new List<KeyValuePair<string, Action>> { Op("Uno", () => { }) });
        bool escuchaba = Emergentes.Escuchando;
        Emergentes.ClicEn(Pruebas.Escritorio()); Pruebas.Bombear(400);
        ok(escuchaba && !menuAbierto && !Emergentes.Escuchando, "con el menú abierto se escucha el mouse de todo Windows; cerrado, ya no");
        var w = new Elemento { Nombre = "System32", Ruta = @"%WINDIR%\System32" };
        Apps.Agregar(w, 0); Aplicar(); Mostrar(false);
        AbrirCarpeta(w);
        ok(CarpetaElementos == CarpetaMaximo, "una carpeta enorme muestra los primeros " + CarpetaMaximo + " y avisa del resto");
        CerrarCarpeta();
        Apps.Quitar(0); Apps.Quitar(Apps.Items.IndexOf(e)); Aplicar();
    }
}

static partial class Pruebas
{
    // Busca el texto en la ventana y le da clic al botón que lo contiene (sin mostrar la ventana).
    public static bool Clic(DependencyObject raiz, string texto)
    {
        var tb = Buscar(raiz, texto);
        if (tb == null) return false;
        DependencyObject p = tb;
        while (p != null && !(p is Border && ((Border)p).Cursor == System.Windows.Input.Cursors.Hand)) p = LogicalTreeHelper.GetParent(p);
        if (p == null) return false;
        ((UIElement)p).RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        return true;
    }

    public static TextBlock Buscar(DependencyObject d, string texto)
    {
        var tb = d as TextBlock;
        if (tb != null && tb.Text != null && tb.Text.StartsWith(texto)) return tb;
        foreach (var h in LogicalTreeHelper.GetChildren(d))
        {
            var o = h as DependencyObject;
            if (o == null) continue;
            var r = Buscar(o, texto);
            if (r != null) return r;
        }
        return null;
    }

    // La barra superior de verdad (reserva su espacio arriba) por 3 segundos, sin abrir nada más.
    public static int SuperiorReal(string dirArg)
    {
        string dir = null;
        try
        {
            dir = Preparar(dirArg);
            var c = new Config(dir) { Superior = true };
            c.PonerTemaCenit(Environment.GetEnvironmentVariable("LATERAL_CENIT_TEMA"));   // para ver un aspecto en la pantalla
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var b = new Barra(c, Muestra(dir), false);
            b.Iniciar(true, false, false);
            b.Loaded += (s, e) =>
            {
                try
                {
                    var sup = new BarraSuperior(b, false);
                    bool cargada = false;
                    sup.Loaded += (o, a) => cargada = true;
                    sup.Show();
                    Barra.Despues(3000, () =>
                    {
                        var h = new System.Windows.Interop.WindowInteropHelper(sup).Handle;
                        Ok(h != IntPtr.Zero && Ventanas.Existe(h), "la barra superior de verdad crea su ventana");
                        Ok(cargada, "y termina de abrirse (visible: " + sup.IsVisible + ", " + sup.Left + "," + sup.Top + " " + sup.Width + "x" + sup.Height + ")");
                        sup.Close();
                        app.Shutdown();
                    });
                }
                catch (Exception ex) { Ok(false, "excepción: " + ex); app.Shutdown(); }
            };
            app.Run(b);
        }
        catch (Exception ex) { return Fallo(dir ?? dirArg, "prueba-superior", ex); }
        return Terminar(dir, "prueba-superior");
    }

    public static int BarraViva(string dirArg)
    {
        string dir = null;
        try
        {
            dir = Preparar(dirArg);
            var apps = Muestra(dir);
            var c = new Config(dir) { Estilo = "rgb", Esconder = true };
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var b = new Barra(c, apps, false);
            b.Iniciar(true, false, false);
            b.Loaded += (s, e) => Barra.Despues(800, () =>
            {
                Ok(!Topes.HayVentanaAjena() && !Barra.AlgunaOcupada(), "la barra en pantalla, sin tocarla, no impide el reposo (ni cuenta como ventana ajena ni como ocupada)");
                try { b.Autoprueba(Ok, dir); b.PruebaOtraBarra(Ok, dir); b.PruebaCarpeta(Ok, dir); b.PruebaAjustes(Ok); }
                catch (Exception ex) { Ok(false, "excepción: " + ex); }
                // Los ajustes se guardan solos un instante después del último cambio.
                Barra.Despues(1200, () =>
                {
                    var leida = Config.Cargar(dir);
                    Ok(leida.Tamano == c.Tamano && leida.Estilo == c.Estilo && File.Exists(Path.Combine(dir, "ajustes.txt")), "los cambios en Ajustes se guardan solos en ajustes.txt");
                    Barra.Ajustes = null;
                    app.Shutdown();
                });
            });
            app.Run(b);
        }
        catch (Exception ex) { return Fallo(dir ?? dirArg, "prueba-barra", ex); }
        return Terminar(dir, "prueba-barra");
    }
}

// Una ventana Win32 de mentira para probar cosas que no deben tocar las ventanas de verdad. Vive en otro proceso
// (Lateral.exe --ventana-falsa), como la barra de tareas, que es del Explorador.
static class VentanaFalsa
{
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(int ex, string clase, string nombre, uint estilo, int x, int y, int w, int h, IntPtr padre, IntPtr menu, IntPtr inst, IntPtr p);
    static readonly Dictionary<IntPtr, string> archivos = new Dictionary<IntPtr, string>();

    // En el otro proceso: crea la ventana, anota su número y espera a que borren el archivo (o 20 s).
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct MSG { public IntPtr h; public uint msg; public IntPtr w, l; public uint t; public int x, y; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint quitar);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);

    public static void Sola(string archivo)
    {
        // Visible: lejos de la pantalla, con tamaño, para que Windows tenga qué dibujar en su vista.
        bool visible = archivo.EndsWith(".visible.txt");
        IntPtr h = visible
            ? CreateWindowEx(0, "STATIC", "Lateral prueba", 0x80000000 | 0x10000000 /* WS_POPUP | WS_VISIBLE */, -4000, -4000, 400, 250, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero)
            : CreateWindowEx(0, "STATIC", "Lateral prueba", 0x80000000 /* WS_POPUP */, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        File.WriteAllText(archivo + ".tmp", h.ToInt64().ToString());
        File.Move(archivo + ".tmp", archivo);
        for (int i = 0; i < 400 && File.Exists(archivo) && IsWindow(h); i++)
        {
            MSG m;
            while (PeekMessage(out m, IntPtr.Zero, 0, 0, 1)) { TranslateMessage(ref m); DispatchMessage(ref m); }
            System.Threading.Thread.Sleep(50);
        }
    }

    // Una ventana de Windows (no de WPF) dentro de este mismo proceso, fuera de la pantalla.
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int modo);
    public static void Minimizar(IntPtr h) { ShowWindow(h, 6); }
    public static IntPtr Aqui() { return CreateWindowEx(0, "STATIC", "Lateral prueba", 0x80000000 | 0x10000000, -4000, -4000, 200, 100, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); }
    public static void Quitar(IntPtr h) { DestroyWindow(h); }

    public static IntPtr Crear(bool visible = false)
    {
        string archivo = Path.Combine(Path.GetTempPath(), "lateral_ventana_" + Guid.NewGuid().ToString("N") + (visible ? ".visible.txt" : ".txt"));
        Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--ventana-falsa \"" + archivo + "\"") { UseShellExecute = false });
        for (int i = 0; i < 100 && !File.Exists(archivo); i++) System.Threading.Thread.Sleep(100);
        long n;
        try { if (long.TryParse(File.ReadAllText(archivo), out n)) { var h = new IntPtr(n); archivos[h] = archivo; return h; } } catch { }
        return IntPtr.Zero;
    }

    public static void Destruir(IntPtr h) { string a; if (archivos.TryGetValue(h, out a)) { try { File.Delete(a); } catch { } archivos.Remove(h); } }
}

// Para las vistas: un borde que no recorta lo que sale de la barra (el mueble y el sticker).
class SinRecorte : Border { protected override Geometry GetLayoutClip(Size tamano) { return null; } }
