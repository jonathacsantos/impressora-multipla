using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ImpressoraMultipla
{
    static class Estilo
    {
        public static readonly Color Azul = Color.FromArgb(23, 105, 170);
        public static readonly Color Cinza = Color.FromArgb(95, 99, 104);
        public static readonly Font Normal = new Font("Segoe UI", 10f);
        public static readonly Font Negrito = new Font("Segoe UI", 11f, FontStyle.Bold);
        public static readonly Font Grande = new Font("Segoe UI", 16f, FontStyle.Bold);

        public static Label Texto(string t, Font fonte = null, Color? cor = null) => new Label
        {
            Text = t, AutoSize = true, Font = fonte ?? Normal, ForeColor = cor ?? Color.FromArgb(32, 33, 36),
            Margin = new Padding(3, 6, 3, 3), UseMnemonic = false, Anchor = AnchorStyles.Left
        };

        public static Button Botao(string t, EventHandler clique, bool principal = false)
        {
            var b = new Button
            {
                Text = t, AutoSize = true, Padding = new Padding(10, 4, 10, 4), Margin = new Padding(3, 6, 6, 6),
                FlatStyle = FlatStyle.Flat, BackColor = principal ? Azul : Color.White, ForeColor = principal ? Color.White : Azul,
                UseVisualStyleBackColor = false, UseMnemonic = false
            };
            b.FlatAppearance.BorderColor = Azul;
            if (clique != null) b.Click += clique;
            return b;
        }

        public static FlowLayoutPanel Linha(params Control[] c)
        {
            var p = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = Padding.Empty };
            p.Controls.AddRange(c);
            return p;
        }

        public static TableLayoutPanel Coluna() => new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 0, Padding = new Padding(16, 10, 16, 10),
            ColumnStyles = { new ColumnStyle(SizeType.Percent, 100) }
        };

        public static void Por(TableLayoutPanel t, Control c, float porcento = 0)
        {
            t.RowStyles.Add(porcento > 0 ? new RowStyle(SizeType.Percent, porcento) : new RowStyle(SizeType.AutoSize));
            t.Controls.Add(c, 0, t.RowCount++);
        }

        public static void Preparar(Form f, Aplicativo app)
        {
            f.Font = Normal;
            f.BackColor = Color.White;
            f.Icon = app.Icone;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.AutoScaleDimensions = new SizeF(96, 96);
        }
    }

    /// <summary>Lista de impressoras reais com caixinha para marcar e número de cópias.</summary>
    sealed class ListaDestinos : DataGridView
    {
        ImpressoraVirtual atual;
        bool carregando;
        public event Action Alterado = () => { };

        public ListaDestinos()
        {
            Dock = DockStyle.Fill;
            AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = RowHeadersVisible = MultiSelect = false;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            BackgroundColor = Color.White;
            BorderStyle = BorderStyle.FixedSingle;
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            GridColor = Color.Gainsboro;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            EditMode = DataGridViewEditMode.EditOnEnter;
            DefaultCellStyle.SelectionBackColor = Color.FromArgb(227, 240, 250);
            DefaultCellStyle.SelectionForeColor = Color.Black;
            DefaultCellStyle.Padding = new Padding(2, 5, 2, 5);
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = Idioma.T("Usar"), FillWeight = 12 });
            Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Idioma.T("Impressora"), ReadOnly = true, FillWeight = 46 });
            var copias = new DataGridViewComboBoxColumn { HeaderText = Idioma.T("Cópias"), FillWeight = 15, FlatStyle = FlatStyle.Flat };
            for (var n = 1; n <= 20; n++) copias.Items.Add(n.ToString());
            Columns.Add(copias);
            Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Idioma.T("Situação"), ReadOnly = true, FillWeight = 27 });
            foreach (DataGridViewColumn c in Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            CurrentCellDirtyStateChanged += (s, e) => { if (IsCurrentCellDirty) CommitEdit(DataGridViewDataErrorContexts.Commit); };
            CellValueChanged += (s, e) => { if (!carregando && e.RowIndex >= 0) Alterado(); };
            CellClick += (s, e) =>
            {
                // clicar no nome também marca: alvo maior, mais fácil de acertar
                if (e.RowIndex >= 0 && (e.ColumnIndex == 1 || e.ColumnIndex == 3))
                    Rows[e.RowIndex].Cells[0].Value = !(bool)Rows[e.RowIndex].Cells[0].Value;
            };
        }

        public void Mostrar(ImpressoraVirtual virtual_, List<ImpressoraWindows> todas)
        {
            carregando = true;
            atual = virtual_;
            Rows.Clear();
            if (atual != null)
            {
                var reais = todas.Where(p => !p.EhVirtual).ToList();
                var driver = todas.FirstOrDefault(p => p.Porta == Spooler.PrefixoPorta + atual.Porta)?.Driver;
                foreach (var p in reais)
                    Incluir(p.Nome, p.Desligada ? Idioma.T("Desligada: sai quando ligar")
                        : atual.Tipo == Tipo.Direto && driver != null && p.Driver != driver ? Idioma.T("Modelo diferente: pode sair errado")
                        : Idioma.T("Pronta"));
                foreach (var d in atual.Destinos.Where(d => reais.All(p => p.Nome != d.Impressora)))
                    Incluir(d.Impressora, Idioma.T("Não encontrada"));
            }
            ClearSelection();
            carregando = false;
        }

        void Incluir(string nome, string situacao)
        {
            var d = atual.Destinos.FirstOrDefault(x => x.Impressora == nome);
            Rows.Add(d != null, nome, Math.Max(1, Math.Min(20, d?.Copias ?? 1)).ToString(), situacao);
        }

        public List<Destino> Marcados() => Rows.Cast<DataGridViewRow>().Where(r => (bool)r.Cells[0].Value)
            .Select(r => new Destino { Impressora = (string)r.Cells[1].Value, Copias = int.Parse((string)r.Cells[2].Value) }).ToList();
    }

    sealed class TelaPrincipal : Form
    {
        readonly Aplicativo app;
        readonly ComboBox qual = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330, Margin = new Padding(3, 9, 6, 6) };
        readonly Label explicacao = Estilo.Texto("", null, Estilo.Cinza);
        readonly ListaDestinos destinos = new ListaDestinos();
        readonly CheckBox perguntar = new CheckBox { AutoSize = true };
        readonly CheckBox original = new CheckBox { AutoSize = true };
        readonly Label salvo = Estilo.Texto("", null, Color.FromArgb(24, 128, 56));
        readonly ListView historico = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, MultiSelect = false
        };
        readonly Button repetir, excluir, testar;
        bool carregando;

        ImpressoraVirtual Atual => qual.SelectedItem as ImpressoraVirtual;

        public TelaPrincipal(Aplicativo app)
        {
            this.app = app;
            SuspendLayout();
            Estilo.Preparar(this, app);
            Text = Idioma.T(Config.NomePadrao);
            ClientSize = new Size(780, 690);
            MinimumSize = new Size(640, 600);
            StartPosition = FormStartPosition.CenterScreen;

            excluir = Estilo.Botao(Idioma.T("Excluir"), async (s, e) => await Excluir());
            testar = Estilo.Botao(Idioma.T("Imprimir teste"), async (s, e) => await Testar(), true);
            repetir = Estilo.Botao(Idioma.T("Repetir"), (s, e) => { if (TrabalhoMarcado != null) app.Repetir(TrabalhoMarcado); });
            perguntar.Text = Idioma.T("Perguntar para onde enviar a cada impressão");
            original.Text = Idioma.T("Manter o tamanho original (pode cortar as bordas)");

            var idiomas = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Anchor = AnchorStyles.Right, Margin = new Padding(3, 10, 3, 3) };
            foreach (var nome in Idioma.Nomes.Values) idiomas.Items.Add(nome);
            idiomas.SelectedItem = Idioma.Nomes[Idioma.Atual];
            idiomas.SelectionChangeCommitted += (s, e) =>
            {
                var codigo = Idioma.Nomes.First(n => n.Value == (string)idiomas.SelectedItem).Key;
                if (codigo != Idioma.Atual) BeginInvoke((Action)(() => app.TrocarIdioma(codigo)));
            };
            var topo = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
            topo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            topo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topo.Controls.Add(Estilo.Texto(Idioma.T("Imprima uma vez, saia em várias"), Estilo.Grande, Estilo.Azul), 0, 0);
            topo.Controls.Add(idiomas, 1, 0);

            var c = Estilo.Coluna();
            Estilo.Por(c, topo);
            Estilo.Por(c, Estilo.Texto(Idioma.T("1. Ao imprimir em qualquer programa, escolha esta impressora:"), Estilo.Negrito));
            Estilo.Por(c, Estilo.Linha(qual, Estilo.Botao(Idioma.T("+ Nova"), async (s, e) => await Nova()), excluir));
            Estilo.Por(c, explicacao);
            Estilo.Por(c, Estilo.Texto(Idioma.T("2. Marque onde a impressão deve sair:"), Estilo.Negrito));
            Estilo.Por(c, destinos, 60);
            Estilo.Por(c, perguntar);
            Estilo.Por(c, original);
            Estilo.Por(c, Estilo.Linha(testar, Estilo.Botao(Idioma.T("Atualizar lista"), (s, e) => Recarregar()), salvo));
            Estilo.Por(c, Estilo.Texto(Idioma.T("Últimas impressões"), Estilo.Negrito));
            Estilo.Por(c, historico, 40);
            Estilo.Por(c, Estilo.Linha(repetir, Estilo.Botao(Idioma.T("Copiar diagnóstico"), (s, e) => CopiarDiagnostico())));
            Controls.Add(c);

            historico.Columns.Add(Idioma.T("Hora"));
            historico.Columns.Add(Idioma.T("Impressora"));
            historico.Columns.Add(Idioma.T("Situação"));
            historico.Resize += (s, e) => AjustarColunas();
            historico.SelectedIndexChanged += (s, e) => repetir.Enabled = TrabalhoMarcado?.Falhou == true && TrabalhoMarcado.Arquivo != null;
            qual.SelectedIndexChanged += (s, e) => MostrarAtual();
            destinos.Alterado += Gravar;
            perguntar.CheckedChanged += (s, e) => Gravar();
            original.CheckedChanged += (s, e) => Gravar();

            ResumeLayout(true);
            Listar(app.Config.Impressoras.FirstOrDefault());
            AtualizarHistorico();
        }

        Trabalho TrabalhoMarcado => historico.SelectedItems.Count == 0 ? null : (Trabalho)historico.SelectedItems[0].Tag;

        void AjustarColunas()
        {
            var w = historico.ClientSize.Width;
            historico.Columns[0].Width = w * 13 / 100;
            historico.Columns[1].Width = w * 27 / 100;
            historico.Columns[2].Width = w * 60 / 100 - 4;
        }

        void Listar(ImpressoraVirtual escolhida)
        {
            qual.Items.Clear();
            qual.Items.AddRange(app.Config.Impressoras.ToArray());
            if (escolhida != null) qual.SelectedItem = escolhida;
            else MostrarAtual();
        }

        void Recarregar() => MostrarAtual();

        void MostrarAtual()
        {
            carregando = true;
            var i = Atual;
            salvo.Text = "";
            explicacao.Text = i == null ? Idioma.T("Clique em \"+ Nova\" para criar a primeira.")
                : i.Tipo == Tipo.Folha ? Idioma.T("Tipo Folha: documentos comuns, em impressoras de qualquer marca.")
                : Idioma.T("Tipo Cupom/Etiqueta: impressoras térmicas do mesmo modelo de \"{0}\".", i.Modelo);
            excluir.Enabled = testar.Enabled = perguntar.Enabled = original.Enabled = destinos.Enabled = i != null;
            original.Visible = i?.Tipo != Tipo.Direto;
            perguntar.Checked = i?.Perguntar == true;
            original.Checked = i?.TamanhoOriginal == true;
            destinos.Mostrar(i, Spooler.Listar());
            carregando = false;
        }

        void Gravar()
        {
            if (carregando || Atual == null) return;
            Atual.Destinos = destinos.Marcados();
            Atual.Perguntar = perguntar.Checked;
            Atual.TamanhoOriginal = original.Checked;
            app.Salvar();
            salvo.Text = Idioma.T("✓ Salvo");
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
                    Listar(t.Resultado);
                }
                finally { Enabled = true; Activate(); }
            }
        }

        async Task Excluir()
        {
            var i = Atual;
            if (MessageBox.Show(this, Idioma.T("Excluir \"{0}\"? As suas impressoras reais não mudam.", i.Nome), Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Enabled = false;
            try
            {
                if (!await Admin.Remover(i)) return;
                app.Config.Impressoras.Remove(i);
                app.Salvar();
                Listar(app.Config.Impressoras.FirstOrDefault());
            }
            finally { Enabled = true; Activate(); }
        }

        /// <summary>Passa pela impressora virtual de verdade, então testa o caminho inteiro.</summary>
        async Task Testar()
        {
            var i = Atual;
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

        public void AtualizarHistorico()
        {
            var marcado = TrabalhoMarcado;
            historico.BeginUpdate();
            historico.Items.Clear();
            foreach (var t in app.Historico)
                historico.Items.Add(new ListViewItem(new[] { t.Hora.ToString("HH:mm:ss"), t.Origem.Nome, t.Situacao })
                {
                    Tag = t, ForeColor = t.Falhou ? Color.FromArgb(179, 38, 30) : Color.Black, Selected = t == marcado
                });
            historico.EndUpdate();
            AjustarColunas();
            repetir.Enabled = TrabalhoMarcado?.Falhou == true && TrabalhoMarcado.Arquivo != null;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } // continua ao lado do relógio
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

    sealed class TelaNova : Form
    {
        readonly TextBox nome = new TextBox { Width = 380, MaxLength = 60 };
        readonly RadioButton folha = new RadioButton { AutoSize = true, Checked = true, Font = Estilo.Negrito };
        readonly RadioButton direto = new RadioButton { AutoSize = true, Font = Estilo.Negrito };
        readonly ComboBox modelo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380, Enabled = false };
        readonly List<ImpressoraWindows> existentes = Spooler.Listar();
        readonly Aplicativo app;
        public ImpressoraVirtual Resultado { get; private set; }

        public TelaNova(Aplicativo app)
        {
            this.app = app;
            SuspendLayout();
            Estilo.Preparar(this, app);
            Text = Idioma.T("Nova impressora");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(560, 400);

            folha.Text = Idioma.T("Folha");
            direto.Text = Idioma.T("Cupom ou etiqueta");
            modelo.Items.AddRange(existentes.Where(p => !p.EhVirtual).Select(p => (object)p.Nome).ToArray());
            direto.CheckedChanged += (s, e) => modelo.Enabled = direto.Checked;

            var c = Estilo.Coluna();
            Estilo.Por(c, Estilo.Texto(Idioma.T("Nome que vai aparecer no Windows:")));
            Estilo.Por(c, nome);
            Estilo.Por(c, Estilo.Texto(Idioma.T("O que você vai imprimir?")));
            Estilo.Por(c, folha);
            Estilo.Por(c, Estilo.Texto(Idioma.T("Pedidos, notas, PDF, fotos. Funciona com qualquer marca."), null, Estilo.Cinza));
            Estilo.Por(c, direto);
            Estilo.Por(c, Estilo.Texto(Idioma.T("Impressoras térmicas iguais ou compatíveis entre si. Qual é o modelo?"), null, Estilo.Cinza));
            Estilo.Por(c, modelo);
            Estilo.Por(c, Estilo.Texto(Idioma.T("O Windows vai pedir permissão de administrador."), null, Estilo.Cinza));
            var ok = Estilo.Botao(Idioma.T("Criar"), (s, e) => Confirmar(), true);
            var cancelar = Estilo.Botao(Idioma.T("Cancelar"), null);
            cancelar.DialogResult = DialogResult.Cancel;
            Estilo.Por(c, Estilo.Linha(ok, cancelar));
            Controls.Add(c);
            AcceptButton = ok;
            CancelButton = cancelar;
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
                Estilo.Preparar(f, app);
                f.Text = i.Nome;
                f.ClientSize = new Size(600, 400);
                f.StartPosition = FormStartPosition.CenterScreen;
                f.TopMost = true;
                f.MinimizeBox = f.MaximizeBox = false;
                var lista = new ListaDestinos();
                var c = Estilo.Coluna();
                Estilo.Por(c, Estilo.Texto(Idioma.T("Onde esta impressão deve sair?"), Estilo.Negrito));
                Estilo.Por(c, lista, 100);
                var ok = Estilo.Botao(Idioma.T("Imprimir"), null, true);
                var nao = Estilo.Botao(Idioma.T("Cancelar"), null);
                ok.DialogResult = DialogResult.OK;
                nao.DialogResult = DialogResult.Cancel;
                Estilo.Por(c, Estilo.Linha(ok, nao));
                f.Controls.Add(c);
                f.AcceptButton = ok;
                f.CancelButton = nao;
                f.ResumeLayout(true);
                f.Shown += (s, e) => f.Activate();
                lista.Mostrar(i, Spooler.Listar());
                return f.ShowDialog() == DialogResult.OK ? lista.Marcados() : null;
            }
        }
    }
}
