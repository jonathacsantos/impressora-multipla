# Teste completo num Windows real (usado pelo GitHub Actions; rode como administrador numa máquina de testes).
# Instala, imprime na impressora virtual e confere se o documento saiu em duas impressoras de destino.
param([Parameter(Mandatory)][string]$Instalador)
$ErrorActionPreference = 'Stop'
$nome = [regex]::Unescape('Impressora M\u00faltipla')
$pasta = 'C:\teste-impressora'
New-Item -ItemType Directory -Force $pasta | Out-Null

function Esperar([scriptblock]$Condicao, [string]$Oque, [int]$Segundos = 60) {
    foreach ($n in 1..$Segundos) { if (& $Condicao) { Write-Host "ok     $Oque"; return }; Start-Sleep 1 }
    Get-Content "$env:ProgramData\ImpressoraMultipla\registro.txt" -Encoding UTF8 -ErrorAction SilentlyContinue | Write-Host
    Get-Printer | Format-Table Name, DriverName, PortName, PrinterStatus | Out-String | Write-Host
    throw "FALHOU $Oque"
}

$p = Start-Process $Instalador '/S' -Wait -PassThru
if ($p.ExitCode -ne 0) { Get-Content "$env:ProgramData\ImpressoraMultipla\registro.txt" -Encoding UTF8 | Write-Host; throw "Instalador retornou $($p.ExitCode)" }
Esperar { Get-Printer -Name $nome -ErrorAction SilentlyContinue } 'impressora virtual criada'

# Dois destinos que "imprimem" em arquivo
$saidas = 'A', 'B' | ForEach-Object {
    $arq = "$pasta\saida$_.pdf"
    Add-PrinterPort -Name $arq
    Add-Printer -Name "Destino $_" -DriverName 'Microsoft Print To PDF' -PortName $arq
    $arq
}
$cfg = "$env:ProgramData\ImpressoraMultipla\config.json"
$c = Get-Content $cfg -Raw -Encoding UTF8 | ConvertFrom-Json
$c.Impressoras[0].Destinos = @(@{ Impressora = 'Destino A'; Copias = 1 }, @{ Impressora = 'Destino B'; Copias = 1 })
[IO.File]::WriteAllText($cfg, ($c | ConvertTo-Json -Depth 6))

# Abre exatamente como o Windows abriria ao ligar
$inicio = (Get-ItemProperty 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Run').ImpressoraMultipla
if ($inicio -notmatch '^"(.+)" (--fundo)$') { throw "FALHOU inicio com o Windows: $inicio" }
Start-Process $Matches[1] $Matches[2]
$porta = $c.Impressoras[0].Porta
Esperar { Get-NetTCPConnection -State Listen -LocalPort $porta -ErrorAction SilentlyContinue } 'programa escutando'

Add-Type -AssemblyName System.Drawing
$doc = New-Object System.Drawing.Printing.PrintDocument
$doc.PrinterSettings.PrinterName = $nome
$doc.PrintController = New-Object System.Drawing.Printing.StandardPrintController
$doc.add_PrintPage({ param($s, $e) $e.Graphics.DrawString('Teste 123', (New-Object System.Drawing.Font 'Arial', 30), [System.Drawing.Brushes]::Black, 80, 80) })
$doc.Print()

foreach ($s in $saidas) {
    Esperar { (Test-Path $s) -and (Get-Item $s).Length -gt 1000 } "documento saiu em $s" 90
}

Start-Process "$env:ProgramFiles\ImpressoraMultipla\Desinstalar.exe" '/S' -Wait
Esperar { -not (Get-Printer -Name $nome -ErrorAction SilentlyContinue) } 'impressora virtual removida ao desinstalar'
Write-Host 'TUDO CERTO'
