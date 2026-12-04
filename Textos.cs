// Textos en español e inglés. Cada texto se escribe junto a su traducción: T.X("Hola", "Hello").
// Idioma "auto" usa el de Windows: español si Windows está en español, inglés si no.
using System.Globalization;

static class T
{
    public static string Idioma = "auto";   // auto, es, en

    public static bool Ingles
    {
        get
        {
            if (Idioma == "en") return true;
            if (Idioma == "es") return false;
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es";
        }
    }

    public static string X(string es, string en) { return Ingles ? en : es; }
}
