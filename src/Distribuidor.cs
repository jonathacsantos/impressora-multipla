using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace ImpressoraMultipla
{
    public class Trabalho
    {
        public DateTime Hora = DateTime.Now;
        public ImpressoraVirtual Origem;
        public string Arquivo;
        public string Situacao = Idioma.T("Enviando…");
        public bool Falhou;
        /// <summary>Destinos que ainda faltam. Nulo quando ninguém foi escolhido: usa os marcados na hora de repetir.</summary>
        public List<Destino> Pendentes;
    }

    /// <summary>
    /// Escuta, só dentro do próprio computador, uma porta por impressora virtual. O Windows entrega cada impressão
    /// numa conexão, que é então repetida em todos os destinos.
    /// </summary>
    public sealed class Distribuidor : IDisposable
    {
        const int EsperaMaximaMs = 10 * 60 * 1000;

        readonly Dictionary<int, TcpListener> escutas = new Dictionary<int, TcpListener>();
        readonly string pastaTemporaria;
        readonly Func<IEnumerable<ImpressoraVirtual>> impressoras;

        /// <summary>Pergunta ao usuário para onde mandar. Retorna nulo se ele cancelar.</summary>
        public Func<ImpressoraVirtual, List<Destino>> Escolher;
        public Action<Trabalho> Mudou = t => { };
        public Action<ImpressoraVirtual, string, byte[], Destino> Enviar = EnviarParaWindows;

        public Distribuidor(Func<IEnumerable<ImpressoraVirtual>> impressoras, string pastaTemporaria)
        {
            this.impressoras = impressoras;
            this.pastaTemporaria = pastaTemporaria;
            Directory.CreateDirectory(pastaTemporaria);
            foreach (var velho in Directory.GetFiles(pastaTemporaria, "*.dat"))
                if (File.GetLastWriteTime(velho) < DateTime.Now.AddDays(-2)) Apagar(velho);
        }

        /// <summary>Abre as portas que faltam e fecha as removidas. Retorna os nomes que não puderam ser abertos.</summary>
        public List<string> Atualizar()
        {
            var atuais = impressoras().ToList();
            var falhas = new List<string>();
            lock (escutas)
            {
                foreach (var porta in escutas.Keys.Where(p => atuais.All(i => i.Porta != p)).ToList())
                {
                    escutas[porta].Stop();
                    escutas.Remove(porta);
                }
                foreach (var imp in atuais.Where(i => !escutas.ContainsKey(i.Porta)))
                {
                    var escuta = new TcpListener(IPAddress.Loopback, imp.Porta) { ExclusiveAddressUse = true };
                    try { escuta.Start(); }
                    catch (SocketException) { falhas.Add(imp.Nome); continue; }
                    escutas[imp.Porta] = escuta;
                    var porta = imp.Porta;
                    new Thread(() => Atender(escuta, porta)) { IsBackground = true, Name = "Porta " + porta }.Start();
                }
            }
            return falhas;
        }

        void Atender(TcpListener escuta, int porta)
        {
            while (true)
            {
                TcpClient cliente;
                try { cliente = escuta.AcceptTcpClient(); }
                catch (SocketException) { return; }        // porta fechada
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                Task.Factory.StartNew(() => Receber(cliente, porta), TaskCreationOptions.LongRunning);
            }
        }

        void Receber(TcpClient cliente, int porta)
        {
            var arquivo = Path.Combine(pastaTemporaria, Guid.NewGuid().ToString("N") + ".dat");
            var t = new Trabalho { Arquivo = arquivo, Origem = impressoras().FirstOrDefault(i => i.Porta == porta) };
            try
            {
                long tamanho;
                using (cliente)
                using (var saida = File.Create(arquivo))
                {
                    cliente.ReceiveTimeout = EsperaMaximaMs;
                    cliente.GetStream().CopyTo(saida);
                    tamanho = saida.Length;
                }
                if (tamanho == 0 || t.Origem == null) { Apagar(arquivo); return; } // só o Windows testando a porta
            }
            catch (Exception erro) when (erro is IOException || erro is SocketException || erro is UnauthorizedAccessException)
            {
                // Recebido pela metade: melhor não imprimir nada do que imprimir errado.
                Apagar(arquivo);
                t.Arquivo = null;
                Concluir(t, Idioma.T("Falhou: a impressão chegou incompleta. Imprima de novo."), true, erro);
                return;
            }
            Mudou(t);
            try
            {
                var destinos = t.Origem.Perguntar && Escolher != null ? Escolher(t.Origem) : t.Origem.Destinos.ToList();
                if (destinos == null) { Apagar(arquivo); t.Arquivo = null; Concluir(t, Idioma.T("Cancelada"), false); return; }
                Distribuir(t, destinos);
            }
            catch (Exception erro) { Concluir(t, Idioma.T("Falhou: {0}", erro.Message), true, erro); }
        }

        public void Repetir(Trabalho t)
        {
            if (t.Arquivo == null || !t.Falhou) return;
            t.Falhou = false;
            t.Situacao = Idioma.T("Enviando…");
            Mudou(t);
            Task.Factory.StartNew(() =>
            {
                try { Distribuir(t, t.Pendentes ?? t.Origem.Destinos.ToList()); }
                catch (Exception erro) { Concluir(t, Idioma.T("Falhou: {0}", erro.Message), true, erro); }
            }, TaskCreationOptions.LongRunning);
        }

        void Distribuir(Trabalho t, List<Destino> destinos)
        {
            if (destinos.Count == 0)
            {
                t.Pendentes = null;
                Concluir(t, Idioma.T("Nenhuma impressora marcada. Marque uma e clique em Repetir."), true);
                return;
            }
            var dados = File.ReadAllBytes(t.Arquivo);
            if (t.Origem.Tipo == Tipo.Folha && !PareceComPdf(dados))
            {
                t.Pendentes = destinos;
                Concluir(t, Idioma.T("Falhou: este programa envia cupom ou etiqueta. Crie uma impressora do tipo Cupom/Etiqueta para ele."), true);
                return;
            }

            var titulo = t.Origem.Nome + " " + t.Hora.ToString("HH:mm:ss");
            // Cada destino em separado: uma impressora com problema não segura as outras.
            var envios = destinos.Select(d => Task.Factory.StartNew(() =>
            {
                var falta = Math.Max(1, d.Copias);
                try
                {
                    for (; falta > 0; falta--) Enviar(t.Origem, titulo, dados, d);
                    return null;
                }
                catch (Exception erro)
                {
                    Registro.Anotar("Erro em " + d.Impressora + ": " + erro);
                    return new Destino { Impressora = d.Impressora, Copias = falta };
                }
            }, TaskCreationOptions.LongRunning)).ToArray();
            Task.WaitAll(envios);

            t.Pendentes = envios.Select(e => e.Result).Where(d => d != null).ToList();
            if (t.Pendentes.Count > 0)
            {
                Concluir(t, Idioma.T("Falhou em: {0}", string.Join(", ", t.Pendentes.Select(d => d.Impressora))), true);
                return;
            }
            Apagar(t.Arquivo);
            t.Arquivo = null;
            Concluir(t, Idioma.T("Enviada para {0}", string.Join(", ", destinos.Select(d =>
                d.Impressora + (d.Copias > 1 ? " (" + d.Copias + "x)" : "")))), false);
        }

        void Concluir(Trabalho t, string situacao, bool falhou, Exception erro = null)
        {
            t.Situacao = situacao;
            t.Falhou = falhou;
            Registro.Anotar("[" + t.Origem?.Nome + "] " + situacao + (erro == null ? "" : " | " + erro));
            Mudou(t);
        }

        public static bool PareceComPdf(byte[] d) =>
            d.Length > 4 && d[0] == '%' && d[1] == 'P' && d[2] == 'D' && d[3] == 'F';

        static void EnviarParaWindows(ImpressoraVirtual origem, string titulo, byte[] dados, Destino d)
        {
            if (origem.Tipo == Tipo.Direto) Spooler.EnviarDireto(d.Impressora, titulo, dados);
            else ImpressaoFolha.Imprimir(d.Impressora, titulo, dados, origem.TamanhoOriginal);
        }

        static void Apagar(string arquivo)
        {
            try { File.Delete(arquivo); }
            catch (IOException e) { Registro.Anotar("Não apagou temporário: " + e.Message); }
            catch (UnauthorizedAccessException e) { Registro.Anotar("Não apagou temporário: " + e.Message); }
        }

        public void Dispose()
        {
            lock (escutas)
            {
                foreach (var e in escutas.Values) e.Stop();
                escutas.Clear();
            }
        }
    }
}
