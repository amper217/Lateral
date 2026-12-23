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
    public int PanelColumnas = 4;          // columnas del panel de carpeta (3 a 6)
    public string PanelOrden = "nombre";   // nombre, fecha (lo más nuevo primero), tipo o tamano (lo más grande primero)
    public bool PanelOcultos;              // muestra los archivos ocultos en el panel
    public bool PanelInverso;              // el orden al revés (Z→A, lo más viejo, lo más chico)
    public bool PanelCarpetasPrimero = true;   // las carpetas antes que los archivos, o mezcladas
    public string Atajo = "ctrl+alt+l";    // atajo para mostrar u ocultar las barras (ver Barra.Atajos); "nada" = sin atajo
    public bool Indicador = true;          // un puntito junto a las apps abiertas
    public bool Abiertas;                  // las apps abiertas que no están fijadas salen al final, como en la barra de tareas
    public bool QuitarDelEscritorio = true; // un acceso soltado desde el escritorio se guarda en Lateral y sale del escritorio
    public int AbiertasLugar;              // 0 = al final; 1 = antes del último grupo (tras el último separador); 2 = antes de los dos últimos…
    public bool VistaVentanas = true;      // al pasar el mouse por una app abierta, una vista de cada ventana
    public string AlClic = "traer";        // clic en una app abierta: traer (su ventana) o nueva (abre otra)
    public string Animacion = "rebote";    // al abrir una app: rebote, brillo o nada
    public int Separacion = 2;             // px entre íconos (0 a 20)
    public double Borde;                   // grosor del borde (0 = el del estilo; 1 a 6)
    public string Sticker = "";            // la criatura que se asoma por la orilla ("" = sin sticker; ver Stickers.Nombres)
    public string StickerVersion = "ilustrado";   // ilustrado o pixel
    public bool Superior = true;           // la barra de arriba (viene encendida): app de enfrente, música, red, volumen, batería, fecha y hora
    public bool SupApp = true, SupMusica = true, SupSistema = true, SupFecha = true, Sup24 = true, SupSegundos, SupOcultos = true, SupAudio = true, SupPortapapeles = true;
    public bool SupCpu, SupRam, SupGpu, SupVram, SupVel, SupDisco;
    // Dónde va cada parte de Cenit: izquierda, centro o derecha.
    public string LugarApp = "izquierda", LugarUso = "derecha", LugarMusica = "derecha", LugarBandeja = "derecha", LugarReloj = "derecha";
    public static readonly string[] Lugares = { "izquierda", "centro", "derecha" };
    // Los colores de Cenit: su estilo, un color de fondo y de línea ("" = del estilo) y cuánta transparencia (0 a 90 %).
    // ("barra", de antes, se vuelve el estilo de la barra al cargar.)
    public string CenitEstilo = "rgb", CenitFondo = "", CenitLinea = "", CenitTexto = "";   // CenitTexto "" = automático
    public int CenitTransparencia;
    // Forma y letra de Cenit.
    public bool CenitIsla, CenitNegritas, CenitEsconder;            // flotante con esquinas; letras en negritas; se esconde sola
    public int CenitRadio = 10, CenitAlto = 30, CenitLetra = 12, CenitLineaGrosor = 2;
    // Los topes de consumo (Topes.cs; Ajustes > General > Consumo). Automáticos: según la memoria y los núcleos de la PC.
    // A mano: -1 = todavía sin tocar (vale el recomendado), 0 = sin ese tope.
    public bool ConTopes = true, TopesAMano, TopeEficiencia = true;
    public int TopeMemoria = -1;        // MB de memoria física en reposo
    public int TopeProcesador = -1;     // décimas de núcleo como máximo
    public int VigiaMemoria = -1;       // MB propios: por encima se reinicia
    public int VigiaProcesador = -1;    // % de un núcleo en reposo: por encima se reinicia
    public string CenitFuente = "Segoe UI", CenitLineaLugar = "abajo", CenitFecha = "dia";
    public static readonly string[] Fuentes = { "Segoe UI", "Segoe UI Variable Display", "Bahnschrift", "Cascadia Mono", "Consolas", "Georgia" };
    public static readonly string[] FormatosFecha = { "dia", "numero", "larga" };
    // Lo que guarda un tema de Cenit (su aspecto, no lo que muestra).
    public static readonly string[] ClavesTema = { "cenitEstilo", "cenitFondo", "cenitLinea", "cenitTexto", "cenitTransparencia", "cenitIsla", "cenitRadio",
        "cenitAlto", "cenitFuente", "cenitLetra", "cenitNegritas", "cenitLineaGrosor", "cenitLineaLugar" };
    public bool OcultarTareas;             // esconde la barra de tareas de Windows mientras Lateral está abierta
    public bool IconoBandeja = true;       // el ícono de Lateral junto al reloj (IconoBandeja.cs)
    public string Desborde = "achicar";    // si no caben los íconos: achicar (se ajustan) o desplazar (con la rueda)
    public string Lado = "derecha";        // derecha, izquierda, arriba, abajo (una barra por orilla)
    public string Monitor = "principal";   // principal, mouse o el nombre del monitor (\\.\DISPLAY2)
    public string Altura = "centro";       // centro, arriba, abajo (en las barras de arriba y abajo: izquierda, centro, derecha)
    public bool Reservar;                  // fija: Windows le aparta su espacio (como la barra de tareas)
    public bool Esconder = true;           // se esconde a una franja hasta que pasas el mouse
    public int RetrasoMostrar = 150;       // ms con el mouse en la franja antes de abrirse (0 a 1000)
    public int RetrasoEsconder = 700;      // ms sin el mouse antes de esconderse (200 a 3000)
    public bool OcultarJuegos = true;      // se oculta con juegos y videos en pantalla completa
    public string Animar = "abierta";      // borde: siempre, abierta, nunca
    // Los ajustes guardados hasta la 1.4 no traen versión. 2: el borde de colores ya no se anima con la barra
    // escondida (gastaba procesador sin parar) salvo que se elija «Siempre» en Ajustes.
    public const int VersionActual = 2;
    int versionLeida;
    public string Idioma = "auto";         // auto, es, en
    public bool Actualizar;                // actualización automática (apagada de inicio)
    public DateTime UltimaBusqueda = DateTime.MinValue;

    public static readonly string[] Estilos = { "rgb", "aurora", "atardecer", "oceano", "gx", "neon", "oscuro", "claro", "cristal", "cristal_oscuro", "cristal_blanco",
        "madera", "agua", "metal", "tierra", "lava", "hielo" };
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
        // Al actualizar desde una versión anterior, «Siempre» (que era lo de fábrica) pasa a «Solo abierta».
        if (lineas != null && c.versionLeida < 2 && c.Animar == "siempre") c.Animar = "abierta";
        if (c.CenitEstilo == "barra") c.CenitEstilo = c.Estilo;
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
            case "panelColumnas": if (int.TryParse(v, out n) && n >= 3 && n <= 6) PanelColumnas = n; break;
            case "panelOrden": if (v == "nombre" || v == "fecha" || v == "tipo" || v == "tamano") PanelOrden = v; break;
            case "panelOcultos": if (v == "si" || v == "no") PanelOcultos = v == "si"; break;
            case "panelInverso": if (v == "si" || v == "no") PanelInverso = v == "si"; break;
            case "panelCarpetasPrimero": if (v == "si" || v == "no") PanelCarpetasPrimero = v == "si"; break;
            case "atajo": if (Array.IndexOf(Barra.Atajos, v) >= 0) Atajo = v; break;
            case "indicador": if (v == "si" || v == "no") Indicador = v == "si"; break;
            case "abiertas": if (v == "si" || v == "no") Abiertas = v == "si"; break;
            case "quitarDelEscritorio": if (v == "si" || v == "no") QuitarDelEscritorio = v == "si"; break;
            case "abiertasLugar": { int x; if (int.TryParse(v, out x)) AbiertasLugar = Math.Max(0, Math.Min(20, x)); } break;
            case "alClic": if (v == "traer" || v == "nueva") AlClic = v; break;
            case "vistaVentanas": if (v == "si" || v == "no") VistaVentanas = v == "si"; break;
            case "animacion": if (v == "rebote" || v == "brillo" || v == "nada") Animacion = v; break;
            case "separacion": if (int.TryParse(v, out n) && n >= 0 && n <= 20) Separacion = n; break;
            case "borde": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && (d == 0 || (d >= 1 && d <= 6))) Borde = d; break;
            case "sticker": if (v == "" || Array.IndexOf(Stickers.Nombres, v) >= 0) Sticker = v; break;
            case "stickerVersion": if (Array.IndexOf(Stickers.Versiones, v) >= 0) StickerVersion = v; break;
            case "ocultarTareas": if (v == "si" || v == "no") OcultarTareas = v == "si"; break;
            case "iconoBandeja": if (v == "si" || v == "no") IconoBandeja = v == "si"; break;
            case "superior": if (v == "si" || v == "no") Superior = v == "si"; break;
            case "supApp": if (v == "si" || v == "no") SupApp = v == "si"; break;
            case "supMusica": if (v == "si" || v == "no") SupMusica = v == "si"; break;
            case "supSistema": if (v == "si" || v == "no") SupSistema = v == "si"; break;
            case "supFecha": if (v == "si" || v == "no") SupFecha = v == "si"; break;
            case "sup24": if (v == "si" || v == "no") Sup24 = v == "si"; break;
            case "supSegundos": if (v == "si" || v == "no") SupSegundos = v == "si"; break;
            case "supOcultos": if (v == "si" || v == "no") SupOcultos = v == "si"; break;
            case "supPortapapeles": if (v == "si" || v == "no") SupPortapapeles = v == "si"; break;
            case "supAudio": if (v == "si" || v == "no") SupAudio = v == "si"; break;
            case "supCpu": if (v == "si" || v == "no") SupCpu = v == "si"; break;
            case "supRam": if (v == "si" || v == "no") SupRam = v == "si"; break;
            case "supGpu": if (v == "si" || v == "no") SupGpu = v == "si"; break;
            case "supVram": if (v == "si" || v == "no") SupVram = v == "si"; break;
            case "supVel": if (v == "si" || v == "no") SupVel = v == "si"; break;
            case "supDisco": if (v == "si" || v == "no") SupDisco = v == "si"; break;
            case "lugarApp": if (Array.IndexOf(Lugares, v) >= 0) LugarApp = v; break;
            case "lugarUso": if (Array.IndexOf(Lugares, v) >= 0) LugarUso = v; break;
            case "lugarMusica": if (Array.IndexOf(Lugares, v) >= 0) LugarMusica = v; break;
            case "lugarBandeja": if (Array.IndexOf(Lugares, v) >= 0) LugarBandeja = v; break;
            case "lugarReloj": if (Array.IndexOf(Lugares, v) >= 0) LugarReloj = v; break;
            case "cenitEstilo": if (v == "barra" || Array.IndexOf(Estilos, v) >= 0) CenitEstilo = v; break;
            case "cenitFondo": if (v == "" || EsColor(v)) CenitFondo = v.ToUpperInvariant(); break;
            case "cenitLinea": if (v == "" || EsColor(v)) CenitLinea = v.ToUpperInvariant(); break;
            case "cenitTexto": if (v == "" || EsColor(v)) CenitTexto = v.ToUpperInvariant(); break;
            case "cenitTransparencia": if (int.TryParse(v, out n) && n >= 0 && n <= 90) CenitTransparencia = n; break;
            case "cenitIsla": if (v == "si" || v == "no") CenitIsla = v == "si"; break;
            case "cenitNegritas": if (v == "si" || v == "no") CenitNegritas = v == "si"; break;
            case "cenitEsconder": if (v == "si" || v == "no") CenitEsconder = v == "si"; break;
            case "topes": if (v == "si" || v == "no") ConTopes = v == "si"; break;
            case "topesAMano": if (v == "si" || v == "no") TopesAMano = v == "si"; break;
            case "topeEficiencia": if (v == "si" || v == "no") TopeEficiencia = v == "si"; break;
            case "topeMemoria": if (int.TryParse(v, out n) && n >= -1 && n <= 4096) TopeMemoria = n; break;
            case "topeProcesador": if (int.TryParse(v, out n) && n >= -1 && n <= 2560) TopeProcesador = n; break;
            case "vigiaMemoria": if (int.TryParse(v, out n) && n >= -1 && n <= 8192) VigiaMemoria = n; break;
            case "vigiaProcesador": if (int.TryParse(v, out n) && n >= -1 && n <= 1000) VigiaProcesador = n; break;
            case "cenitRadio": if (int.TryParse(v, out n) && n >= 0 && n <= 16) CenitRadio = n; break;
            case "cenitAlto": if (int.TryParse(v, out n) && n >= 22 && n <= 44) CenitAlto = n; break;
            case "cenitLetra": if (int.TryParse(v, out n) && n >= 10 && n <= 16) CenitLetra = n; break;
            case "cenitLineaGrosor": if (int.TryParse(v, out n) && n >= 0 && n <= 4) CenitLineaGrosor = n; break;
            case "cenitFuente": if (Array.IndexOf(Fuentes, v) >= 0) CenitFuente = v; break;
            case "cenitLineaLugar": if (v == "abajo" || v == "arriba") CenitLineaLugar = v; break;
            case "cenitFecha": if (Array.IndexOf(FormatosFecha, v) >= 0) CenitFecha = v; break;
            case "desborde": if (v == "achicar" || v == "desplazar") Desborde = v; break;
            case "lado": if (v == "derecha" || v == "izquierda" || v == "arriba" || v == "abajo") Lado = v; break;
            case "monitor": if (v.Length > 0 && v.Length < 64) Monitor = v; break;
            case "altura": if (v == "centro" || v == "arriba" || v == "abajo") Altura = v; break;
            case "esconder": if (v == "si" || v == "no") Esconder = v == "si"; break;
            case "reservar": if (v == "si" || v == "no") Reservar = v == "si"; break;
            case "retrasoMostrar": if (int.TryParse(v, out n) && n >= 0 && n <= 1000) RetrasoMostrar = n; break;
            case "retrasoEsconder": if (int.TryParse(v, out n) && n >= 200 && n <= 3000) RetrasoEsconder = n; break;
            case "ocultarJuegos": if (v == "si" || v == "no") OcultarJuegos = v == "si"; break;
            case "animar": if (v == "siempre" || v == "abierta" || v == "nunca") Animar = v; break;
            case "idioma": if (v == "auto" || v == "es" || v == "en") Idioma = v; break;
            case "actualizar": if (v == "si" || v == "no") Actualizar = v == "si"; break;
            case "version": if (int.TryParse(v, out n)) versionLeida = n; break;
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

    // El aspecto de Cenit en una sola línea ("clave=valor;clave=valor"), para los temas.
    public string TemaCenit()
    {
        var r = new List<string>();
        foreach (var l in Lineas())
        {
            int i = l.IndexOf('=');
            if (i > 0 && Array.IndexOf(ClavesTema, l.Substring(0, i)) >= 0) r.Add(l);
        }
        return string.Join(";", r.ToArray());
    }

    public void PonerTemaCenit(string tema)
    {
        foreach (var p in (tema ?? "").Split(';'))
        {
            int i = p.IndexOf('=');
            if (i > 0 && Array.IndexOf(ClavesTema, p.Substring(0, i).Trim()) >= 0) Linea(p);
        }
    }

    public string[] Lineas()
    {
        return new[]
        {
            "# Ajustes de Lateral. Se cambian desde la ventana de Ajustes (clic derecho en la barra > Ajustes).",
            "estilo=" + Estilo, "forma=" + Forma, "acento=" + Acento,
            "velocidad=" + Velocidad.ToString(CultureInfo.InvariantCulture), "opacidad=" + Opacidad, "tamano=" + Tamano,
            "zoom=" + SiNo(Zoom), "difuminar=" + SiNo(Difuminar), "nombres=" + Nombres, "carpetas=" + Carpetas,
            "panelColumnas=" + PanelColumnas, "panelOrden=" + PanelOrden, "panelOcultos=" + SiNo(PanelOcultos), "panelInverso=" + SiNo(PanelInverso), "panelCarpetasPrimero=" + SiNo(PanelCarpetasPrimero), "desborde=" + Desborde,
            "atajo=" + Atajo, "quitarDelEscritorio=" + SiNo(QuitarDelEscritorio), "indicador=" + SiNo(Indicador), "abiertas=" + SiNo(Abiertas), "abiertasLugar=" + AbiertasLugar, "alClic=" + AlClic, "vistaVentanas=" + SiNo(VistaVentanas), "animacion=" + Animacion, "separacion=" + Separacion,
            "borde=" + Borde.ToString(CultureInfo.InvariantCulture), "sticker=" + Sticker, "stickerVersion=" + StickerVersion, "ocultarTareas=" + SiNo(OcultarTareas), "iconoBandeja=" + SiNo(IconoBandeja), "superior=" + SiNo(Superior), "supApp=" + SiNo(SupApp), "supMusica=" + SiNo(SupMusica), "supSistema=" + SiNo(SupSistema), "supFecha=" + SiNo(SupFecha), "sup24=" + SiNo(Sup24), "supSegundos=" + SiNo(SupSegundos), "supOcultos=" + SiNo(SupOcultos), "supPortapapeles=" + SiNo(SupPortapapeles), "supAudio=" + SiNo(SupAudio), "supCpu=" + SiNo(SupCpu), "supRam=" + SiNo(SupRam), "supGpu=" + SiNo(SupGpu), "supVram=" + SiNo(SupVram), "supVel=" + SiNo(SupVel), "supDisco=" + SiNo(SupDisco), "lugarApp=" + LugarApp, "lugarUso=" + LugarUso, "lugarMusica=" + LugarMusica, "lugarBandeja=" + LugarBandeja, "lugarReloj=" + LugarReloj, "cenitEstilo=" + CenitEstilo, "cenitFondo=" + CenitFondo, "cenitLinea=" + CenitLinea, "cenitTexto=" + CenitTexto, "cenitTransparencia=" + CenitTransparencia, "cenitIsla=" + SiNo(CenitIsla), "cenitRadio=" + CenitRadio, "cenitAlto=" + CenitAlto,
            "cenitFuente=" + CenitFuente, "cenitLetra=" + CenitLetra, "cenitNegritas=" + SiNo(CenitNegritas), "cenitLineaGrosor=" + CenitLineaGrosor,
            "cenitLineaLugar=" + CenitLineaLugar, "cenitFecha=" + CenitFecha, "cenitEsconder=" + SiNo(CenitEsconder), "topes=" + SiNo(ConTopes), "topesAMano=" + SiNo(TopesAMano), "topeEficiencia=" + SiNo(TopeEficiencia), "topeMemoria=" + TopeMemoria,
            "topeProcesador=" + TopeProcesador, "vigiaMemoria=" + VigiaMemoria, "vigiaProcesador=" + VigiaProcesador, "lado=" + Lado, "monitor=" + Monitor, "altura=" + Altura,
            "esconder=" + SiNo(Esconder), "reservar=" + SiNo(Reservar), "retrasoMostrar=" + RetrasoMostrar, "retrasoEsconder=" + RetrasoEsconder,
            "ocultarJuegos=" + SiNo(OcultarJuegos), "animar=" + Animar, "idioma=" + Idioma,
            "actualizar=" + SiNo(Actualizar), "ultimaBusqueda=" + UltimaBusqueda.ToString("s", CultureInfo.InvariantCulture),
            "version=" + VersionActual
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
// "---" es un separador. Un cuarto campo "admin" la abre siempre como administrador.
// "lateral:papelera" es la Papelera de reciclaje (se abre con clic y se vacía con clic derecho).
class Elemento
{
    public const string Papelera = "lateral:papelera";
    public string Nombre = "", Icono = "", Ruta = "";
    public bool Separador, Admin;
    public string Suelta;   // una app abierta que no está fijada: la ruta de su .exe (no se guarda)
    public bool EsPapelera { get { return Ruta == Papelera; } }

    public static Elemento Sep() { return new Elemento { Separador = true }; }

    public string Linea()
    {
        if (Separador) return "---";
        return Limpio(Nombre) + "|" + Limpio(Icono) + "|" + Limpio(Ruta) + (Admin ? "|admin" : "");
    }

    static string Limpio(string s) { return (s ?? "").Replace("|", " ").Replace("\r", " ").Replace("\n", " ").Trim(); }

    public static Elemento Leer(string linea)
    {
        var l = (linea ?? "").Trim();
        if (l.Length == 0 || l.StartsWith("#")) return null;
        if (l == "---") return Sep();
        var p = l.Split('|');
        if (p.Length < 3 || p.Length > 4 || p[2].Trim().Length == 0 || (p.Length == 4 && p[3].Trim() != "admin")) return null;
        return new Elemento { Nombre = p[0].Trim(), Icono = p[1].Trim(), Ruta = p[2].Trim(), Admin = p.Length == 4 && p[3].Trim() == "admin" };
    }

    // Rutas de internet, de Steam (steam://) o del shell (shell:) no se pueden revisar: se dan por buenas.
    public bool Falta
    {
        get
        {
            if (Separador) return false;
            string r = Environment.ExpandEnvironmentVariables(Ruta);
            if (r.Contains("://") || r.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || r.StartsWith("lateral:")) return false;
            try { return !File.Exists(r) && !Directory.Exists(r); } catch { return true; }
        }
    }
}

// Los accesos (.lnk, .url) que se sueltan en la barra desde el escritorio se mueven a la carpeta escritorio\ de
// Lateral: salen del escritorio sin borrarse, y vuelven a él si se quitan de la barra o al desinstalar.
// También los del escritorio público (los que un instalador pone "para todos los usuarios"): esos se guardan en
// escritorio\publico\ para volver allá. Si Windows no deja moverlos (en muchas PCs pide administrador), se quedan.
static class DelEscritorio
{
    public static string Escritorio = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);   // las pruebas lo cambian
    public static string Publico = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
    public static string Carpeta(string dir) { return Path.Combine(dir, "escritorio"); }
    public static string CarpetaPublico(string dir) { return Path.Combine(Carpeta(dir), "publico"); }

    public static bool EsAcceso(string ruta)
    {
        string x = Path.GetExtension(ruta ?? "").ToLowerInvariant();
        return x == ".lnk" || x == ".url" || x == ".appref-ms";
    }

    static bool EstaEn(string ruta, string carpeta)
    {
        try
        {
            if (string.IsNullOrEmpty(ruta) || string.IsNullOrEmpty(carpeta)) return false;
            string d = Path.GetDirectoryName(Path.GetFullPath(Environment.ExpandEnvironmentVariables(ruta)));
            return d != null && string.Equals(d.TrimEnd('\\'), Path.GetFullPath(carpeta).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    // Un acceso suelto en el escritorio (no en una carpeta del escritorio).
    public static bool EnElEscritorio(string ruta) { return EsAcceso(ruta) && File.Exists(ruta) && (EstaEn(ruta, Escritorio) || EstaEn(ruta, Publico)); }
    // Un acceso que Lateral guardó al quitarlo del escritorio.
    public static bool EsGuardado(string ruta, string dir) { return EsAcceso(ruta) && (EstaEn(ruta, Carpeta(dir)) || EstaEn(ruta, CarpetaPublico(dir))); }

    // Lo mueve a la carpeta de Lateral. Devuelve la ruta nueva, o null si no se pudo (entonces se queda donde estaba).
    public static string Guardar(string ruta, string dir) { return Mover(ruta, EstaEn(ruta, Publico) ? CarpetaPublico(dir) : Carpeta(dir)); }
    // Lo devuelve al escritorio de donde vino (si al público no se puede, al de la persona). Devuelve la ruta nueva, o null.
    public static string Devolver(string ruta)
    {
        ruta = Environment.ExpandEnvironmentVariables(ruta);
        string r = null;
        if (string.Equals(Path.GetFileName(Path.GetDirectoryName(ruta) ?? ""), "publico", StringComparison.OrdinalIgnoreCase)) r = Mover(ruta, Publico);
        return r ?? Mover(ruta, Escritorio);
    }

    static string Mover(string ruta, string carpeta)
    {
        try
        {
            if (!File.Exists(ruta) || string.IsNullOrEmpty(carpeta)) return null;
            Directory.CreateDirectory(carpeta);
            string nombre = Path.GetFileNameWithoutExtension(ruta), ext = Path.GetExtension(ruta);
            string destino = Path.Combine(carpeta, nombre + ext);
            for (int i = 2; File.Exists(destino); i++) destino = Path.Combine(carpeta, nombre + " (" + i + ")" + ext);
            File.Move(ruta, destino);
            Avisar(ruta, destino);
            return destino;
        }
        catch { return null; }
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern void SHChangeNotify(int evento, uint banderas, string uno, string dos);

    // Le dice al Explorador (y al escritorio) que el archivo se fue de una carpeta y llegó a otra: si no, el escritorio
    // lo sigue mostrando hasta que se actualiza a mano.
    static void Avisar(string de, string a)
    {
        try
        {
            const uint Ruta = 0x0005 /* SHCNF_PATHW */, AlMomento = 0x1000 /* SHCNF_FLUSH */;
            SHChangeNotify(0x00000004 /* SHCNE_DELETE */, Ruta | AlMomento, de, null);
            SHChangeNotify(0x00000002 /* SHCNE_CREATE */, Ruta | AlMomento, a, null);
            SHChangeNotify(0x00001000 /* SHCNE_UPDATEDIR */, Ruta | AlMomento, Path.GetDirectoryName(de), null);
            SHChangeNotify(0x00001000 /* SHCNE_UPDATEDIR */, Ruta | AlMomento, Path.GetDirectoryName(a), null);
        }
        catch { }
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
        bool estabilizada = false;
        if (lineas != null)
            foreach (var l in lineas)
            {
                var e = Elemento.Leer(l);
                if (e == null) continue;
                // Apps de la Tienda guardadas con la carpeta de su versión: se pasan a su dirección fija.
                string fija = Paquetes.Estable(e.Ruta);
                if (fija != null) { e.Ruta = fija; estabilizada = true; }
                a.Items.Add(e);
            }
        if (estabilizada) try { a.Guardar(); } catch { }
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
        var e = new Elemento { Nombre = nombre, Ruta = ruta, Icono = Iconos.Guardar(ruta, CarpetaIconos) ?? "" };
        // Un .exe de una app de la Tienda: se guarda con su dirección fija, que sobrevive a sus actualizaciones.
        string fija = Paquetes.Estable(ruta);
        if (fija != null) e.Ruta = fija;
        return e;
    }

    // Los accesos que se agregan desde Ajustes: la Papelera y PowerShell (normal o como administrador).
    public static readonly string[] Especiales = { "inicio", "buscar", "papelera", "powershell", "powershell_admin", "terminal", "escritorio", "configuracion", "panel", "bloquear", "reiniciar", "apagar" };
    public static string RutaPanel { get { return Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\control.exe"); } }

    public static string NombreEspecial(string que)
    {
        switch (que)
        {
            case "inicio": return T.X("Inicio", "Start");
            case "buscar": return T.X("Buscar", "Search");
            case "papelera": return T.X("Papelera", "Recycle Bin");
            case "powershell": return "PowerShell";
            case "powershell_admin": return "PowerShell (admin)";
            case "terminal": return "Terminal";
            case "escritorio": return T.X("Mostrar escritorio", "Show desktop");
            case "configuracion": return T.X("Configuración", "Settings");
            case "panel": return T.X("Panel de control", "Control Panel");
            case "bloquear": return T.X("Bloquear", "Lock");
            case "reiniciar": return T.X("Reiniciar", "Restart");
            default: return T.X("Apagar", "Shut down");
        }
    }
    public static string RutaPowerShell { get { return Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"); } }

    public Elemento CrearEspecial(string que)
    {
        if (que == "papelera") return new Elemento { Nombre = NombreEspecial(que), Ruta = Elemento.Papelera };
        if (que == "panel") { var p = Crear(RutaPanel); p.Nombre = NombreEspecial(que); return p; }
        if (que != "powershell" && que != "powershell_admin") return new Elemento { Nombre = NombreEspecial(que), Ruta = "lateral:" + que };
        var e = Crear(RutaPowerShell);
        e.Nombre = "PowerShell";
        if (que == "powershell_admin") { e.Admin = true; e.Nombre = "PowerShell (admin)"; }
        return e;
    }

    public bool Tiene(string que)
    {
        foreach (var e in Items)
        {
            if (que == "papelera" && e.EsPapelera) return true;
            if (que == "panel") { if (!e.Separador && string.Equals(Environment.ExpandEnvironmentVariables(e.Ruta), RutaPanel, StringComparison.OrdinalIgnoreCase)) return true; continue; }
            if (que != "powershell" && que != "powershell_admin") { if (e.Ruta == "lateral:" + que) return true; continue; }
            if (!e.Separador && e.Admin == (que == "powershell_admin")
                && string.Equals(Environment.ExpandEnvironmentVariables(e.Ruta), RutaPowerShell, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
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
            e.Admin = p.Length >= 4 && p[3].Trim() == "admin";
            Items.Add(e);
            n++;
        }
        return n;
    }

    // Lo contrario de Importar: escribe las apps en un barra.txt y copia sus íconos a una carpeta junto a él
    // ("barra_iconos" si el archivo se llama barra.txt), con rutas relativas para poder llevarlo a otra PC.
    // Devuelve cuántas apps escribió. Las abiertas sin fijar no se exportan.
    public int Exportar(string barraTxt)
    {
        string destino = Path.GetDirectoryName(Path.GetFullPath(barraTxt));
        string sub = Path.GetFileNameWithoutExtension(barraTxt) + "_iconos";
        var l = new List<string> { "# Apps exportadas de Lateral: Nombre|icono|ruta (\"---\" = separador). Se cargan con Ajustes > Apps > Importar." };
        int n = 0;
        foreach (var e in Items)
        {
            if (e.Separador) { l.Add("---"); continue; }
            if (e.Suelta != null) continue;
            string ico = "", fuente = RutaIcono(e);
            if (fuente != null && File.Exists(fuente))
            {
                Directory.CreateDirectory(Path.Combine(destino, sub));
                string nombre = Path.GetFileName(fuente);
                File.Copy(fuente, Path.Combine(destino, sub, nombre), true);
                ico = Path.Combine(sub, nombre);
            }
            l.Add(new Elemento { Nombre = e.Nombre, Icono = ico, Ruta = e.Ruta, Admin = e.Admin }.Linea());
            n++;
        }
        File.WriteAllLines(barraTxt, l.ToArray(), new UTF8Encoding(true));
        return n;
    }
}

// ======================================================================= INICIAR CON WINDOWS
// Con una tarea programada "al iniciar sesión": Windows la corre en cuanto entras. Lo de la carpeta Inicio, en
// cambio, Windows lo abre al final y cuando la PC se desocupa (con varias apps de inicio, minutos después).
// Si la tarea no se puede crear, queda el acceso Lateral.lnk en la carpeta Inicio. Apagado = Lateral.lnk.desactivado
// (así el instalador sabe que lo apagaste).
static class ConWindows
{
    static string Acceso { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Lateral.lnk"); } }
    public static string Tarea { get { return "Lateral (" + Environment.UserName + ")"; } }
    public const string Argumento = "--inicio";   // así la abre la tarea: espera a la barra de tareas de Windows
    public static bool Activo { get { return File.Exists(Acceso) || HayTarea(); } }

    static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

    public static void Cambiar(bool encender)
    {
        string off = Acceso + ".desactivado";
        if (encender)
        {
            if (CrearTarea(Exe))
            {
                foreach (var r in new[] { Acceso, off }) try { if (File.Exists(r)) File.Delete(r); } catch { }
                return;
            }
            if (File.Exists(Acceso)) return;
            if (File.Exists(off)) { File.Move(off, Acceso); return; }
            CrearAcceso(Acceso, Exe);   // no estaba instalada con el instalador: el acceso apunta a este mismo .exe
        }
        else
        {
            bool habia = BorrarTarea();
            if (File.Exists(Acceso)) { if (File.Exists(off)) File.Delete(off); File.Move(Acceso, off); }
            else if (habia && !File.Exists(off)) { try { CrearAcceso(off, Exe); } catch { } }
        }
    }

    // Al abrir Lateral: si arranca con el acceso de la carpeta Inicio que apunta a ESTE .exe, se pasa a la tarea.
    // (Las copias de prueba apuntan a otro .exe y no tocan nada.)
    public static void PasarATarea()
    {
        try
        {
            if (!File.Exists(Acceso) || !string.Equals(Destino(Acceso), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase)) return;
            if (CrearTarea(Exe)) { File.Delete(Acceso); Barra.Log("inicio con Windows: ahora con una tarea programada (abre al iniciar sesión)"); }
            else Barra.Log("inicio con Windows: no pude crear la tarea; sigue en la carpeta Inicio");
        }
        catch (Exception ex) { Barra.Log("inicio con Windows: " + ex.Message); }
    }

    // Abierta por la tarea: Windows puede estar armando el escritorio. Espera (hasta 1 min) a su barra de tareas.
    public static void EsperarEscritorio()
    {
        var t = System.Diagnostics.Stopwatch.StartNew();
        while (FindWindow("Shell_TrayWnd", null) == IntPtr.Zero && t.ElapsedMilliseconds < 60000) System.Threading.Thread.Sleep(250);
        if (t.ElapsedMilliseconds > 0) System.Threading.Thread.Sleep(1000);   // que termine de acomodarse
        Barra.Log("inicio con Windows: barra de tareas lista tras " + t.ElapsedMilliseconds / 1000.0 + " s");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr FindWindow(string clase, string titulo);

    public static string TareaXml(string exe, string usuario)
    {
        Func<string, string> x = System.Security.SecurityElement.Escape;
        return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n"
            + "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n"
            + "  <RegistrationInfo><Author>Lateral</Author><Description>Abre Lateral al iniciar sesión.</Description></RegistrationInfo>\r\n"
            + "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + x(usuario) + "</UserId></LogonTrigger></Triggers>\r\n"
            + "  <Principals><Principal id=\"Author\"><UserId>" + x(usuario) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n"
            + "  <Settings>\r\n"
            + "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n"
            + "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n"
            + "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n"
            + "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n"   // sin esto Windows la cerraría a los 3 días
            + "    <Priority>4</Priority>\r\n"                          // normal (la de fábrica, 7, la frena)
            + "    <Enabled>true</Enabled>\r\n"
            + "  </Settings>\r\n"
            + "  <Actions Context=\"Author\"><Exec><Command>" + x(exe) + "</Command><Arguments>" + Argumento + "</Arguments><WorkingDirectory>" + x(Path.GetDirectoryName(exe)) + "</WorkingDirectory></Exec></Actions>\r\n"
            + "</Task>\r\n";
    }

    public static bool CrearTarea(string exe)
    {
        string f = Path.Combine(Path.GetTempPath(), "lateral_tarea_" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            File.WriteAllText(f, TareaXml(exe, System.Security.Principal.WindowsIdentity.GetCurrent().Name), Encoding.Unicode);
            return Schtasks("/Create /TN \"" + Tarea + "\" /XML \"" + f + "\" /F") == 0;
        }
        catch { return false; }
        finally { try { File.Delete(f); } catch { } }
    }
    public static bool BorrarTarea() { return HayTarea() && Schtasks("/Delete /TN \"" + Tarea + "\" /F") == 0; }
    static bool HayTarea() { return Schtasks("/Query /TN \"" + Tarea + "\"") == 0; }

    static int Schtasks(string args)
    {
        try
        {
            var i = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = System.Diagnostics.Process.Start(i))
            {
                p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd();
                return p.WaitForExit(15000) ? p.ExitCode : -1;
            }
        }
        catch { return -1; }
    }

    static object Shell() { return Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); }
    static void CrearAcceso(string lnk, string exe)
    {
        var sh = Shell();
        var a = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        var t = a.GetType();
        t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, a, new object[] { exe });
        t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, a, new object[] { Path.GetDirectoryName(exe) });
        t.InvokeMember("Description", BindingFlags.SetProperty, null, a, new object[] { "Lateral" });
        t.InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
    }
    static string Destino(string lnk)
    {
        var sh = Shell();
        var a = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        string r = (string)a.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, a, null);
        return string.IsNullOrEmpty(r) ? "" : Path.GetFullPath(r);
    }
}

// Los temas de Cenit que guardes (temas_cenit.txt, junto al .exe).
// Para pasarlos a otra PC se copian como texto: "Cenit|nombre|clave=valor;…".
static class TemasCenit
{
    public static string Carpeta;   // las pruebas usan otra
    static string Ruta { get { return Path.Combine(Carpeta ?? Barra.Dir, "temas_cenit.txt"); } }

    public static List<KeyValuePair<string, string>> Propios()
    {
        var r = new List<KeyValuePair<string, string>>();
        string[] l = null;
        try { if (File.Exists(Ruta)) l = Archivo.Leer(Ruta); } catch { }
        if (l == null) return r;
        foreach (var x in l)
        {
            int i = x.IndexOf('|');
            if (i > 0 && !x.StartsWith("#")) r.Add(new KeyValuePair<string, string>(x.Substring(0, i), x.Substring(i + 1)));
        }
        return r;
    }

    static void Escribir(List<KeyValuePair<string, string>> l)
    {
        var lineas = new List<string>();
        foreach (var x in l) lineas.Add(x.Key + "|" + x.Value);
        Archivo.Escribir(Ruta, lineas);
    }

    public static string Limpiar(string nombre)
    {
        nombre = (nombre ?? "").Replace("|", " ").Replace("\r", " ").Replace("\n", " ").Trim();
        return nombre.Length > 30 ? nombre.Substring(0, 30) : nombre;
    }

    public static void Guardar(string nombre, string datos)
    {
        nombre = Limpiar(nombre);
        if (nombre.Length == 0) return;
        var l = Propios();
        l.RemoveAll(x => string.Equals(x.Key, nombre, StringComparison.OrdinalIgnoreCase));
        l.Add(new KeyValuePair<string, string>(nombre, datos));
        Escribir(l);
    }

    public static void Borrar(string nombre)
    {
        var l = Propios();
        if (l.RemoveAll(x => x.Key == nombre) > 0) Escribir(l);
    }

    public static string ParaCopiar(string nombre, string datos) { return "Cenit|" + Limpiar(nombre) + "|" + datos; }

    public static bool DeTexto(string t, out string nombre, out string datos)
    {
        nombre = datos = null;
        t = (t ?? "").Trim();
        if (!t.StartsWith("Cenit|")) return false;
        var p = t.Split(new[] { '|' }, 3);
        if (p.Length < 3 || Limpiar(p[1]).Length == 0 || p[2].IndexOf('=') < 0) return false;
        nombre = Limpiar(p[1]); datos = p[2];
        return true;
    }
}
