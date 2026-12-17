"""Feeds the same inputs to the v1.x Python code and the C# core and reports differences.

Usage:  python tools/compare.py <v1 source folder> <work folder> [section ...]
Build first:  dotnet build -c Release
The v1 sources are copied to the work folder and run from there, so the original stays untouched.
"""
import itertools, json, logging, os, random, re, shutil, subprocess, sys, time, warnings, zipfile
sys.stdout.reconfigure(encoding="utf-8")
from types import SimpleNamespace as NS
import xml.etree.ElementTree as ET

sys.dont_write_bytecode = True
logging.disable(logging.CRITICAL)
warnings.simplefilter("ignore")
os.environ["QT_QPA_PLATFORM"] = "offscreen"
SRC, WORK = map(os.path.abspath, sys.argv[1:3])
ONLY = set(sys.argv[3:])
HERE = os.path.dirname(os.path.abspath(__file__))
EXE = os.path.join(HERE, "FileNexus.Compare", "bin", "Release", "net10.0", "FileNexus.Compare.exe")

app = os.path.join(WORK, "v1")
shutil.rmtree(app, ignore_errors=True)
os.makedirs(app)
for f in os.listdir(SRC):
    if f.endswith(".py"): shutil.copy(os.path.join(SRC, f), app)
shutil.copytree(os.path.join(SRC, "translations"), os.path.join(app, "translations"))
sys.path.insert(0, app)
os.chdir(app)
# v2 joins lines in its own way (README, "Joining lines"); v1 gets the same rule here, so that everything else can be compared
JOIN = """
def _v2_join(prev, nxt):
    prev, nxt = prev.rstrip(), nxt.lstrip()
    wide = lambda c: "\\u3001" <= c <= "\\u30ff" or "\\u3400" <= c <= "\\u9fff" or "\\uf900" <= c <= "\\ufaff" or "\\uff01" <= c <= "\\uff9f"
    a, b = prev[-1], nxt[0]
    return prev + ("" if wide(a) and (wide(b) or b in "“”‘’…—") or a in "“”‘’…—" and wide(b) else " ") + nxt
"""
with open("FileNexusSuite.py", encoding="utf-8", newline="") as f: code = f.read()
for old in ("= prev + nxt.lstrip()", "= prev.rstrip() + ' ' + nxt.lstrip()"):
    assert code.count(old) == 1, old
    code = code.replace(old, "= _v2_join(prev, nxt)")
code = code.replace("class TextFixerWorker(", JOIN + "\n\nclass TextFixerWorker(", 1)
with open("FileNexusSuite.py", "w", encoding="utf-8", newline="") as f: f.write(code)
import FileNexusSuite as v1  # noqa: E402
import fns_utils as v1u      # noqa: E402

rnd = random.Random(os.environ.get("SEED", "20261217"))
proc = subprocess.Popen([EXE], stdin=subprocess.PIPE, stdout=subprocess.PIPE, encoding="utf-8")


def cs(op, **kw):
    proc.stdin.write(json.dumps({"op": op, **kw}) + "\n"); proc.stdin.flush()
    r = json.loads(proc.stdout.readline())
    cs.ms = r["ms"]
    return r["r"] if r["e"] is None else "ERR " + r["e"]


def py(fn, *a, **kw):
    try: return fn(*a, **kw)
    except Exception as e: return f"ERR {type(e).__name__}: {e}"


class Report:
    def __init__(self, name): self.name, self.n, self.bad = name, 0, []
    def check(self, label, a, b):
        self.n += 1
        same = a == b or (isinstance(a, str) and isinstance(b, str) and a.startswith("ERR ") and b.startswith("ERR "))
        if not same: self.bad.append((label, a, b))
        return same
    def done(self, show=4):
        print(f"{'OK  ' if not self.bad else 'DIFF'} {self.name}: {self.n - len(self.bad)}/{self.n} identical")
        for label, a, b in self.bad[:show]:
            i = 0
            if isinstance(a, str) and isinstance(b, str):
                i = next((k for k, (x, y) in enumerate(zip(a, b)) if x != y), min(len(a), len(b)))
                a, b = a[max(0, i - 40):i + 60], b[max(0, i - 40):i + 60]
            print(f"     {str(label)[:150]}\n        v1: {str(a)[:200]!r}\n        C#: {str(b)[:200]!r}")


def texts(lang):
    out = []
    for f in ("fns", "help"):
        root = ET.parse(os.path.join(SRC, "translations_ts", f"{f}_{lang}.ts")).getroot()
        for m in root.iter("message"):
            t = m.findtext("source" if lang == "en" else "translation") or ""
            t = re.sub(r"<[^>]+>|[^\w\s.,!?'\"()\[\]:;~/+-]", "", t).strip()
            if t: out.append(t)
    return out


def section(fn):
    if not ONLY or fn.__name__ in ONLY: fn()


# ── Encodings ────────────────────────────────────────────────────────────

def encodings():
    plan = [("ko", "cp949"), ("ko", "utf-8"), ("ko", "utf-16"), ("ja", "shift_jis"), ("ja", "utf-8"), ("ja", "euc-jp"),
            ("zh_cn", "gbk"), ("zh_cn", "utf-8"), ("zh_tw", "big5"), ("en", "ascii")]
    path = os.path.join(WORK, "enc.txt")
    print("     files read back correctly        v1      C#   (and: confident enough to recommend that encoding)")
    for lang, enc in plan:
        pool = texts(lang)
        for kind, count in (("short", 60), ("medium", 60), ("large", 20)):
            good = [0, 0]; sure = [0, 0]
            for _ in range(count):
                if kind == "short": t = " ".join(rnd.sample(pool, 2))[:60]
                else:
                    parts = rnd.choices(pool, k=40 if kind == "medium" else 3000)
                    t = "\n".join(parts)
                data = t.encode(enc, "ignore")
                # two spellings count as right: Python's codec and the Windows code page
                right = {data.decode(e).replace("\r\n", "\n").replace("\r", "\n") for e in (enc, {"shift_jis": "cp932", "big5": "cp950"}.get(enc, enc))}
                with open(path, "wb") as f: f.write(data)
                a = v1.safe_read_text_with_report(path); b = cs("readsafe", path=path)
                good[0] += a[0] in right; good[1] += b["Text"] in right
                sure[0] += v1.alchemy_detect_encoding(path)[1] >= .7; sure[1] += cs("detect", path=path)[1] >= .7
            print(f"     {lang:6}{enc:10}{kind:8} {good[0]:6}/{count} {good[1]:4}/{count}      {sure[0]:4} {sure[1]:4}")


def damaged():
    r = Report("damaged files (test_data): text, failure count, positions")
    d = os.path.join(SRC, "test_data")
    if not os.path.isdir(d): return print("     skipped: the sample files are not in this repository")
    for f in sorted(os.listdir(d)):
        p = os.path.join(d, f)
        t0 = time.perf_counter(); a = v1.safe_read_text_with_report(p); ta = (time.perf_counter() - t0) * 1000
        b = cs("readsafe", path=p)
        print(f"     {f:22} v1 {a[1]}/{a[2]}/{a[5]} {ta:.0f}ms   C# {b['Encoding']}/{'replace' if b['Lossy'] else 'strict'}/{b['TotalFailures']} {cs.ms:.0f}ms")
        r.check(f + " text", a[0], b["Text"]); r.check(f + " total", a[5], b["TotalFailures"])
        r.check(f + " positions", [[x["byte_pos"], x["bad_bytes_hex"], x["line"], x["col"], x["context"]] for x in a[4]], b["Failures"])
    r.done()


def halves():
    """Bytes replaced at random: often half of a character, followed by something intact."""
    r = Report("random damage in legacy encodings")
    p = os.path.join(WORK, "stray.txt")
    for enc, lang in (("cp949", "ko"), ("shift_jis", "ja"), ("gbk", "zh_cn"), ("big5", "zh_tw")):
        for _ in range(100):
            raw = bytearray("\n".join(rnd.choice(texts(lang)) for _ in range(40)).encode(enc, "ignore"))
            for _ in range(rnd.choice([1, 5, 50])): raw[rnd.randrange(len(raw))] = rnd.choice([0xFF, 0x80, 0xB0, 0x20, 0x0A])
            open(p, "wb").write(raw)
            a, b = v1.safe_read_text_with_report(p), cs("readsafe", path=p)
            if a[1] == b["Encoding"] == enc and a[2] == "replace": r.check((enc, "text"), a[0], b["Text"]); r.check((enc, "total"), a[5], b["TotalFailures"])
    r.done()


def strays():
    """Single bytes that Windows code pages accept although they mean nothing."""
    r = Report("invalid single bytes in legacy encodings")
    p, same = os.path.join(WORK, "stray.txt"), 0
    for enc, lang, bad in (("cp949", "ko", (0x80, 0xFF)), ("shift_jis", "ja", (0x80, 0xA0, 0xFD, 0xFF)), ("gbk", "zh_cn", (0xFF,)), ("big5", "zh_tw", (0x80, 0xFF))):
        pool = [t for t in texts(lang) if len(t.encode(enc, "ignore").decode(enc)) == len(t)]
        for _ in range(100):
            raw = b"\n".join(b"".join(c.encode(enc) + (bytes([rnd.choice(bad)]) if rnd.random() < .02 else b"") for c in rnd.choice(pool)) for _ in range(20)) + bytes([bad[0]])
            open(p, "wb").write(raw)
            a, b = v1.safe_read_text_with_report(p), cs("readsafe", path=p)
            r.check((enc, "damage reported"), a[2] == "replace", b["Lossy"])
            if not a[1] == b["Encoding"] == enc: continue  # a wrong guess makes other bytes invalid as well
            same += 1
            r.check((enc, "text"), a[0], b["Text"]); r.check((enc, "total"), a[5], b["TotalFailures"])
            r.check((enc, "positions"), [[x["byte_pos"], x["bad_bytes_hex"], x["line"], x["col"], x["context"]] for x in a[4]], b["Failures"])
    r.done(); print(f"     {same} of 400 files recognised by both")


def compat():
    r = Report("save-encoding check")
    pools = {l: texts(l) for l in ("ko", "en", "ja", "zh_cn", "zh_tw")}
    for _ in range(300):
        t = "".join(rnd.choice(pools[rnd.choice(list(pools))]) for _ in range(2)) + rnd.choice(["", "😀", "①", "€", "—", "〜", "・"])
        for e in ("cp949", "euc-kr", "shift_jis", "gbk", "big5", "utf-8"):
            r.check((e, t), list(v1.alchemy_check_encoding_compat(t, e)[:4]), cs("compat", text=t, enc=e))
    r.done()


# ── PDF ──────────────────────────────────────────────────────────────────

merger = NS(tr=lambda s: s)
extract = lambda p, enc="utf-8": py(v1.TextMergerPanel._extract_text, merger, p, enc)  # noqa: E731


def pdf():
    r = Report("PDF text")
    d = os.path.join(WORK, "pdf")
    norm = lambda s: re.sub(r"\s+", "", s)  # noqa: E731
    for f in sorted(os.listdir(d)):
        if not f.endswith(".pdf"): continue
        p = os.path.join(d, f)
        t0 = time.perf_counter(); a = extract(p); ta = time.perf_counter() - t0
        b = cs("doc", path=p)
        ok = r.check(f, a, b)
        with open(os.path.join(d, f.split("_", 1)[1][:-4] + ".json"), encoding="utf-8") as j: want = [norm(x) for x in json.load(j)]
        whole = [sum(x in norm(t) for x in want) for t in (a, b)]
        note = "same" if ok else "same letters, different spacing" if norm(a) == norm(b) else "DIFFERENT"
        print(f"     {f:32} {note:32} unbroken paragraphs v1 {whole[0]:3} C# {whole[1]:3} of {len(want):3}   v1 {ta * 1000:6.0f}ms  C# {cs.ms:6.0f}ms")
    r.done(8)


# ── Line fixer ───────────────────────────────────────────────────────────

def v1_fix(text, o):
    if o["bulk"]:
        w = v1.BulkFixerWorker([], "", o["mid"], o["blank"], o["max"], o["sep"], o["split"], o["width"], o["lang"])
        return list(w._fix_text(text))
    w = v1.TextFixerWorker(text, o["mid"], o["blank"], o["max"], o["sep"], o["split"], o["width"], o["lang"])
    got = []
    w.done.connect(lambda *a: got.append(a)); w.error.connect(lambda m: got.append(("ERR " + m, 0, 0)))
    w.run()
    return list(got[0][:3])


def fixer():
    r = Report("line-break correction")
    ko, en = texts("ko"), texts("en") + ["Mr.", "e.g.", "Dr. Kim said", "well-", "known", "etc.", "J.", "Wait...", "U.S."]
    odd = ["", "", "", "  ", "\u3000", "---", "--", "* * *", "─────", "★", "“네.”", "‘응’", "「아」", "그는 말했다", "…", "a\u00a0", "😀😀😀", "가-", "\t들여쓰기 ", "끝. ", "=-", "1.", "?!", '"', "\x1c", "x\x85"]
    for i in range(6000):
        pool = rnd.choice([ko, en, ko + en])
        t = "\n".join(rnd.choice(odd) if rnd.random() < .4 else rnd.choice(pool)[:rnd.randint(1, 160)] for _ in range(rnd.randint(0, 40)))
        o = dict(bulk=i % 2 == 0, mid=rnd.random() < .8, blank=rnd.random() < .7, max=rnd.choice([0, 1, 2, 3]), sep=rnd.random() < .5,
                 split=rnd.random() < .5, width=rnd.choice([20, 50, 100, 200]), lang=rnd.choice(["auto", "ko", "en"]))
        r.check((o, t), v1_fix(t, o), cs("fix", text=t, **o))
    r.done()
    big = "\n".join(rnd.choices(ko, k=200000))
    for bulk in (False, True):
        o = dict(bulk=bulk, mid=True, blank=True, max=1, sep=True, split=True, width=100, lang="ko")
        t0 = time.perf_counter(); a = v1_fix(big, o); ta = time.perf_counter() - t0
        b = cs("fix", text=big, **o)
        print(f"     {len(big) / 1e6:.1f}M chars, bulk={bulk}: same={a == b}  v1 {ta:.2f}s  C# {cs.ms / 1000:.2f}s")


def bulk():
    """Whole runs over a folder tree: every file and report that comes out."""
    r = Report("bulk correction (all saved files and reports)")
    work = os.path.join(WORK, "bulk")
    pools = {"cp949": texts("ko"), "utf-8": texts("ko") + texts("en"), "shift_jis": texts("ja"), "utf-16": texts("ko"), "utf-8-sig": texts("en")}
    folders = ["가", "가/나", "다", "다/깊은/곳"]
    time_row = re.compile("Report generated at: .*")
    def tree(root):
        return {os.path.relpath(os.path.join(d, f), root): time_row.sub("", open(os.path.join(d, f), encoding="utf-8", newline="").read()) for d, _, fs in os.walk(root) for f in fs if not f.startswith("src")}
    v1._qm_lookup = lambda lang, text, ctx=None: text     # reports in English on both sides
    for i in range(60):
        shutil.rmtree(work, ignore_errors=True)
        files = []
        for n in range(rnd.randint(1, 8)):
            enc = rnd.choice(list(pools))
            data = "\n".join(rnd.choice(pools[enc] + ["", ""]) for _ in range(rnd.randint(0, 60))).encode(enc, "replace")
            if enc in ("utf-8", "cp949") and len(data) > 200 and rnd.random() < .4:
                data = bytearray(data * 30)
                for _ in range(rnd.choice([1, 20, 700, 9000])): data[rnd.randrange(len(data))] = 0xFF
            p = os.path.join(work, "in", rnd.choice(folders), f"src{n}.txt")
            os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "wb").write(data); files.append(p)
            if v1.safe_read_text_with_report(p)[1] != cs("readsafe", path=p)["Encoding"]: open(p, "wb").write(b"")     # damaged UTF-8 that v1 takes for CP949
        beside, keep, sep, split = rnd.random() < .3, rnd.random() < .5, rnd.random() < .5, rnd.random() < .5
        results = []
        for side in ("v1", "cs"):
            out = "" if beside else os.path.join(work, side)
            if out: os.makedirs(out)
            if side == "v1":
                w = v1.BulkFixerWorker(files, out, True, True, 1, sep, split, 100, "auto", keep)
                got = []; w.sig_file_done.connect(lambda _, c: got.append({"ok": "Fixed", "warn": "Damaged", "skip": "Skipped", "fail": "Failed"}[c])); w.run()
            else: got = cs("bulk", files=files, out=out, keep=keep, sep=sep, split=split)
            results.append([got, tree(out or os.path.join(work, "in"))])
            if beside:
                for d, _, fs in os.walk(os.path.join(work, "in")):
                    for f in fs:
                        if not f.startswith("src"): os.remove(os.path.join(d, f))
        r.check((i, beside, keep), *results)
    r.done()


# ── EPUB ─────────────────────────────────────────────────────────────────

def epub():
    r = Report("EPUB to text")
    h2t = v1._h2t  # v2 leaves out the invisible <title>
    # and the spaces in empty lines
    v1._h2t = lambda html, titles=True: re.sub(r"(?<=\n) +(?=\r?\n)", "", h2t(re.sub(r"<head\b[^>]*>[\s\S]*?</head>", "", html, count=1, flags=re.I), titles))
    d = os.path.join(SRC, "test")
    samples = sorted(x for x in os.listdir(d) if x.endswith(".epub")) if os.path.isdir(d) else []
    if not samples: print("     skipped: the sample files are not in this repository")
    for f in samples:
        for titles, sep, trim in itertools.product((True, False), repeat=3):
            p = os.path.join(d, f)
            t0 = time.perf_counter(); a = py(v1.epub_to_text, p, dict(titles=titles, separator=sep, trim_blank=trim)); ta = time.perf_counter() - t0
            b = cs("epub2txt", path=p, titles=titles, separator=sep, trim=trim)
            r.check((f, titles, sep, trim, "chapters"), a[1], b[1]); r.check((f, titles, sep, trim), a[0], b[0])
        print(f"     {f}: {a[1]} chapters, {len(a[0]):,} chars  v1 {ta:.2f}s  C# {cs.ms / 1000:.2f}s")
    r.done()

    r = Report("text to EPUB (every part inside the book)")
    ko = texts("ko")
    def parts(p):
        with zipfile.ZipFile(p) as z:
            assert z.infolist()[0].filename == "mimetype" and z.infolist()[0].compress_type == 0, "mimetype must be first and stored"
            return {n: re.sub(r"[0-9a-f]{8}-[0-9a-f-]{27}", "UUID", z.read(n).decode()) for n in z.namelist()}
    src, a, b = (os.path.join(WORK, x) for x in ("in.txt", "a.epub", "b.epub"))
    for i in range(150):
        lines = [rnd.choice(["", "", "", "---", " ===== ", "***", "──────", "<b>&\"'", "\x01x", "제목"]) if rnd.random() < .4 else rnd.choice(ko) for _ in range(rnd.randint(1, 60))]
        enc = rnd.choice(["utf-8", "cp949", "utf-16"])
        with open(src, "wb") as f: f.write("\r\n".join(lines).encode(enc, "ignore"))
        mode = rnd.choice(["separator", "emptylines", "single"])
        meta = dict(title="책 <1> & '2'", author="한림", lang="ko", encoding=enc, chapter_mode=mode)
        na = py(v1.txt_to_epub, src, a, meta); nb = cs("txt2epub", path=src, out=b, title=meta["title"], author="한림", enc=enc, mode=mode)
        if r.check((i, mode, enc), na, nb) and isinstance(na, int): r.check((i, mode, enc, "parts"), parts(a), parts(b))
    r.done()


# ── Office documents ─────────────────────────────────────────────────────

def documents():
    import datetime as dt, docx, openpyxl, hwpx
    from docx.enum.text import WD_BREAK
    r = Report("DOCX / XLSX / HWPX text")
    ko = texts("ko")
    for i in range(25):
        p = os.path.join(WORK, "d.docx"); d = docx.Document()
        for _ in range(15):
            para = d.add_paragraph()
            for _ in range(rnd.randint(0, 4)):
                run = para.add_run(rnd.choice(ko) + rnd.choice(["", "\t탭", "\n줄", " 끝 "]))
                if rnd.random() < .2: run.add_break(rnd.choice([WD_BREAK.LINE, WD_BREAK.PAGE]))
        d.add_heading("제목", 1); d.add_table(2, 2).cell(0, 0).text = "표"
        d.save(p)
        # v1 skips tables; the C# version adds the 2x2 table as two tab-separated rows
        r.check(f"docx {i}", extract(p) + "\n표\t\n\t", cs("doc", path=p))

        p = os.path.join(WORK, "x.xlsx"); wb = openpyxl.Workbook(); wb.active.title = "시트 1"
        for ws in (wb.active, wb.create_sheet("둘")):
            for _ in range(30):
                c = ws.cell(rnd.randint(1, 25), rnd.randint(1, 8))
                c.value = rnd.choice([rnd.choice(ko), rnd.randint(-10**12, 10**12), rnd.uniform(-1e6, 1e6), 10.0 ** rnd.randint(-12, 25), 0.1 + 0.2, True, False,
                                      dt.datetime(2026, 12, 17, 9, 30, rnd.randint(0, 59)), dt.date(1900 + rnd.randint(1, 200), 2, 3), dt.time(13, 5, 7),
                                      dt.timedelta(days=rnd.randint(0, 3), hours=5, seconds=9), "=1+1", "  공백 ", "여러\n줄", 1234.5])
                if isinstance(c.value, float) and rnd.random() < .3: c.number_format = rnd.choice(["0.00", "#,##0", "0%", '"d"0.0', "[Red]0.0", "yyyy-mm-dd"])
        wb.save(p); r.check(f"xlsx {i}", extract(p), cs("doc", path=p))

        p = os.path.join(WORK, "h.hwpx"); h = hwpx.HwpxDocument.new()
        for _ in range(12): h.add_paragraph(rnd.choice(ko).replace("\n", " "))
        if i % 2:
            t = h.add_table(2, 3)
            for a, b in itertools.product(range(2), range(3)): t.set_cell_text(a, b, rnd.choice(ko)[:20].replace("\n", " "))
        h.save_to_path(p); r.check(f"hwpx {i}", extract(p), cs("doc", path=p))
    for e in ("utf-8", "cp949", "shift_jis", "gbk", "big5"):
        p = os.path.join(WORK, "t.txt")
        with open(p, "wb") as f: f.write("가나 ABC\r\n漢字\rかな\n".encode(e, "ignore"))
        r.check("txt " + e, extract(p, e), cs("doc", path=p, enc=e))
    r.done()


# ── Names ────────────────────────────────────────────────────────────────

def names():
    bits = ["[태그]", "[[겹]]", "[완]", " ", "  ", "제목", "Season ", "007", "0", "00", "1-2", "3.5", "01~12", "2024-01-01", "05-06", "Vol.", "-", "~", ".", "부록", "_", "A", "a", "１２", "😀", "(1)", "[", "]", "{x}", "$1"]
    exts = [".txt", ".TXT", "", ".", ".tar.gz", ".001", ". txt"]
    name = lambda: "".join(rnd.choices(bits, k=rnd.randint(1, 6))) + rnd.choice(exts)  # noqa: E731
    r = Report("tag rules")
    for _ in range(8000):
        n, pos = name(), rnd.choice(["front", "back", "both"]); tag = rnd.choice([None, None, "태그", " 완 ", "겹", "("])
        r.check(("remove", n, pos, tag), py(v1u.remove_tag_from_name, n, pos, tag), cs("rmtag", name=n, pos=pos, tag=tag))
        o = [rnd.random() < .5, False, rnd.random() < .5, rnd.random() < .5]  # "replace" deliberately differs from v1
        fmt = rnd.choice(["[{tag}]", "({tag})", "{tag}_", "x"]); tag = tag or "완"; pos = rnd.choice(["front", "back"])
        r.check(("add", n, tag, fmt, pos, o), py(v1u.add_tag_to_name, n, [tag], fmt, pos, *o), cs("addtag", name=n, tag=tag, fmt=fmt, pos=pos, skip=o[0], after=o[2], before=o[3]))
        r.check(("depad", n), py(v1u.depad_name, n), cs("depad", name=n))
    r.done()

    r = Report("batch rename rules")
    on = lambda v: NS(isChecked=lambda: v)    # noqa: E731
    txt = lambda v: NS(text=lambda: v)        # noqa: E731
    P = v1.BatchRenamerPanel
    for _ in range(3000):
        stem = rnd.choice(["Season ", "제 ", "", "Vol.", "2기 "])
        group = lambda: [f"C:\\w\\{g}\\{stem}{rnd.choice(['', '0', '00'])}{rnd.randint(0, 130)}{rnd.choice(['', '화', '-2', '.5', '~' + str(rnd.randint(1, 20)), name()])}" for _ in range(rnd.randint(1, 12))]  # noqa: E731,B023
        groups = []
        for g in range(rnd.randint(1, 3)): groups.append(group())
        ns = groups[0]
        r.check(("sort", ns), sorted(ns, key=v1u.natural_sort_key), cs("sort", names=ns))
        pfx, sfx, sep = (rnd.choice(["", "EP", "화"]) for _ in range(3))
        how = rnd.choice(["none", "manual", "auto"])
        me = NS(_opt_stack=NS(currentIndex=lambda: 0), _sm_prefix=txt(pfx), _sm_suffix=txt(sfx), _f_groups=[{"children": ns}], _rb_none=on(how == "none"), _rb_manual=on(how == "manual"), _sm_manual_pfx=txt(stem))
        r.check(("smart", how, ns), [list(x) for x in py(P._f_calc_preview, me)], cs("smart", names=ns, pfx=pfx, sfx=sfx, strip={"none": "", "manual": stem, "auto": None}[how]))
        start, digits, reset, keep = rnd.choice([0, 1]), rnd.choice([None, 2, 3, 4]), rnd.random() < .5, rnd.random() < .5
        me = NS(_opt_stack=NS(currentIndex=lambda: 1), _rb_s1=on(start == 1), _sq_prefix=txt(pfx), _sq_suffix=txt(sfx), _sq_sep=txt(sep), _rb_seq_reset=on(reset), _rb_keep=on(keep),
                _rb_d_auto=on(digits is None), _rb_d3=on(digits == 3), _rb_d4=on(digits == 4), _f_groups=[{"children": g} for g in groups])
        r.check(("seq", start, digits, reset, keep), [list(x) for x in P._f_calc_preview(me)], cs("seq", groups=groups, start=start, digits=digits, reset=reset, keep=keep, pfx=pfx, sfx=sfx, sep=sep))
        pad = rnd.choice([0, 1, 2, 3]); custom = rnd.choice([None, "", "표지"])
        me = NS(_p_rb_s0=on(start == 0), _p_sep=txt(sep), _p_filtered=lambda f: f, _p_rb_nopad=on(pad == 0), _p_rb_pad2=on(pad == 2), _p_rb_pad3=on(pad == 3), _p_rb_custom=on(custom is not None), _p_custom_pfx=txt(custom or ""),
                _p_groups=[{"folder": os.path.dirname(g[0]), "files": g} for g in groups])
        r.check(("files", start, pad, custom), [list(x) for x in P._p_calc_preview(me)], cs("files", groups=groups, start=start, digits=pad, sep=sep, custom=custom))
    r.done()


for s in (encodings, damaged, strays, halves, compat, pdf, fixer, bulk, epub, documents, names):
    if s is pdf and not os.path.isdir(os.path.join(WORK, "pdf")):
        print("SKIP PDF: run tools/make_pdfs.py first"); continue
    section(s)
proc.stdin.close(); proc.wait()
