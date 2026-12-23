; Instalador da Impressora Múltipla (NSIS 3).  makensis -DVERSAO=1.0.0 -DBIN=<pasta compilada> -DSAIDA=<arquivo.exe> instalador.nsi
; Silencioso: ImpressoraMultipla-Instalador.exe /S [/IDIOMA=pt-BR|en|es|fr|de]
Unicode true
!include MUI2.nsh
!include x64.nsh
!include FileFunc.nsh
!include WinVer.nsh

!define CHAVE "Software\Microsoft\Windows\CurrentVersion\Uninstall\ImpressoraMultipla"
!define EXE "ImpressoraMultipla.exe"

Name "$(NOME)"
OutFile "${SAIDA}"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
ManifestDPIAware true
VIProductVersion "${VERSAO}.0"
VIAddVersionKey /LANG=0 "ProductName" "Impressora Múltipla"
VIAddVersionKey /LANG=0 "FileDescription" "Instalador da Impressora Múltipla"
VIAddVersionKey /LANG=0 "FileVersion" "${VERSAO}"
VIAddVersionKey /LANG=0 "LegalCopyright" "Licença MIT"

!define MUI_ICON "..\src\icone.ico"
!define MUI_UNICON "..\src\icone.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "faixa.bmp"
!define MUI_ABORTWARNING
!define MUI_LANGDLL_ALLLANGUAGES
!define MUI_LANGDLL_REGISTRY_ROOT HKLM
!define MUI_LANGDLL_REGISTRY_KEY "Software\ImpressoraMultipla"
!define MUI_LANGDLL_REGISTRY_VALUENAME "Idioma"
!define MUI_WELCOMEPAGE_TEXT "$(BEMVINDO)"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_FUNCTION Abrir
!define MUI_FINISHPAGE_RUN_TEXT "$(ABRIR)"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "PortugueseBR"
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Spanish"
!insertmacro MUI_LANGUAGE "French"
!insertmacro MUI_LANGUAGE "German"
!insertmacro MUI_RESERVEFILE_LANGDLL

!macro TEXTOS lang codigo nome bemvindo abrir antigo falhou
  LangString CODIGO ${lang} "${codigo}"
  LangString NOME ${lang} "${nome}"
  LangString BEMVINDO ${lang} "${bemvindo}"
  LangString ABRIR ${lang} "${abrir}"
  LangString ANTIGO ${lang} "${antigo}"
  LangString FALHOU ${lang} "${falhou}"
!macroend
!insertmacro TEXTOS ${LANG_PORTUGUESEBR} "pt-BR" "Impressora Múltipla" \
  "Imprima uma vez e saia em várias impressoras ao mesmo tempo.$\r$\n$\r$\nO instalador cria uma impressora nova no Windows. Depois é só marcar em quais impressoras reais ela deve imprimir." \
  "Escolher minhas impressoras agora" "É preciso ter o Windows 10 ou mais novo." \
  "O programa foi instalado, mas a impressora não pôde ser criada. Abra o programa e clique em + Nova."
!insertmacro TEXTOS ${LANG_ENGLISH} "en" "Multi Printer" \
  "Print once and get it on several printers at the same time.$\r$\n$\r$\nThis installer adds a new printer to Windows. Then just select which real printers it should print to." \
  "Choose my printers now" "Windows 10 or newer is required." \
  "The program was installed, but the printer could not be created. Open the program and click + New."
!insertmacro TEXTOS ${LANG_SPANISH} "es" "Impresora Múltiple" \
  "Imprima una vez en varias impresoras al mismo tiempo.$\r$\n$\r$\nEl instalador crea una impresora nueva en Windows. Después solo marque en qué impresoras reales debe imprimir." \
  "Elegir mis impresoras ahora" "Se necesita Windows 10 o posterior." \
  "El programa se instaló, pero no se pudo crear la impresora. Abra el programa y haga clic en + Nueva."
!insertmacro TEXTOS ${LANG_FRENCH} "fr" "Imprimante Multiple" \
  "Imprimez une fois sur plusieurs imprimantes en même temps.$\r$\n$\r$\nCe programme ajoute une nouvelle imprimante à Windows. Il suffit ensuite de cocher les vraies imprimantes à utiliser." \
  "Choisir mes imprimantes maintenant" "Windows 10 ou plus récent est requis." \
  "Le programme est installé, mais l'imprimante n'a pas pu être créée. Ouvrez le programme et cliquez sur + Nouvelle."
!insertmacro TEXTOS ${LANG_GERMAN} "de" "Mehrfachdrucker" \
  "Einmal drucken, auf mehreren Druckern gleichzeitig ausgeben.$\r$\n$\r$\nDas Setup fügt Windows einen neuen Drucker hinzu. Danach wählen Sie nur noch die echten Drucker aus." \
  "Jetzt meine Drucker auswählen" "Windows 10 oder neuer ist erforderlich." \
  "Das Programm wurde installiert, aber der Drucker konnte nicht erstellt werden. Öffnen Sie das Programm und klicken Sie auf + Neu."

Function .onInit
  ${If} ${RunningX64}
    SetRegView 64
    StrCpy $INSTDIR "$PROGRAMFILES64\ImpressoraMultipla"
  ${Else}
    StrCpy $INSTDIR "$PROGRAMFILES32\ImpressoraMultipla"
  ${EndIf}
  ${If} ${Silent}
    StrCpy $LANGUAGE ${LANG_PORTUGUESEBR}
    ${GetParameters} $0
    ClearErrors
    ${GetOptions} $0 "/IDIOMA=" $1
    ${IfNot} ${Errors}
      ${Select} $1
        ${Case} "en"
          StrCpy $LANGUAGE ${LANG_ENGLISH}
        ${Case} "es"
          StrCpy $LANGUAGE ${LANG_SPANISH}
        ${Case} "fr"
          StrCpy $LANGUAGE ${LANG_FRENCH}
        ${Case} "de"
          StrCpy $LANGUAGE ${LANG_GERMAN}
      ${EndSelect}
    ${EndIf}
  ${Else}
    !insertmacro MUI_LANGDLL_DISPLAY
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "$(ANTIGO)" /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

!macro FECHAR
  ; o arquivo não pode ser trocado enquanto o programa está aberto
  nsExec::Exec 'taskkill /F /IM ${EXE}'
  Pop $0
  Sleep 500
!macroend

Section
  !insertmacro FECHAR
  SetOutPath "$INSTDIR"
  File "${BIN}\${EXE}"
  File "${BIN}\${EXE}.config"
  File "..\LICENSE"
  SetOutPath "$INSTDIR\x64"
  File "${BIN}\x64\pdfium.dll"
  SetOutPath "$INSTDIR\x86"
  File "${BIN}\x86\pdfium.dll"
  SetOutPath "$INSTDIR\licencas"
  File /r "..\terceiros\pdfium\LICENSE"
  File /r "..\terceiros\pdfium\licenses"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"

  ExecWait '"$INSTDIR\${EXE}" --instalar $(CODIGO) --silencioso' $0
  ${If} $0 <> 0
    MessageBox MB_ICONEXCLAMATION "$(FALHOU)" /SD IDOK
  ${EndIf}

  ; qualquer usuário do computador pode mudar os destinos (S-1-5-32-545 = Usuários)
  SetShellVarContext all
  CreateDirectory "$APPDATA\ImpressoraMultipla"
  nsExec::Exec 'icacls "$APPDATA\ImpressoraMultipla" /grant *S-1-5-32-545:(OI)(CI)M /T /C'
  Pop $1

  CreateShortcut "$SMPROGRAMS\$(NOME).lnk" "$INSTDIR\${EXE}"
  WriteRegStr HKLM "Software\ImpressoraMultipla" "Idioma" $LANGUAGE
  WriteRegStr HKLM "Software\ImpressoraMultipla" "Atalho" "$SMPROGRAMS\$(NOME).lnk"
  ; inicia com o Windows, para todos os usuários do computador
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "ImpressoraMultipla" '"$INSTDIR\${EXE}" --fundo'
  WriteRegStr HKLM "${CHAVE}" "DisplayName" "$(NOME)"
  WriteRegStr HKLM "${CHAVE}" "DisplayVersion" "${VERSAO}"
  WriteRegStr HKLM "${CHAVE}" "DisplayIcon" "$INSTDIR\${EXE}"
  WriteRegStr HKLM "${CHAVE}" "Publisher" "Projeto Impressora Múltipla"
  WriteRegStr HKLM "${CHAVE}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegStr HKLM "${CHAVE}" "QuietUninstallString" '"$INSTDIR\Desinstalar.exe" /S'
  WriteRegDWORD HKLM "${CHAVE}" "NoModify" 1
  WriteRegDWORD HKLM "${CHAVE}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $1 $2 $3
  WriteRegDWORD HKLM "${CHAVE}" "EstimatedSize" $1

  ; já deixa funcionando, sem esperar reiniciar. O explorer abre como o usuário comum,
  ; e o atalho existe só porque o explorer não repassa parâmetros.
  CreateShortcut "$INSTDIR\Iniciar.lnk" "$INSTDIR\${EXE}" "--fundo"
  ${IfNot} ${Silent}
    Exec '"$WINDIR\explorer.exe" "$INSTDIR\Iniciar.lnk"'
  ${EndIf}
  SetErrorLevel $0
SectionEnd

; O explorer abre o programa como o usuário comum, e não como administrador.
; Assim ele enxerga as impressoras de rede da pessoa.
Function Abrir
  Exec '"$WINDIR\explorer.exe" "$INSTDIR\${EXE}"'
FunctionEnd

Function un.onInit
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}
  !insertmacro MUI_UNGETLANGUAGE
FunctionEnd

Section Uninstall
  !insertmacro FECHAR
  ExecWait '"$INSTDIR\${EXE}" --desinstalar'
  ; impressões que falharam e ficaram guardadas para repetir
  SetShellVarContext current
  Delete "$LOCALAPPDATA\ImpressoraMultipla\*.dat"
  RMDir "$LOCALAPPDATA\ImpressoraMultipla"
  SetShellVarContext all
  ReadRegStr $0 HKLM "Software\ImpressoraMultipla" "Atalho"
  ${If} $0 != ""
    Delete "$0"
  ${EndIf}
  Delete "$INSTDIR\${EXE}"
  Delete "$INSTDIR\${EXE}.config"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\Iniciar.lnk"
  Delete "$INSTDIR\Desinstalar.exe"
  Delete "$INSTDIR\x64\pdfium.dll"
  Delete "$INSTDIR\x86\pdfium.dll"
  RMDir "$INSTDIR\x64"
  RMDir "$INSTDIR\x86"
  RMDir /r "$INSTDIR\licencas"
  RMDir "$INSTDIR"
  Delete "$APPDATA\ImpressoraMultipla\config.json"
  Delete "$APPDATA\ImpressoraMultipla\config.json.estragado"
  Delete "$APPDATA\ImpressoraMultipla\registro.txt"
  Delete "$APPDATA\ImpressoraMultipla\registro.txt.antigo"
  RMDir "$APPDATA\ImpressoraMultipla"
  DeleteRegValue HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "ImpressoraMultipla"
  DeleteRegKey HKLM "Software\ImpressoraMultipla"
  DeleteRegKey HKLM "${CHAVE}"
SectionEnd
