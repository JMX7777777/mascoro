"""Erzeugt tokenizer_reference.json: erwartete WordPiece-Zerlegung (IDs + Zeichenpositionen) laut
Hugging-Face-`tokenizers` für das NER-Modell. Aufruf: python make_tokenizer_reference.py <modellordner>"""
import json, sys, pathlib
from tokenizers import BertWordPieceTokenizer

vocab = pathlib.Path(sys.argv[1]) / "vocab.txt"
tok = BertWordPieceTokenizer(str(vocab), lowercase=False, strip_accents=False, clean_text=True, handle_chinese_chars=True)
samples = [
    "Herr Jürgen Wennekamp wohnt in der Lindenstraße 12, 48143 Münster.",
    "Unterschrieben: A. Brzezinski (Netzmeister), Tel. 0251/123-456",
    "Störungsmeldung GDRM-Station „Nordtor“ – Prüfdruck 4,2 bar; Übergabe an Fa. Müller & Söhne GmbH.",
    "E-Mail: petra.lindqvist@stadtwerke-beispiel.de\tDatum: 31.01.2027\r\nZeile 2",
    "Grüße aus Köln — Ölverbrauch ½ Liter, 3×täglich, café naïve Œuvre ﬁnal",
    "中文 und 日本語 gemischt",
    "Donaudampfschifffahrtsgesellschaftskapitänsmützenabzeichenherstellungsbetriebsleitung" * 2,
    "Steuerzeichen​null\u0000breite, 𝔘nicode-Surrogate 😀 Emoji",
    "  führende   und folgende   Leerzeichen  ",
]
def utf16(s, i):
    """Python zählt Codepoints, C# UTF-16-Einheiten (Emoji = 2)."""
    return len(s[:i].encode("utf-16-le")) // 2

out = []
for s in samples:
    e = tok.encode(s, add_special_tokens=False)
    out.append({"text": s, "ids": e.ids, "offsets": [[utf16(s, a), utf16(s, b)] for a, b in e.offsets]})
pathlib.Path("tokenizer_reference.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
print(len(out), "Beispiele")
for o in out[:2]: print([tok.id_to_token(i) for i in o["ids"]])
