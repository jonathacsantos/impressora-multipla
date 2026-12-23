"""Confere se todo texto do programa existe em todos os idiomas, com os mesmos {0}."""
import json, re, sys
from pathlib import Path

raiz = Path(__file__).parent.parent / "src"
codigo = "\n".join(p.read_text(encoding="utf-8-sig") for p in raiz.glob("*.cs"))
textos = {t.replace('\\"', '"') for t in re.findall(r'Idioma\.T\(\s*"((?:[^"\\]|\\.)*)"', codigo)}
textos.add(re.search(r'NomePadrao = "([^"]+)"', codigo)[1])
erros = []
for arq in sorted((raiz / "idiomas").glob("*.json")):
    tab = json.loads(arq.read_text(encoding="utf-8"))
    erros += [f"{arq.name}: falta {t!r}" for t in textos - tab.keys()]
    erros += [f"{arq.name}: sobra {t!r}" for t in tab.keys() - textos]
    erros += [f"{arq.name}: {{0}} diferente em {t!r}" for t, v in tab.items()
              if sorted(re.findall(r"\{\d\}", t)) != sorted(re.findall(r"\{\d\}", v))]
print("\n".join(erros) or f"OK: {len(textos)} textos em todos os idiomas")
sys.exit(bool(erros))
