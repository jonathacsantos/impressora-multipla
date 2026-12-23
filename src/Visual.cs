using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ImpressoraMultipla
{
    /// <summary>Cores, fontes, medidas e desenhos usados em todas as telas.</summary>
    static class Visual
    {
        // Azul: fundo de botões e chaves. Destaque: o mesmo azul em letras e ícones, legível em cada tema.
        public static Color Azul, AzulEscuro, Destaque, Topo, Realce, Superficie, Fundo, Texto, Suave, Linha, Apagado, Verde, Ambar, Vermelho;

        static Color Cor(int rgb) => Color.FromArgb(unchecked((int)0xFF000000) | rgb);

        public static void DefinirCores(bool escuro)
        {
            Azul = Cor(escuro ? 0x2374B5 : 0x1769AA);
            AzulEscuro = Cor(escuro ? 0x1C5F96 : 0x11548A);
            Destaque = Cor(escuro ? 0x7DBDF0 : 0x1769AA);
            Topo = Cor(escuro ? 0x163F63 : 0x1769AA);
            Realce = Cor(escuro ? 0x24384B : 0xEAF3FB);
            Superficie = Cor(escuro ? 0x23272E : 0xFFFFFF);
            Fundo = Cor(escuro ? 0x181B20 : 0xF3F6FA);
            Texto = Cor(escuro ? 0xECEFF4 : 0x1F2937);
            Suave = Cor(escuro ? 0xA3ACBA : 0x646C7A);
            Linha = Cor(escuro ? 0x3A414C : 0xDDE2EA);
            Apagado = Cor(escuro ? 0x5B6472 : 0xAAB2BE);
            Verde = Cor(escuro ? 0x5FD08A : 0x15803D);
            Ambar = Cor(escuro ? 0xF2B35E : 0xB45309);
            Vermelho = Cor(escuro ? 0xFF8A80 : 0xB91C1C);
        }

        public static readonly Font Normal = new Font("Segoe UI", 10f);
        public static readonly Font Pequena = new Font("Segoe UI", 9f);
        public static readonly Font Forte = new Font("Segoe UI Semibold", 10.5f);
        public static readonly Font Titulo = new Font("Segoe UI Semibold", 16f);

        static readonly float fator = LerFator();
        static float LerFator() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }

        /// <summary>Converte uma medida de tela normal para a escala do Windows (125%, 150%...).</summary>
        public static int E(float n) => (int)Math.Round(n * fator);

        public static GraphicsPath Redondo(RectangleF r, float raio)
        {
            var d = Math.Min(raio * 2, Math.Min(r.Width, r.Height));
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Preencher(Graphics g, RectangleF r, float raio, Color cor, Color? borda = null)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Redondo(r, raio))
            using (var b = new SolidBrush(cor))
            {
                g.FillPath(b, p);
                if (borda != null) using (var c = new Pen(borda.Value, Math.Max(1, E(1)))) g.DrawPath(c, p);
            }
        }

        /// <summary>Desenho de impressora comum ou térmica, sem depender de fonte de ícones.</summary>
        public static void Impressora(Graphics g, RectangleF r, Color cor, bool cupom)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float u = r.Width / 20f;
            RectangleF R(float x, float y, float w, float h) => new RectangleF(r.X + x * u, r.Y + y * u, w * u, h * u);
            using (var c = new Pen(cor, 1.6f * u) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                void Caixa(RectangleF q, float raio) { using (var p = Redondo(q, raio * u)) g.DrawPath(c, p); }
                if (cupom)
                {
                    Caixa(R(2, 10, 16, 8), 2);
                    g.DrawLines(c, new[] { R(6, 10, 0, 0).Location, R(6, 2, 0, 0).Location, R(14, 2, 0, 0).Location, R(14, 10, 0, 0).Location });
                    g.DrawLine(c, R(8.5f, 5, 0, 0).Location, R(11.5f, 5, 0, 0).Location);
                }
                else
                {
                    g.DrawLines(c, new[] { R(5, 7, 0, 0).Location, R(5, 2, 0, 0).Location, R(15, 2, 0, 0).Location, R(15, 7, 0, 0).Location });
                    g.DrawLines(c, new[] { R(5, 14, 0, 0).Location, R(2, 14, 0, 0).Location, R(2, 7, 0, 0).Location, R(18, 7, 0, 0).Location, R(18, 14, 0, 0).Location, R(15, 14, 0, 0).Location });
                    Caixa(R(5, 11, 10, 7), 0.8f);
                }
            }
        }

        public static Label Rotulo(string texto, Font fonte = null, Color? cor = null) => new Label
        {
            Text = texto, Font = fonte ?? Normal, ForeColor = cor ?? Texto, AutoSize = true, UseMnemonic = false,
            Margin = new Padding(0, E(4), 0, E(4)), Anchor = AnchorStyles.Left | AnchorStyles.Right
        };

        public static void Preparar(Form f, Aplicativo app, int largura, int altura)
        {
            f.AutoScaleMode = AutoScaleMode.None; // as medidas já passam por E()
            f.Font = Normal;
            f.BackColor = Fundo;
            f.ForeColor = Texto;
            f.Icon = app.Icone;
            Tema.Janela(f);
            var tela = Screen.PrimaryScreen.WorkingArea;
            f.ClientSize = new Size(Math.Min(E(largura), tela.Width - E(20)), Math.Min(E(altura), tela.Height - E(50)));
        }

        public static TableLayoutPanel Pilha(Padding margem)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 0, Padding = margem, Margin = Padding.Empty };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        /// <summary>altura: 0 = conforme o conteúdo; -1 = todo o espaço que sobrar.</summary>
        public static T Por<T>(TableLayoutPanel t, T c, int altura = 0) where T : Control
        {
            t.RowStyles.Add(altura < 0 ? new RowStyle(SizeType.Percent, 100) : altura > 0 ? new RowStyle(SizeType.Absolute, altura) : new RowStyle(SizeType.AutoSize));
            t.Controls.Add(c, 0, t.RowCount++);
            return c;
        }
    }

    enum Estilo { Principal, Comum, Discreto }

    /// <summary>Botão de cantos arredondados.</summary>
    sealed class Botao : Button
    {
        bool sobre, apertado;
        public Estilo Estilo { get; }
        public bool Escolhido { get; set; }

        public Botao(string texto, Estilo estilo, EventHandler clique = null)
        {
            Estilo = estilo;
            Text = texto;
            Font = estilo == Estilo.Principal ? Visual.Forte : Visual.Normal;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, Visual.E(8), 0);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = true;
            if (clique != null) Click += clique;
        }

        public override Size GetPreferredSize(Size _)
        {
            var t = TextRenderer.MeasureText(Text, Font);
            return new Size(t.Width + Visual.E(Estilo == Estilo.Discreto ? 16 : 26), Math.Max(t.Height + Visual.E(12), Visual.E(34)));
        }

        protected override void OnMouseEnter(EventArgs e) { sobre = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { sobre = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { apertado = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { apertado = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var fundo = Parent?.BackColor ?? Visual.Fundo;
            g.Clear(fundo);
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            var escuro = Estilo == Estilo.Principal || Escolhido || fundo == Visual.Topo;
            Color cor, letra = escuro ? Color.White : Visual.Destaque;
            Color? borda = null;
            if (!Enabled) { cor = Visual.Linha; letra = Visual.Suave; }
            else if (escuro) cor = sobre || apertado ? Visual.AzulEscuro : Estilo == Estilo.Discreto ? fundo : Visual.Azul;
            else if (Estilo == Estilo.Discreto) cor = sobre ? Visual.Realce : fundo;
            else { cor = sobre ? Visual.Realce : Visual.Superficie; borda = Visual.Linha; }
            Visual.Preencher(g, r, Visual.E(8), cor, borda);
            if (Focused && ShowFocusCues)
                using (var p = Visual.Redondo(RectangleF.Inflate(r, -Visual.E(3), -Visual.E(3)), Visual.E(6)))
                using (var c = new Pen(letra) { DashStyle = DashStyle.Dot }) g.DrawPath(c, p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, letra,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Caixa branca de cantos arredondados que agrupa conteúdo.</summary>
    sealed class Cartao : Panel
    {
        public Cartao(int margem)
        {
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            Padding = new Padding(Visual.E(margem));
            BackColor = Visual.Superficie;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Visual.Fundo);
            Visual.Preencher(e.Graphics, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), Visual.E(12), Visual.Superficie, Visual.Linha);
        }
    }

    /// <summary>Linha com chave liga/desliga. Clicar em qualquer ponto muda; opcionalmente mostra o número de cópias.</summary>
    sealed class LinhaChave : Control
    {
        const int MaximoCopias = 20;
        bool ligado, sobre;
        int copias = 1;
        string detalhe = "";

        public bool Impressora, Cupom;
        public Color CorDetalhe = Visual.Suave; // lida ao criar, já com o tema atual
        public event Action Mudou = () => { };

        public LinhaChave()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = Visual.Forte;
            Height = Visual.E(58);
            Margin = Padding.Empty;
            AccessibleRole = AccessibleRole.CheckButton;
        }

        public string Detalhe { get => detalhe; set { detalhe = value; AccessibleDescription = value; Invalidate(); } }
        public bool Ligado { get => ligado; set { ligado = value; Invalidate(); } }
        public int Copias { get => copias; set { copias = Math.Max(1, Math.Min(MaximoCopias, value)); Invalidate(); } }

        Rectangle Chave => new Rectangle(Width - Visual.E(56), (Height - Visual.E(24)) / 2, Visual.E(44), Visual.E(24));
        Rectangle Menos => new Rectangle(Chave.Left - Visual.E(100), (Height - Visual.E(28)) / 2, Visual.E(28), Visual.E(28));
        Rectangle Mais => new Rectangle(Chave.Left - Visual.E(42), Menos.Top, Menos.Width, Menos.Height);
        bool MostraCopias => Impressora && ligado;

        void Alternar() { Ligado = !ligado; Avisar(AccessibleEvents.StateChange); }
        void Copiar(int n) { var antes = copias; Copias = copias + n; if (copias != antes) Avisar(AccessibleEvents.ValueChange); }
        void Avisar(AccessibleEvents evento) { AccessibilityNotifyClients(evento, -1); Mudou(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            // zona um pouco maior que o desenho: errar por pouco não desliga a impressora
            var zona = Rectangle.FromLTRB(Menos.Left - Visual.E(6), 0, Mais.Right + Visual.E(6), Height);
            if (MostraCopias && zona.Contains(e.Location)) Copiar(e.X < (Menos.Left + Mais.Right) / 2 ? -1 : 1);
            else Alternar();
        }

        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) Alternar();
            else if (MostraCopias && (e.KeyCode == Keys.Right || e.KeyCode == Keys.Add || e.KeyCode == Keys.Oemplus)) Copiar(1);
            else if (MostraCopias && (e.KeyCode == Keys.Left || e.KeyCode == Keys.Subtract || e.KeyCode == Keys.OemMinus)) Copiar(-1);
            else return;
            e.Handled = true;
        }
        protected override void OnMouseEnter(EventArgs e) { sobre = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { sobre = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Visual.Superficie);
            var r = new RectangleF(1, Visual.E(2), Width - 3, Height - Visual.E(4) - 1);
            var fundo = ligado && Impressora ? Visual.Realce : sobre ? Visual.Fundo : Visual.Superficie;
            Visual.Preencher(g, r, Visual.E(8), fundo, Focused && ShowFocusCues ? Visual.Destaque : (Color?)null);

            var x = Visual.E(12);
            if (Impressora)
            {
                var lado = Visual.E(22);
                Visual.Impressora(g, new RectangleF(x, (Height - lado) / 2f, lado, lado), ligado ? Visual.Destaque : Visual.Suave, Cupom);
                x += lado + Visual.E(12);
            }
            var fim = (MostraCopias ? Menos.Left : Chave.Left) - Visual.E(8);
            const TextFormatFlags UMA_LINHA = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            var h = Font.Height;
            var h2 = detalhe.Length > 0 ? Visual.Pequena.Height : 0;
            var y = (Height - h - h2) / 2;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, y, fim - x, h), Visual.Texto, UMA_LINHA);
            if (h2 > 0) TextRenderer.DrawText(g, detalhe, Visual.Pequena, new Rectangle(x, y + h, fim - x, h2), CorDetalhe, UMA_LINHA);

            if (MostraCopias)
            {
                Redondinho(g, Menos, false, copias > 1);
                Redondinho(g, Mais, true, copias < MaximoCopias);
                TextRenderer.DrawText(g, copias.ToString(), Font, Rectangle.FromLTRB(Menos.Right, 0, Mais.Left, Height), Visual.Texto,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            var c = Chave;
            Visual.Preencher(g, c, c.Height / 2f, ligado ? Visual.Azul : Visual.Apagado);
            var bola = c.Height - Visual.E(6);
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, ligado ? c.Right - bola - Visual.E(3) : c.Left + Visual.E(3), c.Top + Visual.E(3), bola, bola);
        }

        static void Redondinho(Graphics g, Rectangle r, bool mais, bool ativo)
        {
            Visual.Preencher(g, r, r.Height / 2f, Visual.Superficie, Visual.Linha);
            using (var c = new Pen(ativo ? Visual.Destaque : Visual.Linha, Visual.E(2)))
            {
                float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f, t = Visual.E(5);
                g.DrawLine(c, cx - t, cy, cx + t, cy);
                if (mais) g.DrawLine(c, cx, cy - t, cx, cy + t);
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new Acessivel(this);
        sealed class Acessivel : ControlAccessibleObject
        {
            readonly LinhaChave dono;
            public Acessivel(LinhaChave d) : base(d) { dono = d; }
            public override string Name => dono.Text;
            public override string Value => dono.MostraCopias ? dono.Copias.ToString() : null;
            public override AccessibleStates State => base.State | (dono.ligado ? AccessibleStates.Checked : 0);
            public override void DoDefaultAction() => dono.Alternar();
        }
    }

    /// <summary>Opção grande para escolher uma entre duas (Folha ou Cupom).</summary>
    sealed class CartaoEscolha : RadioButton
    {
        readonly string explicacao;
        readonly bool cupom;

        public CartaoEscolha(string titulo, string explicacao, bool cupom)
        {
            Text = titulo;
            this.explicacao = explicacao;
            this.cupom = cupom;
            AccessibleDescription = explicacao;
            Dock = DockStyle.Fill;
            Cursor = Cursors.Hand;
            Font = Visual.Forte;
            Margin = new Padding(0, 0, 0, Visual.E(10));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            Visual.Preencher(g, new RectangleF(1, 1, Width - 3, Height - 3), Visual.E(10), Checked ? Visual.Realce : Visual.Superficie, Checked || Focused ? Visual.Destaque : Visual.Linha);
            var lado = Visual.E(30);
            Visual.Impressora(g, new RectangleF(Visual.E(18), (Height - lado) / 2f, lado, lado), Checked ? Visual.Destaque : Visual.Suave, cupom);
            var x = Visual.E(66);
            var w = Width - x - Visual.E(14);
            var h2 = TextRenderer.MeasureText(g, explicacao, Visual.Pequena, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            var y = (Height - Font.Height - h2) / 2;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, y, w, Font.Height), Visual.Texto, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, explicacao, Visual.Pequena, new Rectangle(x, y + Font.Height, w, h2), Visual.Suave, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }
}
