import csv, sqlite3
from pathlib import Path
p=Path(__file__).resolve().parent
db=p/'ecdict.db'
tmp=p/'ecdict.tmp.db'
tmp.unlink(missing_ok=True)
with sqlite3.connect(tmp) as con:
    con.execute('CREATE TABLE stardict(word TEXT PRIMARY KEY COLLATE NOCASE,phonetic TEXT,definition TEXT,translation TEXT,pos TEXT,exchange TEXT)')
    fields=('word','phonetic','definition','translation','pos','exchange')
    with (p/'ecdict.csv').open(encoding='utf-8-sig',newline='') as f:
        con.executemany('INSERT OR IGNORE INTO stardict VALUES (?,?,?,?,?,?)',(tuple(r[k] for k in fields) for r in csv.DictReader(f) if r['word']))
    con.commit()
    print('entries:',con.execute('SELECT count(*) FROM stardict').fetchone()[0])
    print('integrity:',con.execute('PRAGMA quick_check').fetchone()[0])
    for w in ['nothing','ferments','conscience','went','knives','primordial']:
        print(con.execute('SELECT word,exchange FROM stardict WHERE word=?',(w,)).fetchone())
con.close()
tmp.replace(db)
