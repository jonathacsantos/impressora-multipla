using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using ImpressoraMultipla;

static class Testes
{
    static int falhas, porta = 19410;
    static string pasta;

    static int Main()
    {
        pasta = Path.Combine(Path.GetTempPath(), "im-testes-" + Guid.NewGuid().ToString("N"));
        Config.Pasta = pasta;
        Rodar("Cópia sai em todos os destinos, com o número de cópias", Distribui);
        Rodar("Um destino com erro não atrapalha os outros, e Repetir manda só o que faltou", FalhaIsolada);
        Rodar("Cupom/etiqueta chega byte a byte igual", BytesIguais);
        Rodar("Impressão que chega pela metade não é impressa", Incompleta);
        Rodar("Conexão vazia é ignorada", Vazia);
        Rodar("Cupom enviado para impressora do tipo Folha avisa em vez de imprimir lixo", TipoErrado);
        Rodar("Sem destino marcado: guarda, e Repetir usa os marcados depois", SemDestino);
        Rodar("Perguntar: usa a escolha, e cancelar não imprime", Pergunta);
        Rodar("30 impressões simultâneas não se misturam", Simultaneas);
        Rodar("Impressora removida para de escutar", Remocao);
        Rodar("Outros computadores da rede não conseguem conectar", SoLocal);
        Rodar("Configuração salva e lida igual", Configuracao);
        Rodar("Posição na folha: nada fora da área imprimível e sem ampliar", Posicao);
        Rodar("PDF é desenhado no lugar certo", DesenhaPdf);
        Rodar("PDF estragado dá erro claro", PdfEstragado);
        Rodar("Idiomas carregam", Idiomas);
        Directory.Delete(pasta, true);
        Console.WriteLine(falhas == 0 ? "TODOS OS TESTES PASSARAM" : falhas + " TESTE(S) FALHARAM");
        return falhas;
    }

    static void Rodar(string nome, Action teste)
    {
        porta++;
        try { teste(); Console.WriteLine("ok     " + nome); }
        catch (Exception e) { falhas++; Console.WriteLine("FALHOU " + nome + "\n       " + e); }
    }

    static void Igual<T>(T esperado, T veio, string oque = "")
    {
        if (!EqualityComparer<T>.Default.Equals(esperado, veio)) throw new Exception(oque + " esperado <" + esperado + ">, veio <" + veio + ">");
    }

    static readonly byte[] PdfFalso = Encoding.ASCII.GetBytes("%PDF-1.7 teste");

    sealed class Cena : IDisposable
    {
        public readonly ImpressoraVirtual Imp;
        public List<ImpressoraVirtual> Todas;
        public readonly ConcurrentQueue<KeyValuePair<string, byte[]>> Saidas = new ConcurrentQueue<KeyValuePair<string, byte[]>>();
        public readonly ConcurrentQueue<Trabalho> Fins = new ConcurrentQueue<Trabalho>();
        public readonly HashSet<string> Quebradas = new HashSet<string>();
        public readonly Distribuidor D;

        public Cena(Tipo tipo, params string[] destinos)
        {
            Imp = new ImpressoraVirtual { Nome = "V", Tipo = tipo, Porta = porta, Destinos = destinos.Select(d => new Destino { Impressora = d }).ToList() };
            Todas = new List<ImpressoraVirtual> { Imp };
            D = new Distribuidor(() => Todas.ToArray(), Path.Combine(pasta, "t" + porta));
            D.Enviar = (o, t, dados, d) =>
            {
                lock (Quebradas) if (Quebradas.Contains(d.Impressora)) throw new IOException("sem papel");
                Saidas.Enqueue(new KeyValuePair<string, byte[]>(d.Impressora, dados));
            };
            D.Mudou = t => { if (t.Situacao != "Enviando…") Fins.Enqueue(t); };
            Igual(0, D.Atualizar().Count, "portas com falha");
        }

        public void Mandar(byte[] dados)
        {
            using (var c = new TcpClient()) { c.Connect(IPAddress.Loopback, Imp.Porta); c.GetStream().Write(dados, 0, dados.Length); }
        }

        public Trabalho Esperar(int quantos = 1)
        {
            for (var n = 0; n < 500 && Fins.Count < quantos; n++) Thread.Sleep(20);
            Igual(quantos, Fins.Count, "trabalhos concluídos");
            return Fins.Last();
        }

        public string Nomes() => string.Join(",", Saidas.Select(s => s.Key).OrderBy(s => s));
        public int Guardados() => Directory.GetFiles(Path.Combine(pasta, "t" + Imp.Porta)).Length;
        public void Dispose() => D.Dispose();
    }

    static void Distribui()
    {
        using (var c = new Cena(Tipo.Folha, "A", "B", "C"))
        {
            c.Imp.Destinos[1].Copias = 3;
            c.Mandar(PdfFalso);
            Igual(false, c.Esperar().Falhou);
            Igual("A,B,B,B,C", c.Nomes());
            Igual(0, c.Guardados(), "arquivos temporários");
        }
    }

    static void FalhaIsolada()
    {
        using (var c = new Cena(Tipo.Folha, "A", "B", "C"))
        {
            c.Quebradas.Add("B");
            c.Mandar(PdfFalso);
            var t = c.Esperar();
            Igual(true, t.Falhou);
            Igual("A,C", c.Nomes());
            Igual(1, c.Guardados());
            lock (c.Quebradas) c.Quebradas.Clear();
            c.D.Repetir(t);
            Igual(false, c.Esperar(2).Falhou);
            Igual("A,B,C", c.Nomes());
            Igual(0, c.Guardados());
        }
    }

    static void BytesIguais()
    {
        using (var c = new Cena(Tipo.Direto, "A", "B"))
        {
            var dados = new byte[3000000];
            new Random(7).NextBytes(dados);
            c.Mandar(dados);
            c.Esperar();
            Igual(2, c.Saidas.Count);
            foreach (var s in c.Saidas) Igual(true, s.Value.SequenceEqual(dados), "bytes iguais");
        }
    }

    static void Incompleta()
    {
        using (var c = new Cena(Tipo.Direto, "A"))
        {
            var s = new TcpClient();
            s.Connect(IPAddress.Loopback, c.Imp.Porta);
            s.GetStream().Write(new byte[1000], 0, 1000);
            Thread.Sleep(200);
            s.Client.LingerState = new LingerOption(true, 0); // corta a conexão de forma brusca
            s.Client.Close();
            Igual(true, c.Esperar().Falhou);
            Igual(0, c.Saidas.Count);
        }
    }

    static void Vazia()
    {
        using (var c = new Cena(Tipo.Direto, "A"))
        {
            c.Mandar(new byte[0]);
            Thread.Sleep(300);
            Igual(0, c.Fins.Count + c.Saidas.Count + c.Guardados());
        }
    }

    static void TipoErrado()
    {
        using (var c = new Cena(Tipo.Folha, "A"))
        {
            c.Mandar(Encoding.ASCII.GetBytes("^XA^FDzebra^XZ"));
            Igual(true, c.Esperar().Falhou);
            Igual(0, c.Saidas.Count);
        }
    }

    static void SemDestino()
    {
        using (var c = new Cena(Tipo.Folha))
        {
            c.Mandar(PdfFalso);
            var t = c.Esperar();
            Igual(true, t.Falhou);
            c.Imp.Destinos = new List<Destino> { new Destino { Impressora = "Z" } };
            c.D.Repetir(t);
            c.Esperar(2);
            Igual("Z", c.Nomes());
        }
    }

    static void Pergunta()
    {
        using (var c = new Cena(Tipo.Folha, "A", "B"))
        {
            c.Imp.Perguntar = true;
            c.D.Escolher = i => new List<Destino> { new Destino { Impressora = "B" } };
            c.Mandar(PdfFalso);
            c.Esperar();
            Igual("B", c.Nomes());
            c.D.Escolher = i => null;
            c.Mandar(PdfFalso);
            Igual(false, c.Esperar(2).Falhou);
            Igual("B", c.Nomes());
            Igual(0, c.Guardados());
        }
    }

    static void Simultaneas()
    {
        using (var c = new Cena(Tipo.Direto, "A", "B"))
        {
            var ts = Enumerable.Range(1, 30).Select(n => new Thread(() => c.Mandar(Enumerable.Repeat((byte)n, 50000 + n).ToArray()))).ToList();
            ts.ForEach(t => t.Start());
            ts.ForEach(t => t.Join());
            c.Esperar(30);
            Igual(60, c.Saidas.Count);
            foreach (var s in c.Saidas) Igual(true, s.Value.Length == 50000 + s.Value[0] && s.Value.All(b => b == s.Value[0]), "trabalho inteiro");
        }
    }

    static void Remocao()
    {
        using (var c = new Cena(Tipo.Folha, "A"))
        {
            c.Todas = new List<ImpressoraVirtual>();
            c.D.Atualizar();
            try { c.Mandar(PdfFalso); } catch (SocketException) { return; }
            throw new Exception("a porta continuou aberta");
        }
    }

    static void SoLocal()
    {
        using (var c = new Cena(Tipo.Folha, "A"))
        {
            var e = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().First(x => x.Port == c.Imp.Porta);
            Igual(IPAddress.Loopback, e.Address);
        }
    }

    static void Configuracao()
    {
        var c = Config.Carregar();
        Igual(Config.NomePadrao, c.Impressoras.Single().Nome);
        c.Impressoras[0].Destinos.Add(new Destino { Impressora = "Cozinha \"ção\" \\\\srv\\hp", Copias = 4 });
        c.Impressoras[0].Perguntar = true;
        c.Idioma = "es";
        c.Salvar();
        c.Salvar();
        var l = Config.Carregar();
        Igual("es", l.Idioma);
        Igual(true, l.Impressoras[0].Perguntar);
        Igual("Cozinha \"ção\" \\\\srv\\hp", l.Impressoras[0].Destinos[0].Impressora);
        Igual(4, l.Impressoras[0].Destinos[0].Copias);
        Igual(true, l.ProximaPorta() != l.Impressoras[0].Porta);
    }

    static void Posicao()
    {
        var a4 = new SizeF(827, 1169);
        var util = new SizeF(793, 1135);
        var r = ImpressaoFolha.Posicionar(a4, a4, util, 17, 17, false);
        Igual(true, r.X >= 0 && r.Y >= 0 && r.Right <= util.Width + .1 && r.Bottom <= util.Height + .1, "dentro da área " + r);
        r = ImpressaoFolha.Posicionar(a4, a4, util, 17, 17, true);
        Igual(new RectangleF(-17, -17, 827, 1169), r);
        r = ImpressaoFolha.Posicionar(new SizeF(300, 200), a4, util, 17, 17, false);
        Igual(300f, r.Width);
        Igual(0f, r.Y);
        r = ImpressaoFolha.Posicionar(a4, new SizeF(315, 1169), new SizeF(283, 1169), 16, 0, false);
        Igual(true, r.Right <= 283.1f, "A4 em bobina de 80 mm");
        Igual(300f, ImpressaoFolha.Resolucao(600));
        Igual(203f, ImpressaoFolha.Resolucao(203));
    }

    /// <summary>PDF A4 com um retângulo vermelho no quarto superior esquerdo.</summary>
    static byte[] PdfReal()
    {
        const string desenho = "1 0 0 rg 0 421 297.5 421 re f";
        var partes = new[] {
            "<</Type/Catalog/Pages 2 0 R>>", "<</Type/Pages/Kids[3 0 R]/Count 1>>",
            "<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]/Contents 4 0 R>>",
            "<</Length " + desenho.Length + ">>stream\n" + desenho + "\nendstream" };
        var s = new StringBuilder("%PDF-1.4\n");
        var pos = new List<int>();
        for (var i = 0; i < partes.Length; i++) { pos.Add(s.Length); s.Append(i + 1).Append(" 0 obj").Append(partes[i]).Append("endobj\n"); }
        var x = s.Length;
        s.Append("xref\n0 5\n0000000000 65535 f \n");
        foreach (var p in pos) s.Append(p.ToString("D10")).Append(" 00000 n \n");
        s.Append("trailer<</Size 5/Root 1 0 R>>\nstartxref\n").Append(x).Append("\n%%EOF");
        return Encoding.ASCII.GetBytes(s.ToString());
    }

    static void DesenhaPdf()
    {
        using (var pdf = new Pdf(PdfReal()))
        {
            Igual(1, pdf.Paginas);
            Igual(826, (int)pdf.Tamanho(0).Width);
            using (var b = pdf.Desenhar(0, 827, 1169))
            {
                Igual(Color.Red.ToArgb(), b.GetPixel(100, 100).ToArgb());
                Igual(Color.White.ToArgb(), b.GetPixel(700, 100).ToArgb());
                Igual(Color.White.ToArgb(), b.GetPixel(100, 1000).ToArgb());
            }
        }
    }

    static void PdfEstragado()
    {
        try { new Pdf(PdfFalso).Dispose(); } catch (InvalidDataException) { return; }
        throw new Exception("aceitou PDF estragado");
    }

    static void Idiomas()
    {
        foreach (var i in Idioma.Nomes.Keys) { Idioma.Usar(i); Igual(i, Idioma.Atual); Igual(true, Idioma.T("Falhou: {0}", "x").Contains("x")); }
        Idioma.Usar("xx");
        Igual("pt-BR", Idioma.Atual);
    }
}
