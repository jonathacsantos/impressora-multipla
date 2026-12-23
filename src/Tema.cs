using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ImpressoraMultipla
{
    /// <summary>Tema claro, escuro ou o mesmo do Windows. Troca as cores de Visual e ajusta as partes desenhadas pelo Windows.</summary>
    static class Tema
    {
        public const string Automatico = "auto", Claro = "claro", Escuro = "escuro";
        public static bool EhEscuro { get; private set; }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int atributo, ref int valor, int tamanho);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string tema, string ids);

        static bool WindowsEscuro()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k?.GetValue("AppsUseLightTheme") is int claro && claro == 0;
        }

        /// <summary>Retorna verdadeiro se as cores mudaram e as janelas abertas precisam ser refeitas.</summary>
        public static bool Aplicar(string modo)
        {
            var antes = EhEscuro;
            EhEscuro = modo == Escuro || (modo != Claro && WindowsEscuro());
            Visual.DefinirCores(EhEscuro);
            ToolStripManager.Renderer = EhEscuro ? new DesenhoMenu() : new ToolStripProfessionalRenderer();
            return antes != EhEscuro;
        }

        /// <summary>Barra de título escura. Windows antigos que não conhecem o atributo apenas o ignoram.</summary>
        public static void Janela(Form f)
        {
            f.HandleCreated += (s, e) =>
            {
                var valor = EhEscuro ? 1 : 0;
                if (DwmSetWindowAttribute(f.Handle, 20, ref valor, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref valor, 4);
            };
        }

        /// <summary>Barras de rolagem e listas nativas.</summary>
        public static void Nativo(Control c, string tema = "DarkMode_Explorer")
        {
            c.HandleCreated += (s, e) => { if (EhEscuro) SetWindowTheme(c.Handle, tema, null); };
        }

        public static ContextMenuStrip Menu()
        {
            var m = new ContextMenuStrip { Font = Visual.Normal };
            m.Opening += (s, e) => Pintar(m.Items);
            return m;
        }

        static void Pintar(ToolStripItemCollection itens)
        {
            foreach (ToolStripItem i in itens)
            {
                i.ForeColor = Visual.Texto;
                if (!(i is ToolStripSeparator)) i.Padding = new Padding(0, Visual.E(3), 0, Visual.E(3));
                if (i is ToolStripDropDownItem d) Pintar(d.DropDownItems);
            }
        }

        sealed class DesenhoMenu : ToolStripProfessionalRenderer
        {
            public DesenhoMenu() : base(new CoresMenu()) { RoundedEdges = false; }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Visual.Texto; base.OnRenderArrow(e); }
        }

        sealed class CoresMenu : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Visual.Superficie;
            public override Color ImageMarginGradientBegin => Visual.Superficie;
            public override Color ImageMarginGradientMiddle => Visual.Superficie;
            public override Color ImageMarginGradientEnd => Visual.Superficie;
            public override Color MenuBorder => Visual.Linha;
            public override Color MenuItemBorder => Visual.Linha;
            public override Color MenuItemSelected => Visual.Realce;
            public override Color MenuItemSelectedGradientBegin => Visual.Realce;
            public override Color MenuItemSelectedGradientEnd => Visual.Realce;
            public override Color SeparatorDark => Visual.Linha;
            public override Color SeparatorLight => Visual.Superficie;
            public override Color CheckBackground => Visual.Azul;
            public override Color CheckSelectedBackground => Visual.Azul;
        }
    }
}
