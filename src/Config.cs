using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace ImpressoraMultipla
{
    /// <summary>Folha = página pronta (PDF) redesenhada em cada destino. Direto = bytes originais repassados sem alteração.</summary>
    public enum Tipo { Folha = 0, Direto = 1 }

    [DataContract]
    public class Destino
    {
        [DataMember] public string Impressora { get; set; }
        [DataMember] public int Copias { get; set; } = 1;
    }

    [DataContract]
    public class ImpressoraVirtual
    {
        [DataMember] public string Nome { get; set; }
        [DataMember] public Tipo Tipo { get; set; }
        [DataMember] public int Porta { get; set; }
        [DataMember] public string Modelo { get; set; }
        [DataMember] public bool Perguntar { get; set; }
        [DataMember] public bool TamanhoOriginal { get; set; }
        [DataMember] public List<Destino> Destinos { get; set; } = new List<Destino>();

        [OnDeserialized]
        void Completar(StreamingContext _) { if (Destinos == null) Destinos = new List<Destino>(); }

        public override string ToString() => Nome;
    }

    [DataContract]
    public class Config
    {
        public const string NomePadrao = "Impressora Múltipla";
        public const int PrimeiraPorta = 9410;

        [DataMember] public string Idioma { get; set; } = ImpressoraMultipla.Idioma.Padrao;
        [DataMember] public string Tema { get; set; } = ImpressoraMultipla.Tema.Automatico;
        [DataMember] public List<ImpressoraVirtual> Impressoras { get; set; } = new List<ImpressoraVirtual>();

        public static string Pasta { get; set; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ImpressoraMultipla");
        public static string Arquivo => Path.Combine(Pasta, "config.json");

        public static Config Carregar()
        {
            if (!File.Exists(Arquivo))
            {
                var nova = new Config { Idioma = ImpressoraMultipla.Idioma.Atual };
                nova.Impressoras.Add(new ImpressoraVirtual { Nome = ImpressoraMultipla.Idioma.T(NomePadrao), Tipo = Tipo.Folha, Porta = PrimeiraPorta });
                return nova;
            }
            using (var f = File.OpenRead(Arquivo))
            {
                var c = (Config)new DataContractJsonSerializer(typeof(Config)).ReadObject(f);
                if (c.Tema == null) c.Tema = ImpressoraMultipla.Tema.Automatico; // arquivo da versão 1.0
                if (c.Impressoras == null) c.Impressoras = new List<ImpressoraVirtual>();
                return c;
            }
        }

        /// <summary>Grava primeiro num arquivo ao lado, para uma queda de energia não estragar a configuração.</summary>
        public void Salvar()
        {
            Directory.CreateDirectory(Pasta);
            var temp = Arquivo + ".novo";
            using (var f = File.Create(temp))
                new DataContractJsonSerializer(typeof(Config)).WriteObject(f, this);
            if (File.Exists(Arquivo)) File.Replace(temp, Arquivo, null);
            else File.Move(temp, Arquivo);
        }

        public int ProximaPorta()
        {
            var p = PrimeiraPorta;
            while (Impressoras.Any(i => i.Porta == p) || PortaOcupada(p)) p++;
            return p;
        }

        static bool PortaOcupada(int porta) =>
            System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties()
                .GetActiveTcpListeners().Any(e => e.Port == porta);
    }

    public static class Registro
    {
        static readonly object trava = new object();
        public static string Arquivo => Path.Combine(Config.Pasta, "registro.txt");

        public static void Anotar(string texto)
        {
            try
            {
                lock (trava)
                {
                    Directory.CreateDirectory(Config.Pasta);
                    var info = new FileInfo(Arquivo);
                    if (info.Exists && info.Length > 1000000)
                    {
                        File.Delete(Arquivo + ".antigo");
                        File.Move(Arquivo, Arquivo + ".antigo");
                    }
                    File.AppendAllText(Arquivo, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + texto + Environment.NewLine);
                }
            }
            catch (IOException) { }                 // o registro nunca pode impedir uma impressão
            catch (UnauthorizedAccessException) { }
        }
    }
}
