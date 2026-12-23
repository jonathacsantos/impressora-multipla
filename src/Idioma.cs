using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;

namespace ImpressoraMultipla
{
    /// <summary>
    /// Os textos são escritos em português no código, e cada arquivo de src/idiomas traduz esses textos.
    /// Para incluir um idioma: copie idiomas/en.json, traduza e acrescente uma linha em Nomes.
    /// </summary>
    public static class Idioma
    {
        public const string Padrao = "pt-BR";

        public static readonly Dictionary<string, string> Nomes = new Dictionary<string, string>
        {
            { "pt-BR", "Português (Brasil)" }, { "en", "English" }, { "es", "Español" }, { "fr", "Français" }, { "de", "Deutsch" }
        };

        static Dictionary<string, string> textos = new Dictionary<string, string>();
        public static string Atual { get; private set; } = Padrao;

        public static void Usar(string codigo)
        {
            if (codigo == null || !Nomes.ContainsKey(codigo)) codigo = Padrao;
            textos = codigo == Padrao ? new Dictionary<string, string>() : Ler(codigo);
            Atual = codigo;
        }

        public static Dictionary<string, string> Ler(string codigo)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("idiomas." + codigo + ".json"))
                return (Dictionary<string, string>)new DataContractJsonSerializer(typeof(Dictionary<string, string>),
                    new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(s);
        }

        public static string T(string portugues, params object[] valores)
        {
            var texto = textos.TryGetValue(portugues, out var traduzido) ? traduzido : portugues;
            return valores.Length == 0 ? texto : string.Format(texto, valores);
        }
    }
}
