using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static ImpressoraMultipla.Visual;

namespace ImpressoraMultipla
{
    /// <summary>Impressoras reais, cada uma com sua chave e número de cópias.</summary>
    sealed class ListaDestinos : Panel
    {
        string mostrado;
        public event Action Alterado = () => { };

        public ListaDestinos()
        {
            Dock = DockStyle.Fill;
            AutoScroll = true;
            BackColor = Superficie;
            Tema.Nativo(this);
            Margin = Padding.Empty;
        }

        public void Mostrar(ImpressoraVirtual atual, List<ImpressoraWindows> todas)
        {
            var linhas = new List<LinhaChave>();
            if (atual != null)
            {
                var driver = todas.FirstOrDefault(p => p.Porta == Spooler.PrefixoPorta + atual.Porta)?.Driver;
                Destino Marcado(string nome) => atual.Destinos.FirstOrDefault(d => d.Impressora == nome);
                foreach (var p in todas.Where(p => !p.EhVirtual && (!p.EhDoSistema || Marcado(p.Nome) != null)))
                {
                    var diferente = atual.Tipo == Tipo.Direto && driver != null && p.Driver != driver;
                    linhas.Add(Nova(p.Nome, Marcado(p.Nome), atual.Tipo,
                        p.Desligada ? Idioma.T("Desligada: sai quando ligar") : diferente ? Idioma.T("Modelo diferente: pode sair errado") : Idioma.T("Pronta"),
                        p.Desligada ? Suave : diferente ? Ambar : Verde));
                }
                foreach (var d in atual.Destinos.Where(d => todas.All(p => p.Nome != d.Impressora)))
                    linhas.Add(Nova(d.Impressora, d, atual.Tipo, Idioma.T("Não encontrada"), Vermelho));
            }

            // A lista é relida sempre que a janela volta para a frente; só redesenha se algo mudou.
            var novo = atual?.Porta + "|" + string.Join("|", linhas.Select(l => l.Text + l.Detalhe + l.Ligado + l.Copias));
            if (novo == mostrado) { linhas.ForEach(l => l.Dispose()); return; }
            mostrado = novo;

            SuspendLayout();
            foreach (var c in Controls.Cast<Control>().ToList()) c.Dispose();
            if (linhas.Count == 0)
                Controls.Add(new Label
                {
                    Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Suave, UseMnemonic = false,
                    Text = atual == null ? Idioma.T("Clique em \"+ Nova\" para criar a primeira.") : Idioma.T("Nenhuma impressora encontrada. Instale suas impressoras no Windows e volte aqui.")
                });
            // Dock.Top empilha ao contrário, por isso a ordem invertida
            for (var n = linhas.Count - 1; n >= 0; n--) { linhas[n].TabIndex = n; Controls.Add(linhas[n]); }
            ResumeLayout(true);
        }

        LinhaChave Nova(string nome, Destino d, Tipo tipo, string detalhe, Color cor)
        {
            var l = new LinhaChave
            {
                Text = nome, Detalhe = detalhe, CorDetalhe = cor, Ligado = d != null, Copias = d?.Copias ?? 1,
                Impressora = true, Cupom = tipo == Tipo.Direto, Dock = DockStyle.Top
            };
            l.Mudou += () => { mostrado = null; Alterado(); };
            return l;
        }

        public List<Destino> Marcados() => Controls.OfType<LinhaChave>().Where(l => l.Ligado).OrderBy(l => l.TabIndex)
            .Select(l => new Destino { Impressora = l.Text, Copias = l.Copias }).ToList();
    }

    sealed class TelaPrincipal : Form
    {
        const string PaginaDoProjeto = "https://github.com/jonathacsantos/impressora-multipla";

        readonly Aplicativo app;
        readonly FlowLayoutPanel abas = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = Padding.Empty };
        readonly Label pergunta = Rotulo("", Forte);
        readonly ListaDestinos destinos = new ListaDestinos();
        readonly LinhaChave perguntar = new LinhaChave { Dock = DockStyle.Fill, Font = Normal };
        readonly Botao testar, repetir, menu;
        readonly Label ultima = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false, Font = Pequena, Margin = Padding.Empty };
        ImpressoraVirtual atual;
        bool carregando;

        public TelaPrincipal(Aplicativo app)
        {
            this.app = app;
            SuspendLayout();
            Preparar(this, app, 560, 680);
            MinimumSize = new Size(E(460), Math.Min(E(560), Height));
            Text = Idioma.T(Config.NomePadrao);
            StartPosition = FormStartPosition.CenterScreen;

            menu = new Botao("•••", Estilo.Discreto, (s, e) => AbrirMenu()) { Anchor = AnchorStyles.Right, AccessibleName = Idioma.T("Mais opções") };
            testar = new Botao(Idioma.T("Imprimir teste"), Estilo.Principal, async (s, e) => await Testar()) { AutoSize = false, Dock = DockStyle.Fill, Margin = new Padding(0, E(12), 0, E(4)) };
            repetir = new Botao(Idioma.T("Repetir"), Estilo.Comum, (s, e) => { var t = app.Historico.FirstOrDefault(); if (t != null) app.Repetir(t); }) { Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            perguntar.Text = Idioma.T("Perguntar para onde enviar a cada impressão");

            var fora = Pilha(Padding.Empty);
            Por(fora, Cabecalho(), E(84));
            var c = Por(fora, Pilha(new Padding(E(20), E(14), E(20), E(8))), -1);
            Por(c, abas);

            var cartao = Por(c, new Cartao(12), -1);
            var dentro = Pilha(Padding.Empty);
            dentro.BackColor = Superficie;
            pergunta.Margin = new Padding(E(8), E(2), 0, E(8));
            Por(dentro, pergunta);
            Por(dentro, destinos, -1);
            Por(dentro, new Panel { Dock = DockStyle.Fill, BackColor = Linha, Margin = new Padding(E(8), E(6), E(8), E(6)) }, E(13));
            Por(dentro, perguntar, E(40));
            cartao.Controls.Add(dentro);

            Por(c, testar, E(60));
            var rodape = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty };
            rodape.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            rodape.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            rodape.Controls.Add(ultima, 0, 0);
            rodape.Controls.Add(repetir, 1, 0);
            Por(c, rodape, E(44));
            Controls.Add(fora);

            destinos.Alterado += Gravar;
            perguntar.Mudou += Gravar;
            Activated += (s, e) => { if (Enabled) MostrarAtual(); };
            ResumeLayout(true);

            atual = app.Config.Impressoras.FirstOrDefault();
            MontarAbas();
            AtualizarHistorico();
            ActiveControl = testar;
        }

        Control Cabecalho()
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Topo, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty, Padding = new Padding(E(20), 0, E(14), 0) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var desenho = new Panel { Size = new Size(E(38), E(38)), Anchor = AnchorStyles.None, Margin = new Padding(0, 0, E(14), 0) };
            desenho.Paint += (s, e) => Impressora(e.Graphics, new RectangleF(E(2), E(2), E(34), E(34)), Color.White, false);
            var textos = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
            var titulo = Rotulo(Idioma.T(Config.NomePadrao), Titulo, Color.White);
            var frase = Rotulo(Idioma.T("Imprima uma vez, saia em várias"), Pequena, Color.FromArgb(222, 236, 248));
            titulo.Margin = frase.Margin = Padding.Empty;
            textos.Controls.Add(titulo);
            textos.Controls.Add(frase);
            t.Controls.Add(desenho, 0, 0);
            t.Controls.Add(textos, 1, 0);
            t.Controls.Add(menu, 2, 0);
            return t;
        }

        void MontarAbas()
        {
            abas.SuspendLayout();
            foreach (var c in abas.Controls.Cast<Control>().ToList()) c.Dispose();
            // com uma impressora só, a aba dela seria um botão que não faz nada
            if (app.Config.Impressoras.Count > 1)
                foreach (var i in app.Config.Impressoras)
                    abas.Controls.Add(new Botao(i.Nome, Estilo.Comum, (s, e) => { atual = i; MontarAbas(); }) { Escolhido = i == atual });
            abas.Controls.Add(new Botao(Idioma.T("+ Nova"), Estilo.Discreto, async (s, e) => await Nova()));
            foreach (Control c in abas.Controls) c.Margin = new Padding(0, 0, E(8), E(10));
            abas.ResumeLayout(true);
            MostrarAtual();
        }

        void MostrarAtual()
        {
            carregando = true;
            pergunta.Text = atual == null ? "" : Idioma.T("Tudo que eu imprimir em \"{0}\" sai em:", atual.Nome);
            testar.Enabled = perguntar.Enabled = atual != null;
            perguntar.Ligado = atual?.Perguntar == true;
            destinos.Mostrar(atual, Spooler.Listar());
            carregando = false;
        }

        void Gravar()
        {
            if (carregando || atual == null) return;
            atual.Destinos = destinos.Marcados();
            atual.Perguntar = perguntar.Ligado;
            app.Salvar();
            AtualizarHistorico();
        }

        void AbrirMenu()
        {
            var m = Tema.Menu();
            m.Closed += (s, e) => BeginInvoke((Action)m.Dispose);
            if (atual != null)
            {
                if (atual.Tipo == Tipo.Folha)
                    ((ToolStripMenuItem)m.Items.Add(Idioma.T("Manter o tamanho original (pode cortar as bordas)"), null, (s, e) =>
                    {
                        atual.TamanhoOriginal = !atual.TamanhoOriginal;
                        app.Salvar();
                    })).Checked = atual.TamanhoOriginal;
                m.Items.Add(Idioma.T("Excluir \"{0}\"", atual.Nome).Replace("&", "&&"), null, async (s, e) => await Excluir());
                m.Items.Add(new ToolStripSeparator());
            }
            m.Items.Add(Idioma.T("Últimas impressões"), null, (s, e) => { using (var t = new TelaHistorico(app)) t.ShowDialog(this); });
            m.Items.Add(Idioma.T("Copiar diagnóstico"), null, (s, e) => CopiarDiagnostico());
            m.Items.Add(Idioma.T("Página do projeto"), null, (s, e) => Process.Start(PaginaDoProjeto));
            var idiomas = new ToolStripMenuItem(Idioma.Atual == "en" ? "Language" : Idioma.T("Idioma") + " / Language");
            foreach (var n in Idioma.Nomes)
                idiomas.DropDownItems.Add(new ToolStripMenuItem(n.Value, null, (s, e) => BeginInvoke((Action)(() => app.TrocarIdioma(n.Key)))) { Checked = n.Key == Idioma.Atual });
            m.Items.Add(idiomas);
            var temas = new ToolStripMenuItem(Idioma.T("Tema"));
            foreach (var t in new[] { new[] { Tema.Automatico, Idioma.T("Igual ao Windows") }, new[] { Tema.Claro, Idioma.T("Claro") }, new[] { Tema.Escuro, Idioma.T("Escuro") } })
                temas.DropDownItems.Add(new ToolStripMenuItem(t[1], null, (s, e) => BeginInvoke((Action)(() => app.TrocarTema(t[0])))) { Checked = t[0] == app.Config.Tema });
            m.Items.Add(temas);
            m.Show(menu, new Point(menu.Width, menu.Height), ToolStripDropDownDirection.BelowLeft);
        }

        async Task Nova()
        {
            using (var t = new TelaNova(app))
            {
                if (t.ShowDialog(this) != DialogResult.OK) return;
                Enabled = false;
                try
                {
                    if (!await Admin.Criar(t.Resultado)) return;
                    app.Config.Impressoras.Add(t.Resultado);
                    app.Salvar();
                    atual = t.Resultado;
                }
                finally { Enabled = true; Activate(); }
                MontarAbas();
            }
        }

        async Task Excluir()
        {
            var i = atual;
            if (MessageBox.Show(this, Idioma.T("Excluir \"{0}\"? As suas impressoras reais não mudam.", i.Nome), Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Enabled = false;
            try
            {
                if (!await Admin.Remover(i)) return;
                app.Config.Impressoras.Remove(i);
                app.Salvar();
                atual = app.Config.Impressoras.FirstOrDefault();
            }
            finally { Enabled = true; Activate(); }
            MontarAbas();
        }

        /// <summary>Passa pela impressora virtual de verdade, então testa o caminho inteiro.</summary>
        async Task Testar()
        {
            var i = atual;
            if (i.Destinos.Count == 0 && !i.Perguntar)
            {
                MessageBox.Show(this, Idioma.T("Marque pelo menos uma impressora antes de testar."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            testar.Enabled = false;
            try { await Task.Run(() => PaginaDeTeste.Imprimir(i.Nome)); }
            catch (Exception e) when (e is InvalidPrinterException || e is Win32Exception || e is InvalidOperationException)
            {
                Registro.Anotar("Teste: " + e);
                MessageBox.Show(this, Idioma.T("Não foi possível concluir: {0}", e.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { testar.Enabled = true; }
        }

        void CopiarDiagnostico()
        {
            var s = new StringBuilder();
            s.AppendLine("Impressora Múltipla " + Application.ProductVersion + " | " + Environment.OSVersion + " | " + Idioma.Atual);
            foreach (var i in app.Config.Impressoras)
                s.AppendLine("Virtual: " + i.Nome + " | " + i.Tipo + " | " + i.Porta + " | " + string.Join("; ", i.Destinos.Select(d => d.Impressora + " x" + d.Copias)));
            foreach (var p in Spooler.Listar())
                s.AppendLine("Windows: " + p.Nome + " | " + p.Driver + " | " + p.Porta + (p.Desligada ? " | off" : ""));
            if (File.Exists(Registro.Arquivo))
            {
                var linhas = File.ReadAllLines(Registro.Arquivo);
                foreach (var l in linhas.Skip(Math.Max(0, linhas.Length - 40))) s.AppendLine(l);
            }
            Clipboard.SetText(s.ToString());
            MessageBox.Show(this, Idioma.T("Copiado. Cole na mensagem para quem for ajudar. Contém os nomes das suas impressoras."), Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Uma linha só: o que falta fazer, a última impressão ou "pronto".</summary>
        public void AtualizarHistorico()
        {
            var t = app.Historico.FirstOrDefault();
            repetir.Visible = t?.Falhou == true && t.Arquivo != null;
            if (t != null)
            {
                ultima.Text = t.Hora.ToString("HH:mm") + "  " + t.Situacao;
                ultima.ForeColor = t.Falhou ? Vermelho : Verde;
            }
            else if (app.FaltaEscolher)
            {
                ultima.Text = Idioma.T("Falta ligar pelo menos uma impressora na lista acima.");
                ultima.ForeColor = Ambar;
            }
            else
            {
                ultima.Text = Inicio.ComWindows() ? Idioma.T("Pronto para imprimir. Inicia sozinho com o Windows.") : Idioma.T("Pronto para imprimir.");
                ultima.ForeColor = Verde;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); app.AvisarQueContinua(); }
            base.OnFormClosing(e);
        }
    }

    static class PaginaDeTeste
    {
        public static void Imprimir(string impressora)
        {
            using (var doc = new PrintDocument())
            using (var grande = new Font("Arial", 14, FontStyle.Bold))
            using (var normal = new Font("Arial", 9))
            {
                doc.PrinterSettings.PrinterName = impressora;
                doc.DocumentName = Idioma.T("Imprimir teste");
                doc.PrintController = new StandardPrintController();
                doc.PrintPage += (s, e) =>
                {
                    // cabe tanto numa folha A4 quanto num cupom de 58 mm
                    var largura = Math.Min(400f, e.Graphics.VisibleClipBounds.Width - 10);
                    var x = Math.Max(5f, Math.Min(60f, (e.Graphics.VisibleClipBounds.Width - largura) / 2));
                    e.Graphics.DrawString(impressora, grande, Brushes.Black, new RectangleF(x, x, largura, 60));
                    e.Graphics.DrawString(Idioma.T("Se esta página saiu em todas as impressoras marcadas, está tudo certo!") + "\n" + DateTime.Now.ToString("g"),
                        normal, Brushes.Black, new RectangleF(x, x + 60, largura, 90));
                };
                doc.Print();
            }
        }
    }

    sealed class TelaHistorico : Form
    {
        readonly Aplicativo app;
        readonly Botao repetir;
        readonly ListView lista = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, BorderStyle = BorderStyle.None,
            HeaderStyle = ColumnHeaderStyle.Nonclickable, ShowItemToolTips = true
        };

        public TelaHistorico(Aplicativo app)
        {
            this.app = app;
            Preparar(this, app, 640, 400);
            Text = Idioma.T("Últimas impressões");
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            lista.BackColor = Superficie;
            lista.ForeColor = Texto;
            Tema.Nativo(lista);
            // o cabeçalho nativo fica branco no tema escuro
            lista.OwnerDraw = true;
            lista.DrawItem += (s, e) => e.DrawDefault = true;
            lista.DrawSubItem += (s, e) => e.DrawDefault = true;
            lista.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(Superficie)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var l = new Pen(Linha)) e.Graphics.DrawLine(l, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, Pequena, Rectangle.Inflate(e.Bounds, -E(4), 0), Suave, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            lista.Columns.Add(Idioma.T("Hora"));
            lista.Columns.Add(Idioma.T("Impressora"));
            lista.Columns.Add(Idioma.T("Situação"));
            foreach (var t in app.Historico)
                lista.Items.Add(new ListViewItem(new[] { t.Hora.ToString("HH:mm:ss"), t.Origem.Nome, t.Situacao })
                { Tag = t, ToolTipText = t.Situacao, ForeColor = t.Falhou ? Vermelho : Texto });
            repetir = new Botao(Idioma.T("Repetir"), Estilo.Principal, (s, e) => { app.Repetir(Marcado); Close(); }) { Enabled = false };
            lista.SelectedIndexChanged += (s, e) => repetir.Enabled = Marcado?.Falhou == true && Marcado.Arquivo != null;
            lista.Resize += (s, e) => Ajustar();

            var fechar = new Botao(Idioma.T("Fechar"), Estilo.Comum) { DialogResult = DialogResult.Cancel };
            var c = Pilha(new Padding(E(16)));
            var cartao = Por(c, new Cartao(10), -1);
            cartao.Controls.Add(lista);
            var botoes = Por(c, new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, E(12), 0, 0) });
            botoes.Controls.AddRange(new Control[] { repetir, fechar });
            Controls.Add(c);
            CancelButton = fechar;
            Ajustar();
        }

        Trabalho Marcado => lista.SelectedItems.Count == 0 ? null : (Trabalho)lista.SelectedItems[0].Tag;

        void Ajustar()
        {
            var w = lista.ClientSize.Width;
            lista.Columns[0].Width = w * 14 / 100;
            lista.Columns[1].Width = w * 28 / 100;
            lista.Columns[2].Width = w * 58 / 100 - E(2);
        }
    }

    sealed class TelaNova : Form
    {
        readonly Aplicativo app;
        readonly TextBox nome = new TextBox { Dock = DockStyle.Fill, MaxLength = 60, Font = Forte, Margin = new Padding(0, 0, 0, E(12)) };
        readonly CartaoEscolha folha, direto;
        readonly Label qual = Rotulo(Idioma.T("Qual é a impressora térmica?"));
        readonly ComboBox modelo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        readonly List<ImpressoraWindows> existentes = Spooler.Listar();
        public ImpressoraVirtual Resultado { get; private set; }

        public TelaNova(Aplicativo app)
        {
            this.app = app;
            SuspendLayout();
            Preparar(this, app, 460, 450);
            Text = Idioma.T("Nova impressora");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;

            folha = new CartaoEscolha(Idioma.T("Folha"), Idioma.T("Pedidos, notas, PDF, fotos. Funciona com qualquer marca."), false) { Checked = true };
            direto = new CartaoEscolha(Idioma.T("Cupom ou etiqueta"), Idioma.T("Impressoras térmicas iguais ou compatíveis entre si."), true);
            nome.BackColor = modelo.BackColor = Superficie;
            nome.ForeColor = modelo.ForeColor = Texto;
            nome.BorderStyle = BorderStyle.FixedSingle;
            if (Tema.EhEscuro) modelo.FlatStyle = FlatStyle.Flat;
            modelo.Items.AddRange(existentes.Where(p => !p.EhVirtual && !p.EhDoSistema).Select(p => (object)p.Nome).ToArray());
            qual.Visible = modelo.Visible = false;
            direto.CheckedChanged += (s, e) => qual.Visible = modelo.Visible = direto.Checked;

            var c = Pilha(new Padding(E(20), E(16), E(20), E(16)));
            Por(c, Rotulo(Idioma.T("O que você vai imprimir?"), Forte));
            Por(c, folha, E(82));
            Por(c, direto, E(82));
            Por(c, Rotulo(Idioma.T("Nome que vai aparecer no Windows:")));
            Por(c, nome);
            Por(c, qual);
            Por(c, modelo);
            Por(c, new Panel { Margin = Padding.Empty, Size = Size.Empty }, -1);
            Por(c, Rotulo(Idioma.T("O Windows vai pedir permissão de administrador."), Pequena, Suave));
            var ok = new Botao(Idioma.T("Criar"), Estilo.Principal, (s, e) => Confirmar());
            var cancelar = new Botao(Idioma.T("Cancelar"), Estilo.Comum) { DialogResult = DialogResult.Cancel };
            var botoes = Por(c, new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, E(8), 0, 0) });
            botoes.Controls.AddRange(new Control[] { ok, cancelar });
            Controls.Add(c);
            AcceptButton = ok;
            CancelButton = cancelar;
            ActiveControl = nome;
            ResumeLayout(true);
        }

        void Confirmar()
        {
            var n = nome.Text.Trim();
            string erro = null;
            if (n.Length == 0) erro = Idioma.T("Escreva um nome.");
            else if (n.IndexOfAny(new[] { '\\', ',', '!', '"', '*', '?', '[', ']' }) >= 0) erro = Idioma.T("O nome não pode ter estes sinais: {0}", "\\ , ! \" * ? [ ]");
            else if (existentes.Any(p => string.Equals(p.Nome, n, StringComparison.CurrentCultureIgnoreCase))) erro = Idioma.T("Já existe uma impressora com esse nome.");
            else if (direto.Checked && modelo.SelectedItem == null) erro = Idioma.T("Escolha o modelo da impressora térmica.");
            if (erro != null)
            {
                MessageBox.Show(this, erro, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Resultado = new ImpressoraVirtual { Nome = n, Tipo = direto.Checked ? Tipo.Direto : Tipo.Folha, Porta = app.Config.ProximaPorta() };
            if (direto.Checked)
            {
                Resultado.Modelo = (string)modelo.SelectedItem;
                Resultado.Destinos.Add(new Destino { Impressora = Resultado.Modelo });
            }
            DialogResult = DialogResult.OK;
        }
    }

    sealed class TelaEscolher : Form
    {
        public static List<Destino> Perguntar(Aplicativo app, ImpressoraVirtual i)
        {
            using (var f = new TelaEscolher())
            {
                f.SuspendLayout();
                Preparar(f, app, 480, 440);
                f.Text = i.Nome;
                f.StartPosition = FormStartPosition.CenterScreen;
                f.TopMost = true;
                f.MinimizeBox = f.MaximizeBox = false;
                var lista = new ListaDestinos();
                var c = Pilha(new Padding(E(20), E(14), E(20), E(16)));
                Por(c, Rotulo(Idioma.T("Onde esta impressão deve sair?"), Forte));
                var cartao = Por(c, new Cartao(10), -1);
                cartao.Controls.Add(lista);
                var ok = new Botao(Idioma.T("Imprimir"), Estilo.Principal) { DialogResult = DialogResult.OK };
                var nao = new Botao(Idioma.T("Cancelar"), Estilo.Comum) { DialogResult = DialogResult.Cancel };
                var botoes = Por(c, new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, E(12), 0, 0) });
                botoes.Controls.AddRange(new Control[] { ok, nao });
                f.Controls.Add(c);
                f.AcceptButton = ok;
                f.CancelButton = nao;
                f.ActiveControl = ok;
                f.ResumeLayout(true);
                f.Shown += (s, e) => f.Activate();
                lista.Mostrar(i, Spooler.Listar());
                return f.ShowDialog() == DialogResult.OK ? lista.Marcados() : null;
            }
        }
    }
}
