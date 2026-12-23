# Impressora Múltipla

**Imprima uma vez, saia em várias impressoras ao mesmo tempo.** Programa gratuito e de código aberto para Windows 10 e 11.

[English](#english) · [Español](#español)

![Tela do programa](docs/tela.png)

## Como usar

1. Baixe o instalador na página **Releases** e abra. O Windows pode avisar "editor desconhecido", porque o programa não tem assinatura digital paga: clique em **Mais informações → Executar assim mesmo**.
2. Na tela do programa, ligue as impressoras que devem receber cada impressão e escolha quantas cópias em cada uma.
3. Clique em **Imprimir teste**.
4. Em qualquer programa, imprima escolhendo **Impressora Múltipla**.

O programa já fica funcionando depois de instalar e inicia sozinho com o Windows, ao lado do relógio. O visual acompanha o tema claro ou escuro do Windows; para fixar um deles ou trocar o idioma, use o menu **•••**.

## Folha ou Cupom/Etiqueta?

| | Folha | Cupom ou etiqueta |
|---|---|---|
| Para | pedidos, notas, PDF, fotos | impressoras térmicas |
| Destinos | qualquer marca e modelo, misturados | iguais ou compatíveis entre si |
| Como funciona | a página é redesenhada para cada impressora | os dados originais são repassados sem alteração |

Clique em **+ Nova** para criar quantas impressoras virtuais quiser. Por exemplo, uma "Pedidos" que sai no balcão e no estoque, e outra "Etiquetas" que sai nas duas térmicas.

## Bom saber

- Instale no computador **de onde** sai a impressão. As impressoras reais já precisam funcionar nele.
- Se uma impressora falhar, as outras imprimem normalmente. O programa avisa, e **Repetir** envia só para a que faltou.
- Com **Perguntar para onde enviar a cada impressão**, você escolhe os destinos na hora.
- Se o programa estiver fechado, as impressões esperam na fila do Windows.
- Nada sai do computador, exceto para as suas impressoras. O programa não usa internet.
- No tipo Folha, a página é enviada como imagem de até 400 dpi, e frente e verso segue o padrão de cada impressora.
- Funciona com um usuário do Windows por vez em cada computador.

## Para técnicos

Instalação silenciosa: `ImpressoraMultipla-Instalador-1.1.0.exe /S /IDIOMA=pt-BR` (ou `en`, `es`, `fr`, `de`).
A configuração fica em `C:\ProgramData\ImpressoraMultipla\config.json`, e o registro de erros em `registro.txt`, na mesma pasta.

Cada impressora virtual usa um driver que já existe no Windows (o *Microsoft Print To PDF*, ou o da própria térmica) ligado a uma porta TCP aberta só em `127.0.0.1`. O programa recebe cada trabalho nessa porta e o repete nos destinos. Nenhum driver novo é instalado.

## Problemas?

No menu **•••**, clique em **Copiar diagnóstico** e cole numa *issue*. Confira antes: o texto contém os nomes das suas impressoras.

## Contribuir

- **Traduzir:** copie `src/idiomas/en.json`, traduza o lado direito e acrescente o idioma em `src/Idioma.cs`. `python3 testes/verificar_idiomas.py` confere se falta algo.
- **Compilar:** `scripts/construir.sh`, com .NET SDK 8 e NSIS.
- **Lançar versão:** mude `<Version>` em `src/ImpressoraMultipla.csproj` e envie uma tag com o mesmo número, como `v1.1.0`. O GitHub compila, testa num Windows real e publica o instalador.

## Licença

[MIT](LICENSE). Inclui o [PDFium](https://pdfium.googlesource.com/pdfium/), com as licenças em `terceiros/pdfium`.

---

## English

**Print once, get it on several printers at the same time.** Free and open source, for Windows 10 and 11. Download the installer from **Releases**, pick your language, select your real printers, and print to **Multi Printer** from any program. Use the *Page* type for regular documents on printers of any brand, and *Receipt/Label* for thermal printers of the same model, which get the original data unchanged. Nothing is sent over the internet.

## Español

**Imprima una vez en varias impresoras al mismo tiempo.** Gratuito y de código abierto, para Windows 10 y 11. Descargue el instalador en **Releases**, elija el idioma, marque sus impresoras reales e imprima en **Impresora Múltiple** desde cualquier programa. Use el tipo *Hoja* para documentos comunes en cualquier marca, y *Ticket/Etiqueta* para impresoras térmicas del mismo modelo. Nada se envía por internet.
