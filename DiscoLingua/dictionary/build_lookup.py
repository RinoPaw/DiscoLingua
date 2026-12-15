import sqlite3,time,os,argparse
from pathlib import Path
parser=argparse.ArgumentParser()
parser.add_argument("--source",type=Path)
parser.add_argument("--output",type=Path,default=Path(__file__).resolve().parent/"ecdict.lookup.db")
args=parser.parse_args()
src=(args.source or Path(os.environ["DISCOLINGUA_GAME"])/"BepInEx/plugins/DiscoLingua.dictionary/ecdict.db").resolve()
out=args.output.resolve()
if src==out:raise ValueError("Source and output must differ")
out.parent.mkdir(parents=True,exist_ok=True)
tmp=out.with_suffix(".tmp")
tmp.unlink(missing_ok=True)
t=time.perf_counter()
with sqlite3.connect(tmp,uri=True) as c:
 c.execute("PRAGMA journal_mode=OFF")
 c.execute("PRAGMA synchronous=OFF")
 c.execute("PRAGMA page_size=4096")
 c.execute("ATTACH DATABASE ? AS original",(src.as_uri()+"?mode=ro",))
 c.execute("CREATE TABLE stardict(word TEXT PRIMARY KEY COLLATE NOCASE,phonetic TEXT,definition TEXT,translation TEXT,pos TEXT,exchange TEXT) WITHOUT ROWID")
 c.execute("INSERT INTO stardict SELECT word,phonetic,definition,translation,pos,exchange FROM original.stardict ORDER BY word COLLATE NOCASE")
 c.commit()
 a=c.execute("SELECT count(*) FROM original.stardict").fetchone()[0]
 b=c.execute("SELECT count(*) FROM stardict").fetchone()[0]
 assert a==b,(a,b)
 assert c.execute("PRAGMA main.quick_check").fetchone()[0]=="ok"
 for w in ("open","aluminium","keyring","went","knives","conscience","etched"):
  q="SELECT word,phonetic,definition,translation,pos,exchange FROM {}stardict WHERE word=? COLLATE NOCASE"
  assert c.execute(q.format("original."),(w,)).fetchone()==c.execute(q.format(""),(w,)).fetchone()
 print("entries",b,"seconds",round(time.perf_counter()-t,2))
c.close()
tmp.replace(out)
print("source",src.stat().st_size,"compact",out.stat().st_size)
