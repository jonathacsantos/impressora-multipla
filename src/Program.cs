using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ImpressoraMultipla
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            switch (args.FirstOrDefault())
            {
                case "--admin": return Admin.Executar(args.Skip(1).ToArray());
                case "--instalar": return Admin.Instalar(args.ElementAtOrDefault(1), args.Contains("--silencioso"));
                case "--desinstalar": return Admin.Desinstalar();
            }

            // Uma cópia por usuário: abrir de novo só mostra a janela da que já está rodando.
            using (var mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ImpressoraMultipla.Mostrar", out var primeira))
            {
                if (!primeira) { mostrar.Set(); return 0; }
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) =>
                {
                    Registro.Anotar("Erro na tela: " + e.Exception);
                    MessageBox.Show(e.Exception.Message, Idioma.T(Config.NomePadrao), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                };
                using (var app = new Aplicativo(!args.Contains("--fundo")))
                {
                    var espera = ThreadPool.RegisterWaitForSingleObject(mostrar, (s, t) => app.PedirJanela(), null, -1, false);
                    Application.Run(app);
                    espera.Unregister(null);
                }
            }
            return 0;
        }
    }

    /// <summary>Vive ao lado do relógio e liga a tela, a configuração e o distribuidor.</summary>
    sealed class Aplicativo : ApplicationContext
    {
        readonly Control ponte = new Control(); // leva chamadas de outras threads para a da tela
        readonly NotifyIcon icone;
        readonly System.Windows.Forms.Timer tentarDeNovo = new System.Windows.Forms.Timer { Interval = 15000 };
        readonly Distribuidor distribuidor;
        volatile ImpressoraVirtual[] emUso;
        TelaPrincipal tela;
        bool avisouPorta;

        public Config Config { get; }
        public List<Trabalho> Historico { get; } = new List<Trabalho>();
        public Icon Icone { get; }

        public Aplicativo(bool abrirJanela)
        {
            ponte.CreateControl();
            var _ = ponte.Handle;
            using (var s = typeof(Aplicativo).Assembly.GetManifestResourceStream("icone.ico")) Icone = new Icon(s);
            Config = LerConfig();
            Idioma.Usar(Config.Idioma);
            emUso = Config.Impressoras.ToArray();

            distribuidor = new Distribuidor(() => emUso, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ImpressoraMultipla"))
            {
                Mudou = t => ponte.BeginInvoke((Action)(() => MostrarTrabalho(t))),
                Escolher = i => (List<Destino>)ponte.Invoke((Func<List<Destino>>)(() => TelaEscolher.Perguntar(this, i)))
            };
            icone = new NotifyIcon { Icon = Icone, Visible = true };
            icone.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) AbrirJanela(); };
            icone.BalloonTipClicked += (s, e) => AbrirJanela();
            MontarMenu();
            tentarDeNovo.Tick += (s, e) => Escutar();
            Escutar();
            if (abrirJanela) AbrirJanela();
        }

        static Config LerConfig()
        {
            try { return Config.Carregar(); }
            catch (Exception e) when (e is System.Runtime.Serialization.SerializationException || e is FormatException)
            {
                // arquivo estragado: guarda uma cópia e recomeça, em vez de não abrir
                Registro.Anotar("Configuração ilegível: " + e.Message);
                File.Copy(Config.Arquivo, Config.Arquivo + ".estragado", true);
                File.Delete(Config.Arquivo);
                return Config.Carregar();
            }
        }

        void MontarMenu()
        {
            icone.Text = Idioma.T(Config.NomePadrao);
            icone.ContextMenuStrip?.Dispose();
            var menu = new ContextMenuStrip();
            menu.Items.Add(Idioma.T("Abrir"), null, (s, e) => AbrirJanela()).Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(Idioma.T("Sair"), null, (s, e) => Sair());
            icone.ContextMenuStrip = menu;
        }

        void Sair()
        {
            var r = MessageBox.Show(Idioma.T("Se sair, as impressões ficarão paradas na fila até o programa ser aberto de novo. Sair mesmo assim?"),
                Idioma.T(Config.NomePadrao), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
            icone.Visible = false;
            distribuidor.Dispose();
            ExitThread();
        }

        void Escutar()
        {
            var falhas = distribuidor.Atualizar();
            tentarDeNovo.Enabled = falhas.Count > 0;
            if (falhas.Count > 0 && !avisouPorta)
            {
                avisouPorta = true;
                icone.ShowBalloonTip(8000, Idioma.T(Config.NomePadrao),
                    Idioma.T("O programa já está aberto em outro usuário deste computador: {0}", string.Join(", ", falhas)), ToolTipIcon.Warning);
            }
            if (falhas.Count == 0) avisouPorta = false;
        }

        public void Salvar()
        {
            Config.Salvar();
            emUso = Config.Impressoras.ToArray();
            Escutar();
        }

        public void TrocarIdioma(string codigo)
        {
            Idioma.Usar(codigo);
            Config.Idioma = codigo;
            Salvar();
            MontarMenu();
            var antiga = tela;
            tela = null;
            AbrirJanela();
            antiga?.Dispose();
        }

        public void Repetir(Trabalho t) => distribuidor.Repetir(t);

        void MostrarTrabalho(Trabalho t)
        {
            if (!Historico.Contains(t)) Historico.Insert(0, t);
            if (Historico.Count > 50) Historico.RemoveAt(Historico.Count - 1);
            tela?.AtualizarHistorico();
            if (t.Falhou) icone.ShowBalloonTip(10000, t.Origem.Nome, t.Situacao, ToolTipIcon.Warning);
        }

        public void PedirJanela() => ponte.BeginInvoke((Action)AbrirJanela);

        void AbrirJanela()
        {
            if (tela == null || tela.IsDisposed) tela = new TelaPrincipal(this);
            tela.Show();
            if (tela.WindowState == FormWindowState.Minimized) tela.WindowState = FormWindowState.Normal;
            tela.Activate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tentarDeNovo.Dispose();
                icone.Dispose();
                distribuidor.Dispose();
                ponte.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
