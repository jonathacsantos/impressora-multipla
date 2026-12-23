using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ImpressoraMultipla
{
    /// <summary>
    /// Criar e remover impressoras no Windows exige administrador. O programa roda sem esse poder e, só nessas horas,
    /// chama a si mesmo com elevação (a janela "Deseja permitir...?" do Windows).
    /// </summary>
    public static class Admin
    {
        const string DriverPdf = "Microsoft Print To PDF";

        const string ScriptCriar = @"
$porta = $env:IM_PORTA_NOME
if (-not (Get-PrinterPort -Name $porta -ErrorAction SilentlyContinue)) {
    Add-PrinterPort -Name $porta -PrinterHostAddress '127.0.0.1' -PortNumber ([int]$env:IM_PORTA)
}
$driver = $env:IM_DRIVER
if (-not (Get-PrinterDriver -Name $driver -ErrorAction SilentlyContinue)) {
    try { Add-PrinterDriver -Name $driver }
    catch {
        if ($env:IM_TIPO -ne 'Folha') { throw }
        Enable-WindowsOptionalFeature -Online -FeatureName 'Printing-PrintToPDFServices-Features' -NoRestart | Out-Null
        if (-not (Get-PrinterDriver -Name $driver -ErrorAction SilentlyContinue)) { Add-PrinterDriver -Name $driver }
    }
}
$existente = Get-Printer -Name $env:IM_NOME -ErrorAction SilentlyContinue
if ($existente) {
    if ($existente.PortName -notlike 'ImpMultipla_*') { throw $env:IM_MSG_EXISTE }
    Set-Printer -Name $env:IM_NOME -DriverName $driver -PortName $porta
} else {
    Add-Printer -Name $env:IM_NOME -DriverName $driver -PortName $porta
}
if ($env:IM_TIPO -eq 'Folha' -and $env:IM_A4 -eq '1') {
    Set-PrintConfiguration -PrinterName $env:IM_NOME -PaperSize A4 -ErrorAction SilentlyContinue
}";

        // Só mexe em portas criadas por este programa.
        const string ScriptRemover = @"
$filtro = if ($env:IM_PORTA_NOME) { $env:IM_PORTA_NOME } else { 'ImpMultipla_*' }
if ($filtro -notlike 'ImpMultipla_*') { throw 'Porta invalida' }
$impressoras = @(Get-Printer | Where-Object { $_.PortName -like $filtro })
foreach ($i in $impressoras) {
    Get-PrintJob -PrinterObject $i -ErrorAction SilentlyContinue | Remove-PrintJob -ErrorAction SilentlyContinue
    Remove-Printer -InputObject $i
}
foreach ($p in @(Get-PrinterPort | Where-Object { $_.Name -like $filtro })) {
    # o Windows demora um pouco para soltar a porta; se não soltar, ela fica sem uso e não atrapalha
    foreach ($n in 1..5) {
        try { Remove-PrinterPort -Name $p.Name -ErrorAction Stop; break } catch { Start-Sleep -Milliseconds 700 }
    }
}";

        // ---------- lado comum (sem administrador) ----------

        public static Task<bool> Criar(ImpressoraVirtual i) => Elevar("criar", i.Tipo.ToString(), i.Porta.ToString(), i.Nome, i.Modelo ?? "");
        public static Task<bool> Remover(ImpressoraVirtual i) => Elevar("remover", i.Porta.ToString());

        static Task<bool> Elevar(params string[] args) => Task.Run(() =>
        {
            // Base64 evita qualquer problema com aspas e acentos em nomes de impressora
            var linha = "--admin " + Idioma.Atual + " " +
                string.Join(" ", args.Select(a => "b" + Convert.ToBase64String(Encoding.UTF8.GetBytes(a))));
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, linha) { UseShellExecute = true, Verb = "runas" }))
                {
                    p.WaitForExit();
                    return p.ExitCode == 0;
                }
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return false; } // usuário respondeu "Não"
        });

        // ---------- lado administrador ----------

        public static int Executar(string[] args)
        {
            Idioma.Usar(args[0]);
            var a = args.Skip(1).Select(x => Encoding.UTF8.GetString(Convert.FromBase64String(x.Substring(1)))).ToArray();
            return Tentar(false, () =>
            {
                if (a[0] == "criar") CriarFila((Tipo)Enum.Parse(typeof(Tipo), a[1]), int.Parse(a[2]), a[3], a[4]);
                else if (a[0] == "remover") PowerShell(ScriptRemover, "IM_PORTA_NOME", Spooler.PrefixoPorta + int.Parse(a[1]));
                else throw new ArgumentException(a[0]);
            });
        }

        /// <summary>Chamado pelo instalador. Numa atualização, mantém a configuração e refaz só as filas que sumiram.</summary>
        public static int Instalar(string idioma, bool silencioso)
        {
            Idioma.Usar(idioma);
            return Tentar(silencioso, () =>
            {
                var nova = !File.Exists(Config.Arquivo);
                var config = Config.Carregar();
                if (nova)
                {
                    config.Impressoras[0].Porta = config.ProximaPorta();
                    var i = config.Impressoras[0];
                    CriarFila(i.Tipo, i.Porta, i.Nome, null);
                    config.Salvar();
                    return;
                }
                var existentes = Spooler.Listar();
                foreach (var i in config.Impressoras.Where(i => existentes.All(e => e.Porta != Spooler.PrefixoPorta + i.Porta)))
                    CriarFila(i.Tipo, i.Porta, i.Nome, i.Modelo);
            });
        }

        public static int Desinstalar() => Tentar(true, () => PowerShell(ScriptRemover, "IM_PORTA_NOME", ""));

        static void CriarFila(Tipo tipo, int porta, string nome, string modelo)
        {
            var driver = DriverPdf;
            if (tipo == Tipo.Direto)
                driver = Spooler.Listar().FirstOrDefault(p => p.Nome == modelo)?.Driver
                    ?? throw new InvalidOperationException(Idioma.T("Impressora não encontrada no Windows."));
            PowerShell(ScriptCriar,
                "IM_PORTA_NOME", Spooler.PrefixoPorta + porta, "IM_PORTA", porta.ToString(), "IM_NOME", nome,
                "IM_DRIVER", driver, "IM_TIPO", tipo.ToString(), "IM_A4", System.Globalization.RegionInfo.CurrentRegion.IsMetric ? "1" : "0",
                "IM_MSG_EXISTE", Idioma.T("Já existe uma impressora com esse nome."));
            if (tipo != Tipo.Direto) return;
            try { Spooler.CopiarPreferencias(modelo, nome); }
            catch (Win32Exception e) { Registro.Anotar("Preferências de " + modelo + " não copiadas: " + e.Message); }
        }

        static int Tentar(bool silencioso, Action acao)
        {
            try { acao(); return 0; }
            catch (Exception e)
            {
                Registro.Anotar("Administração: " + e);
                if (!silencioso)
                    MessageBox.Show(Idioma.T("Não foi possível concluir: {0}", e.Message), Idioma.T(Config.NomePadrao),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
        }

        static void PowerShell(string script, params string[] variaveis)
        {
            var completo = "$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'; " +
                "[Console]::OutputEncoding=[Text.Encoding]::UTF8; try {" + script +
                "\n} catch { [Console]::Out.WriteLine('ERRO:' + $_.Exception.Message); exit 1 }";
            var exe = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            var inicio = new ProcessStartInfo(exe, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                Convert.ToBase64String(Encoding.Unicode.GetBytes(completo)))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8
            };
            for (var n = 0; n < variaveis.Length; n += 2) inicio.EnvironmentVariables[variaveis[n]] = variaveis[n + 1];
            using (var p = Process.Start(inicio))
            {
                var saida = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode == 0) return;
                var pos = saida.IndexOf("ERRO:", StringComparison.Ordinal);
                throw new InvalidOperationException(pos >= 0 ? saida.Substring(pos + 5).Trim() : "PowerShell " + p.ExitCode);
            }
        }
    }
}
