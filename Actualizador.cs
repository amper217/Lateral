// Actualización automática de Lateral: solo instala versiones firmadas con la llave del autor.
using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

// ======================================================================= ACTUALIZACIÓN AUTOMÁTICA (opcional)
// Apagada de inicio. Si la activas en Ajustes, una vez al día le pregunta a GitHub por la versión más reciente
// de Lateral (solo a github.com/amper217/Lateral). Únicamente instala un zip FIRMADO con la llave privada
// del autor: la firma se revisa con la llave pública de abajo ANTES de abrir el zip. Un zip sin firma, con otra
// firma, de otra dirección o con la llave pública vacía se ignora y se anota en log.txt.
static class Actualizador
{
    public const string Repo = "amper217/Lateral";
    // Llave pública del autor (la privada nunca sale de su PC). Vacía = no se instala nada.
    public const string LlavePublica = "<RSAKeyValue><Modulus>4Yux7nVFYANTC2rWa0dzznLNqD7/TNbCjBbbCg9DcPC/zUDAsXBZaHY3KpmwGQllxN2ob9LlSV456s+rk+sRxtgXpSQaGt+CuvCqlTemZRMCyjkDaG6mWJi0zIKyUIpTV0dQJP2UssRt5/Dz9PUf3ggaEjDdXPD/+0IV4clu4XgZfC3PEiMLBLk/MGatt5yco5OO1WQnZ5LWFtrJ+9K+Hp9ps4fSsB2W/Hp8ZEpNTo297M/SE+WK5semY1kr5dpdcIhYasHioQM052i5TTkUw+WQ9aWb3QqekCJ6VT/28X8kBdgZnxew7rxIj3eNAkzSpFrzpaKcHcEnYjU8C+APBffLNFTchyoj37cZISiEttpBV3LTw3Cl6Fgwtu1MuracNBdB06LFm69pk/wDd0VXQXP1ogzCqa5YztmuPk/dgkhMQPvly2jfKO4Ya0jYmiG3bCEwJUePRK60cTaM/x9UaY8By0Oh+zttVAKj5xEhZheRU3r27dCpaA2/lY4Onop9</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    public static volatile string Pendiente;            // carpeta con la versión nueva ya verificada
    public static volatile string VersionPendiente;
    public static bool Reiniciar;                       // al cerrar, abre la versión nueva
    static volatile bool buscando;

    public static Version Actual { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
    static string ExeActual { get { return Assembly.GetExecutingAssembly().Location; } }

    public static Version LeerVersion(string tag)
    {
        tag = (tag ?? "").Trim().TrimStart('v', 'V');
        Version v;
        return Version.TryParse(tag, out v) ? v : null;
    }

    // RSA de 3072 bits con SHA-256 (proveedor 24 = el que sabe SHA-256; llave temporal, no se guarda en Windows).
    public static RSACryptoServiceProvider NuevoRsa()
    {
        var cp = new CspParameters(24) { Flags = CspProviderFlags.CreateEphemeralKey };
        return new RSACryptoServiceProvider(cp);
    }

    public static bool FirmaValida(byte[] datos, byte[] firma, string llaveXml)
    {
        if (string.IsNullOrEmpty(llaveXml) || datos == null || firma == null) return false;
        try
        {
            using (var rsa = NuevoRsa())
            {
                rsa.FromXmlString(llaveXml);
                return rsa.VerifyData(datos, "SHA256", firma);
            }
        }
        catch { return false; }
    }

    // Solo la copia instalada (Lateral.exe) se actualiza; las de prueba (Lateral_nueva.exe) no.
    static bool EsInstalada { get { return string.Equals(Path.GetFileName(ExeActual), "Lateral.exe", StringComparison.OrdinalIgnoreCase); } }

    // Se llama cada minuto: busca una vez al día, o al momento si acabas de activarla. aMano = el botón
    // "Buscar actualización": busca aunque la actualización automática esté apagada, y en una copia que no se
    // actualiza sola (Lateral_nueva.exe, por ejemplo) solo dice si hay versión nueva, sin bajarla.
    public static void Revisar(Barra m, bool ahora, bool aMano = false)
    {
        if (aMano && Pendiente != null) { m.TrasBuscar("lista la " + VersionPendiente, true); return; }
        if (aMano && buscando) return;
        if ((!m.Cfg.Actualizar && !aMano) || buscando || Pendiente != null) return;
        if (!ahora && (DateTime.Now - m.Cfg.UltimaBusqueda).TotalHours < 24) return;
        if (!EsInstalada && !aMano) { if (ahora) m.TrasBuscar("solo se actualiza la copia instalada", true); return; }
        bool preparar = EsInstalada;
        buscando = true;
        m.Cfg.UltimaBusqueda = DateTime.Now;
        try { m.Cfg.Guardar(); } catch { }
        ThreadPool.QueueUserWorkItem(_ =>
        {
            string res;
            try { res = Buscar(preparar); } catch (Exception ex) { res = "error: " + ex.Message; }
            m.Dispatcher.BeginInvoke((Action)(() => { buscando = false; Barra.Log("actualización: " + res); m.TrasBuscar(res, ahora); }));
        });
    }

    // Pregunta a GitHub; si hay una versión más nueva, la baja, revisa su firma y la deja lista en una carpeta temporal.
    public static string Buscar(bool preparar)
    {
        if (string.IsNullOrEmpty(LlavePublica)) return "sin llave pública: no se instala nada";
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        using (var wc = new WebClient())
        {
            wc.Headers[HttpRequestHeader.UserAgent] = "Lateral/" + Actual;
            wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
            string json = wc.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest");
            string tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
            var v = LeerVersion(tag);
            if (v == null) return "no entendí la versión publicada";
            if (v <= Actual) return "al día (" + tag + ")";
            string zip = null, sig = null, base_ = "https://github.com/" + Repo + "/releases/download/";
            foreach (Match mm in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
            {
                string u = mm.Groups[1].Value;
                if (!u.StartsWith(base_, StringComparison.Ordinal)) continue;
                if (u.EndsWith(".zip.sig", StringComparison.Ordinal)) sig = u;
                else if (u.EndsWith(".zip", StringComparison.Ordinal)) zip = u;
            }
            if (zip == null || sig == null) return "la " + tag + " no trae zip firmado: no se instala";
            if (!preparar) return "hay versión nueva: " + tag;
            byte[] datos = wc.DownloadData(zip), firma;
            try { firma = Convert.FromBase64String(wc.DownloadString(sig).Trim()); } catch { return "firma ilegible en la " + tag + ": no se instala"; }
            if (!FirmaValida(datos, firma, LlavePublica)) return "FIRMA INVÁLIDA en la " + tag + ": no se instala";
            string dir = Path.Combine(Path.GetTempPath(), "lateral_actualizacion_" + v);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            string archivo = Path.Combine(dir, "paquete.zip");
            File.WriteAllBytes(archivo, datos);
            ZipFile.ExtractToDirectory(archivo, Path.Combine(dir, "x"));   // no deja escribir fuera de la carpeta
            string raiz = Path.Combine(dir, "x", "Lateral");
            if (!File.Exists(Path.Combine(raiz, "Lateral.exe"))) return "el zip de la " + tag + " no trae Lateral.exe";
            VersionPendiente = tag; Pendiente = raiz;
            return "lista la " + tag;
        }
    }

    // Copia la versión nueva sobre la carpeta de Lateral. El exe en uso no se puede pisar pero sí renombrar:
    // queda como Lateral_anterior.exe (por si hay que regresar). Tus apps y ajustes no se tocan (el zip no los trae).
    public static string Instalar(string nueva, string dir)
    {
        string exe = Path.Combine(dir, "Lateral.exe"), ant = Path.Combine(dir, "Lateral_anterior.exe");
        try
        {
            string raiz = Path.GetFullPath(nueva).TrimEnd('\\') + "\\";
            foreach (var f in Directory.GetFiles(raiz, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetFullPath(f).Substring(raiz.Length);
                if (rel.Equals("Lateral.exe", StringComparison.OrdinalIgnoreCase)) continue;
                string dest = Path.GetFullPath(Path.Combine(dir, rel));
                if (!dest.StartsWith(Path.GetFullPath(dir).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(f, dest, true);
            }
            if (File.Exists(ant)) File.Delete(ant);
            if (File.Exists(exe)) File.Move(exe, ant);
            try { File.Copy(Path.Combine(raiz, "Lateral.exe"), exe); }
            catch { if (!File.Exists(exe) && File.Exists(ant)) File.Move(ant, exe); throw; }
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }
}
