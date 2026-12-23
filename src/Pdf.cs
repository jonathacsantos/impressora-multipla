using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.IO;
using System.Runtime.InteropServices;

namespace ImpressoraMultipla
{
    /// <summary>Leitura e desenho de PDF usando o PDFium. A biblioteca não aceita chamadas simultâneas, daí a trava.</summary>
    public sealed class Pdf : IDisposable
    {
        const string DLL = "pdfium";
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryW(string caminho);
        [DllImport(DLL)] static extern void FPDF_InitLibrary();
        [DllImport(DLL)] static extern IntPtr FPDF_LoadMemDocument(IntPtr dados, int tamanho, IntPtr senha);
        [DllImport(DLL)] static extern void FPDF_CloseDocument(IntPtr doc);
        [DllImport(DLL)] static extern int FPDF_GetPageCount(IntPtr doc);
        [DllImport(DLL)] static extern IntPtr FPDF_LoadPage(IntPtr doc, int indice);
        [DllImport(DLL)] static extern void FPDF_ClosePage(IntPtr pagina);
        [DllImport(DLL)] static extern double FPDF_GetPageWidth(IntPtr pagina);
        [DllImport(DLL)] static extern double FPDF_GetPageHeight(IntPtr pagina);
        [DllImport(DLL)] static extern IntPtr FPDFBitmap_CreateEx(int w, int h, int formato, IntPtr scan0, int passo);
        [DllImport(DLL)] static extern void FPDFBitmap_Destroy(IntPtr bmp);
        [DllImport(DLL)] static extern void FPDF_RenderPageBitmap(IntPtr bmp, IntPtr pagina, int x, int y, int w, int h, int giro, int flags);

        static readonly object trava = new object();
        static bool iniciado;

        GCHandle pino;
        IntPtr doc;
        public int Paginas { get; }

        public Pdf(byte[] dados)
        {
            lock (trava)
            {
                if (!iniciado)
                {
                    var dll = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, IntPtr.Size == 8 ? "x64" : "x86", "pdfium.dll");
                    if (LoadLibraryW(dll) == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
                    FPDF_InitLibrary();
                    iniciado = true;
                }
                pino = GCHandle.Alloc(dados, GCHandleType.Pinned);
                doc = FPDF_LoadMemDocument(pino.AddrOfPinnedObject(), dados.Length, IntPtr.Zero);
                if (doc == IntPtr.Zero)
                {
                    pino.Free();
                    throw new InvalidDataException(Idioma.T("O documento chegou incompleto ou danificado."));
                }
                Paginas = FPDF_GetPageCount(doc);
            }
        }

        /// <summary>Tamanho da página em centésimos de polegada, a unidade usada pela impressão do Windows.</summary>
        public SizeF Tamanho(int indice) => ComPagina(indice, p =>
            new SizeF((float)(FPDF_GetPageWidth(p) / 0.72), (float)(FPDF_GetPageHeight(p) / 0.72)));

        public Bitmap Desenhar(int indice, int largura, int altura) => ComPagina(indice, p =>
        {
            var bmp = new Bitmap(largura, altura, PixelFormat.Format24bppRgb);
            try
            {
                using (var g = Graphics.FromImage(bmp)) g.Clear(Color.White);
                var area = bmp.LockBits(new Rectangle(0, 0, largura, altura), ImageLockMode.ReadWrite, bmp.PixelFormat);
                try
                {
                    var alvo = FPDFBitmap_CreateEx(largura, altura, 2 /* BGR */, area.Scan0, area.Stride);
                    if (alvo == IntPtr.Zero) throw new OutOfMemoryException();
                    FPDF_RenderPageBitmap(alvo, p, 0, 0, largura, altura, 0, 0x01 | 0x800 /* anotações, impressão */);
                    FPDFBitmap_Destroy(alvo);
                }
                finally { bmp.UnlockBits(area); }
                return bmp;
            }
            catch { bmp.Dispose(); throw; }
        });

        T ComPagina<T>(int indice, Func<IntPtr, T> usar)
        {
            lock (trava)
            {
                var p = FPDF_LoadPage(doc, indice);
                if (p == IntPtr.Zero) throw new InvalidDataException(Idioma.T("Não foi possível ler a página {0}.", indice + 1));
                try { return usar(p); }
                finally { FPDF_ClosePage(p); }
            }
        }

        public void Dispose()
        {
            lock (trava)
            {
                if (doc == IntPtr.Zero) return;
                FPDF_CloseDocument(doc);
                doc = IntPtr.Zero;
                pino.Free();
            }
        }
    }

    public static class ImpressaoFolha
    {
        public static void Imprimir(string impressora, string titulo, byte[] dados, bool tamanhoOriginal)
        {
            using (var pdf = new Pdf(dados))
            using (var doc = new PrintDocument())
            {
                if (pdf.Paginas == 0) throw new InvalidDataException(Idioma.T("O documento não tem páginas."));
                doc.PrinterSettings.PrinterName = impressora;
                if (!doc.PrinterSettings.IsValid) throw new InvalidOperationException(Idioma.T("Impressora não encontrada no Windows."));
                doc.DocumentName = titulo;
                doc.PrintController = new StandardPrintController(); // sem janela "Imprimindo página..."
                doc.OriginAtMargins = false;

                var pagina = 0;
                doc.QueryPageSettings += (s, e) =>
                {
                    var t = pdf.Tamanho(pagina);
                    e.PageSettings.Landscape = t.Width > t.Height;
                    var papel = PapelIgual(doc.PrinterSettings, t);
                    if (papel != null) e.PageSettings.PaperSize = papel;
                };
                doc.PrintPage += (s, e) =>
                {
                    var g = e.Graphics;
                    var area = g.VisibleClipBounds;
                    var onde = Posicionar(pdf.Tamanho(pagina), e.PageBounds.Size, area.Size,
                        e.PageSettings.HardMarginX, e.PageSettings.HardMarginY, tamanhoOriginal);
                    var dpi = Resolucao(g.DpiX);
                    using (var bmp = pdf.Desenhar(pagina,
                        Math.Max(1, (int)Math.Round(onde.Width / 100 * dpi)), Math.Max(1, (int)Math.Round(onde.Height / 100 * dpi))))
                        g.DrawImage(bmp, onde);
                    e.HasMorePages = ++pagina < pdf.Paginas;
                };
                doc.Print();
            }
        }

        /// <summary>Resolução da impressora, reduzida pela metade enquanto passar de 400 (600 vira 300) para não pesar.</summary>
        public static float Resolucao(float dpi)
        {
            if (dpi < 100) return 200;
            while (dpi > 400) dpi /= 2;
            return dpi;
        }

        /// <summary>
        /// Onde desenhar a página, a partir do canto imprimível. No modo normal encolhe só o necessário para nada
        /// ficar fora da margem física da impressora e nunca amplia.
        /// </summary>
        public static RectangleF Posicionar(SizeF pagina, SizeF papel, SizeF imprimivel, float margemX, float margemY, bool original)
        {
            if (original) return new RectangleF(-margemX, -margemY, pagina.Width, pagina.Height);
            var escala = Math.Min(1f, Math.Min(imprimivel.Width / pagina.Width, imprimivel.Height / pagina.Height));
            float w = pagina.Width * escala, h = pagina.Height * escala;
            var x = Limitar((papel.Width - w) / 2 - margemX, imprimivel.Width - w);
            // página bem mais curta que o papel começa no topo, como num cupom ou meia folha
            var y = h < papel.Height * 0.9f ? 0 : Limitar((papel.Height - h) / 2 - margemY, imprimivel.Height - h);
            return new RectangleF(x, y, w, h);
        }

        static float Limitar(float v, float max) => Math.Max(0, Math.Min(v, Math.Max(0, max)));

        static PaperSize PapelIgual(PrinterSettings impressora, SizeF t)
        {
            float menor = Math.Min(t.Width, t.Height), maior = Math.Max(t.Width, t.Height);
            PaperSize melhor = null;
            var menorErro = 12f; // até 3 mm de diferença
            foreach (PaperSize p in impressora.PaperSizes)
            {
                var erro = Math.Max(Math.Abs(p.Width - menor), Math.Abs(p.Height - maior));
                if (erro < menorErro) { menorErro = erro; melhor = p; }
            }
            return melhor;
        }
    }
}
