using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace ImpressoraMultipla
{
    public class ImpressoraWindows
    {
        public string Nome, Driver, Porta;
        public bool Desligada;
        public bool EhVirtual => Porta != null && Porta.StartsWith(Spooler.PrefixoPorta, StringComparison.OrdinalIgnoreCase);

        /// <summary>Fax, OneNote, "Salvar como PDF": não são papel e abririam janelas; ficam fora da lista.</summary>
        public bool EhDoSistema => Porta != null && new[] { "PORTPROMPT:", "SHRFAX:", "nul:", "Microsoft.Office.OneNote" }
            .Any(p => Porta.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Conversa com o serviço de impressão do Windows.</summary>
    public static class Spooler
    {
        public const string PrefixoPorta = "ImpMultipla_";

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DOC_INFO_1 { public string Nome, Saida, Tipo; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PRINTER_INFO_2
        {
            public string pServerName, pPrinterName, pShareName, pPortName, pDriverName, pComment, pLocation;
            public IntPtr pDevMode;
            public string pSepFile, pPrintProcessor, pDatatype, pParameters;
            public IntPtr pSecurityDescriptor;
            public uint Attributes, Priority, DefaultPriority, StartTime, UntilTime, Status, cJobs, AveragePPM;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PRINTER_DEFAULTS { public IntPtr pDatatype, pDevMode; public uint DesiredAccess; }

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool OpenPrinterW(string nome, out IntPtr h, IntPtr padrao);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "OpenPrinterW")]
        static extern bool OpenPrinterAcesso(string nome, out IntPtr h, ref PRINTER_DEFAULTS padrao);
        [DllImport("winspool.drv", SetLastError = true)] static extern bool ClosePrinter(IntPtr h);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int StartDocPrinterW(IntPtr h, int nivel, ref DOC_INFO_1 doc);
        [DllImport("winspool.drv", SetLastError = true)] static extern bool EndDocPrinter(IntPtr h);
        [DllImport("winspool.drv", SetLastError = true)] static extern bool AbortPrinter(IntPtr h);
        [DllImport("winspool.drv", SetLastError = true)] static extern bool StartPagePrinter(IntPtr h);
        [DllImport("winspool.drv", SetLastError = true)] static extern bool EndPagePrinter(IntPtr h);
        [DllImport("winspool.drv", SetLastError = true)]
        static extern bool WritePrinter(IntPtr h, IntPtr dados, int tamanho, out int gravados);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool EnumPrintersW(uint flags, string nome, uint nivel, IntPtr buf, int tam, out int preciso, out int qtd);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetPrinterW(IntPtr h, uint nivel, IntPtr buf, int tam, out int preciso);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetPrinterW(IntPtr h, uint nivel, IntPtr buf, uint comando);

        public static List<ImpressoraWindows> Listar()
        {
            const uint LOCAIS_E_CONEXOES = 2 | 4;
            for (var tentativa = 0; ; tentativa++)
            {
                EnumPrintersW(LOCAIS_E_CONEXOES, null, 2, IntPtr.Zero, 0, out var preciso, out _);
                if (preciso == 0) return new List<ImpressoraWindows>();
                var buf = Marshal.AllocHGlobal(preciso);
                try
                {
                    if (!EnumPrintersW(LOCAIS_E_CONEXOES, null, 2, buf, preciso, out _, out var qtd))
                    {
                        if (tentativa < 3) continue; // a lista mudou entre as duas chamadas
                        throw new Win32Exception();
                    }
                    var tam = Marshal.SizeOf(typeof(PRINTER_INFO_2));
                    return Enumerable.Range(0, qtd)
                        .Select(i => (PRINTER_INFO_2)Marshal.PtrToStructure(buf + i * tam, typeof(PRINTER_INFO_2)))
                        .Select(p => new ImpressoraWindows
                        {
                            Nome = p.pPrinterName, Driver = p.pDriverName, Porta = p.pPortName,
                            Desligada = (p.Attributes & 0x400) != 0 || (p.Status & 0x80) != 0
                        })
                        .OrderBy(p => p.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }

        /// <summary>Envia os bytes sem alteração nenhuma (cupom, etiqueta).</summary>
        public static void EnviarDireto(string impressora, string titulo, byte[] dados)
        {
            Exigir(OpenPrinterW(impressora, out var h, IntPtr.Zero));
            try
            {
                var doc = new DOC_INFO_1 { Nome = titulo, Tipo = "RAW" };
                Exigir(StartDocPrinterW(h, 1, ref doc) != 0);
                var pino = GCHandle.Alloc(dados, GCHandleType.Pinned);
                try
                {
                    Exigir(StartPagePrinter(h));
                    for (var pos = 0; pos < dados.Length;)
                    {
                        var parte = Math.Min(65536, dados.Length - pos);
                        Exigir(WritePrinter(h, pino.AddrOfPinnedObject() + pos, parte, out var gravados));
                        if (gravados <= 0) throw new IOException(Idioma.T("A impressora parou de receber os dados."));
                        pos += gravados;
                    }
                    Exigir(EndPagePrinter(h));
                    Exigir(EndDocPrinter(h));
                }
                catch
                {
                    AbortPrinter(h); // não deixa meia etiqueta na fila
                    throw;
                }
                finally { pino.Free(); }
            }
            finally { ClosePrinter(h); }
        }

        /// <summary>Copia tamanho de papel, densidade etc. da impressora real para a virtual de mesmo driver.</summary>
        public static void CopiarPreferencias(string origem, string destino)
        {
            const uint NIVEL_PADRAO_GLOBAL = 8;
            Exigir(OpenPrinterW(origem, out var de, IntPtr.Zero));
            var buf = IntPtr.Zero;
            try
            {
                GetPrinterW(de, NIVEL_PADRAO_GLOBAL, IntPtr.Zero, 0, out var preciso);
                if (preciso == 0) throw new Win32Exception();
                buf = Marshal.AllocHGlobal(preciso);
                Exigir(GetPrinterW(de, NIVEL_PADRAO_GLOBAL, buf, preciso, out _));
                var devmode = Marshal.ReadIntPtr(buf);
                if (devmode == IntPtr.Zero) return;

                // dmDeviceName: 32 caracteres no começo da estrutura
                var nome = (destino.Length > 31 ? destino.Substring(0, 31) : destino).PadRight(32, '\0').ToCharArray();
                Marshal.Copy(nome, 0, devmode, 32);

                var acesso = new PRINTER_DEFAULTS { DesiredAccess = 0x000F000C }; // PRINTER_ALL_ACCESS
                Exigir(OpenPrinterAcesso(destino, out var para, ref acesso));
                try { Exigir(SetPrinterW(para, NIVEL_PADRAO_GLOBAL, buf, 0)); }
                finally { ClosePrinter(para); }
            }
            finally
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                ClosePrinter(de);
            }
        }

        static void Exigir(bool ok) { if (!ok) throw new Win32Exception(); }
    }
}
