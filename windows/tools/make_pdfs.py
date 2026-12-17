"""Creates sample PDFs for compare.py with two different producers: Edge (Skia) and Qt.

Usage:  python tools/make_pdfs.py <v1 source folder> <work folder>
"""
import html, json, os, re, subprocess, sys, xml.etree.ElementTree as ET

SRC, WORK = map(os.path.abspath, sys.argv[1:3])
OUT = os.path.join(WORK, "pdf")
os.makedirs(OUT, exist_ok=True)
EDGE = next(p for p in (r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Microsoft\Edge\Application\msedge.exe") if os.path.exists(p))


def texts(lang):
    root = ET.parse(os.path.join(SRC, "translations_ts", f"help_{lang}.ts")).getroot()
    raw = (m.findtext("source" if lang == "en" else "translation") or "" for m in root.iter("message"))
    return [t for t in (re.sub(r"<[^>]+>", "", x).strip() for x in raw) if t]


ko, en, ja, zh = (texts(l) for l in ("ko", "en", "ja", "zh_cn"))
P = lambda ts: "".join(f"<p>{html.escape(t)}</p>" for t in ts)  # noqa: E731
pages = {
    "korean_gothic": ("font-family:'Malgun Gothic'", P(ko)),
    "korean_batang": ("font-family:Batang;font-size:11pt", P(ko)),
    "korean_justify": ("font-family:'Malgun Gothic';text-align:justify;letter-spacing:-.3px", P(ko)),
    "english_serif": ("font-family:'Times New Roman'", P(en) + "<p>office file flow affluent</p>"),
    "japanese": ("font-family:'Yu Gothic','MS Gothic'", P(ja)),
    "chinese": ("font-family:'Microsoft YaHei'", P(zh)),
    "mixed_sizes": ("font-family:'Malgun Gothic'", "".join(f"<h2>{html.escape(a)}</h2><p><b style='font-size:20pt'>{html.escape(a[:6])}</b> <small>{html.escape(b)}</small> H<sub>2</sub>O x<sup>2</sup></p>" for a, b in zip(ko, en))),
    "table": ("font-family:'Malgun Gothic'", "<table border=1 cellpadding=4>" + "".join(f"<tr><td>{i}</td><td>{html.escape(a[:40])}</td><td>{html.escape(b[:40])}</td></tr>" for i, (a, b) in enumerate(zip(ko, en))) + "</table>"),
    "two_columns": ("font-family:'Malgun Gothic';columns:2", P(ko)),
    "rotated": ("font-family:'Malgun Gothic'", P(ko[:3]) + "<div style='transform:rotate(90deg);width:200px;margin:120px'>세로로 돌린 글 Rotated text</div>" + P(ko[3:6])),
}
for name, (css, body) in pages.items():
    with open(os.path.join(OUT, name + ".json"), "w", encoding="utf-8") as f:   # paragraphs that should come out unbroken
        json.dump([html.unescape(re.sub(r"<[^>]+>", "", x)) for x in re.findall(r"<(?:p|h2|div)\b[^>]*>(.*?)</(?:p|h2|div)>", body, re.S)], f)
    src = os.path.join(OUT, name + ".html")
    with open(src, "w", encoding="utf-8") as f: f.write(f"<meta charset=utf-8><body style=\"{css}\">{body}")
    subprocess.run([EDGE, "--headless", "--disable-gpu", "--no-pdf-header-footer", f"--user-data-dir={os.path.join(WORK, 'edge')}",
                    f"--print-to-pdf={os.path.join(OUT, 'edge_' + name + '.pdf')}", "file:///" + src.replace("\\", "/")], capture_output=True, timeout=90)

from PySide6.QtGui import QGuiApplication, QPdfWriter, QTextDocument, QFont, QPageSize  # noqa: E402
app = QGuiApplication([])
for name in ("korean_gothic", "english_serif", "table", "mixed_sizes"):
    w = QPdfWriter(os.path.join(OUT, f"qt_{name}.pdf")); w.setPageSize(QPageSize(QPageSize.A4)); w.setResolution(96)
    d = QTextDocument(); d.setDefaultFont(QFont("Malgun Gothic", 10)); d.setHtml(pages[name][1]); d.print_(w)
del w
print("\n".join(f"{os.path.getsize(os.path.join(OUT, f)):>9,} {f}" for f in sorted(os.listdir(OUT)) if f.endswith(".pdf")))
