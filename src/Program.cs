using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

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

    static class Inicio
    {
        /// <summary>O instalador registra o programa para abrir com o Windows, para todos os usuários do computador.</summary>
        public static bool ComWindows()
        {
            using (var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default))
            using (var k = raiz.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                return k?.GetValue("ImpressoraMultipla") != null;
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

        /// <summary>Alguma impressora virtual ainda não tem para onde mandar.</summary>
        public bool FaltaEscolher => Config.Impressoras.Any(i => i.Destinos.Count == 0 && !i.Perguntar);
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
            Tema.Aplicar(Config.Tema);
            SystemEvents.UserPreferenceChanged += WindowsMudou;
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
            else if (FaltaEscolher)
                icone.ShowBalloonTip(10000, Idioma.T(Config.NomePadrao), Idioma.T("Falta escolher em quais impressoras imprimir. Clique aqui."), ToolTipIcon.Info);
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
            var menu = Tema.Menu();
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
            Refazer();
        }

        public void TrocarTema(string modo)
        {
            Config.Tema = modo;
            Salvar();
            if (Tema.Aplicar(modo)) Refazer();
        }

        /// <summary>O Windows trocou entre claro e escuro com o programa aberto. O aviso pode vir de outra thread.</summary>
        void WindowsMudou(object s, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General)
                ponte.BeginInvoke((Action)(() => { if (Tema.Aplicar(Config.Tema)) Refazer(); }));
        }

        /// <summary>Recria menu e janela com o idioma e as cores atuais, no mesmo lugar e só se a janela estava aberta.</summary>
        void Refazer()
        {
            MontarMenu();
            var antiga = tela;
            tela = null;
            if (antiga == null) return;
            if (antiga.Visible)
            {
                tela = new TelaPrincipal(this) { StartPosition = FormStartPosition.Manual, Bounds = antiga.Bounds };
                tela.Show();
            }
            antiga.Dispose();
        }

        public void Repetir(Trabalho t) => distribuidor.Repetir(t);

        void MostrarTrabalho(Trabalho t)
        {
            if (!Historico.Contains(t)) Historico.Insert(0, t);
            if (Historico.Count > 50) Historico.RemoveAt(Historico.Count - 1);
            tela?.AtualizarHistorico();
            if (t.Falhou) icone.ShowBalloonTip(10000, t.Origem.Nome, t.Situacao, ToolTipIcon.Warning);
        }

        bool avisouQueContinua;
        /// <summary>Na primeira vez que a janela é fechada, explica onde o programa ficou.</summary>
        public void AvisarQueContinua()
        {
            if (avisouQueContinua) return;
            avisouQueContinua = true;
            icone.ShowBalloonTip(5000, Idioma.T(Config.NomePadrao), Idioma.T("Continuo funcionando aqui, ao lado do relógio."), ToolTipIcon.Info);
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
                SystemEvents.UserPreferenceChanged -= WindowsMudou;
                tentarDeNovo.Dispose();
                icone.Dispose();
                distribuidor.Dispose();
                ponte.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
