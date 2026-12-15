import UnityPy,pathlib,struct,collections,json,hashlib,os,argparse
w=pathlib.Path(__file__).resolve().parent
p=pathlib.Path(os.environ['DISCOLINGUA_GAME'])/'Disco Elysium_Data'
parser=argparse.ArgumentParser()
parser.add_argument('--output',type=pathlib.Path,default=w/'runtime_languages')
parser.add_argument('--pair-report',action='store_true')
args=parser.parse_args()
out=args.output.resolve();out.mkdir(parents=True,exist_ok=True)
root=p/'StreamingAssets/AssetBundles/Windows/lockits'
def category(k):
 a=k.split('/'); head=a[0]
 if head in ('Dialogue Text','Menu Text','Alternate1','Alternate2','Alternate3','Alternate4') or (head.startswith('tooltip') and head[7:].isdigit()):return 'Dialogue'
 if head in ('Conversation','Items','Thoughts','Newspapers','Tips'):return head
 if head=='Actors' and a[-1] in ('LongDescription','short_description'):return 'SkillDescriptions'
 if head=='Skills' and a[-1].startswith('SKILL_NAME_'):return 'Skills'
 if head=='Abilities' and a[-1].startswith('ABILITY_NAME_'):return 'Abilities'
 return None
langs={}; hashes={}; conflicts={}
for file in sorted(root.iterdir()):
 if file.suffix=='.manifest' or not file.is_file():continue
 src=file
 env=UnityPy.load(str(src)); values=collections.defaultdict(set); codes=set()
 for obj in env.objects:
  if obj.type.name!='MonoBehaviour':continue
  t=obj.read_typetree();s=t.get('mSource')
  if not s:continue
  for lang in s['mLanguages']:codes.add(lang['Name']) if lang['Name']!='English' else None
  for term in s['mTerms']:
   k=term['Term']
   if term['TermType']==0 and category(k) and len(term['Languages'])>=1:
    v=term['Languages'][next(i for i,l in enumerate(s['mLanguages']) if l['Name']!='English')]
    if v and v.strip():values[k].add(v)
 assert len(codes)==1,(src,codes)
 name=codes.pop();langs[name]={k:next(iter(v)) for k,v in values.items() if len(v)==1}
 conflicts[name]=sum(len(v)>1 for v in values.values())
 hashes[name]=hashlib.sha256(src.read_bytes()).hexdigest()
 print(name,len(langs[name]),collections.Counter(category(k) for k in langs[name]),flush=True)
keys=set().union(*(d.keys() for d in langs.values()))
raw=next(o.get_raw_data() for o in UnityPy.load(str(p/'resources.assets')).objects if o.path_id==2996)
en=collections.defaultdict(set)
db=next((p/'StreamingAssets/aa/StandaloneWindows64').glob('dialoguebundle*'))
data=next(o.read_typetree() for o in UnityPy.load(str(db)).objects if o.type.name=='MonoBehaviour')
for conv in data['conversations']:
 for entry in conv['dialogueEntries']:
  fields={x['title']:x['value'] for x in entry['fields']}
  for field,v in fields.items():
   k=field+'/'+fields.get('Articy Id','')
   if category(k)=='Dialogue' and v and v.strip():en[k].add(v)
for key in keys:
 if category(key)=='Dialogue':continue
 b=key.encode();needle=struct.pack('<i',len(b))+b
 if raw.count(needle)!=1:continue
 i=(raw.index(needle)+len(needle)+3)&~3
 typ,n,size=struct.unpack_from('<iii',raw,i)
 if typ!=0 or n!=1 or not 0<size<=len(raw)-i-12:continue
 try:v=raw[i+12:i+12+size].decode('utf-8')
 except UnicodeError:continue
 j=(i+12+size+3)&~3
 if struct.unpack_from('<i',raw,j)[0]!=1:continue
 if v.strip():en[key].add(v)
langs['English']={k:next(iter(v)) for k,v in en.items() if len(v)==1}
conflicts['English']=sum(len(v)>1 for v in en.values())
print('English',len(langs['English']),collections.Counter(category(k) for k in langs['English']),flush=True)
hashes['EnglishDialogue']=hashlib.sha256(db.read_bytes()).hexdigest()
hashes['EnglishGeneralObject']=hashlib.sha256(raw).hexdigest()
report={'source_hashes':hashes,'ambiguous':conflicts,'languages':{},'pairs':{}}
for name,d in langs.items():
 f=out/(name+'.bin')
 with f.open('wb') as b:
  b.write(b'DBL1');b.write(struct.pack('<i',len(d)))
  for key,value in sorted(d.items()):
   for text in (key,value):
    a=text.encode('utf-8');b.write(struct.pack('<i',len(a)));b.write(a)
 report['languages'][name]={'count':len(d),'categories':dict(collections.Counter(category(k) for k in d)),'sha256':hashlib.sha256(f.read_bytes()).hexdigest()}
 if not args.pair_report:continue
 for other,dd in langs.items():
  if name==other:continue
  common=d.keys()&dd.keys()
  report['pairs'][name+' -> '+other]={'matched':len(common),'different':sum(d[k]!=dd[k] for k in common),'categories':dict(collections.Counter(category(k) for k in common))}
(out/'report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('languages',len(langs),'ordered pairs',len(report['pairs']),flush=True)
if args.pair_report:
 print('CN-EN',report['pairs']['Chinese -> English'])
 print('JP-EN',report['pairs']['Japanese -> English'])
