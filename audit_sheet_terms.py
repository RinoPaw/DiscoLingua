import pathlib,struct,collections
p=pathlib.Path(__file__).resolve().parent/'runtime_languages'
def load(name):
 b=(p/(name+'.bin')).read_bytes();n=struct.unpack_from('<i',b,4)[0];o=8;d={}
 for _ in range(n):
  a=[]
  for i in range(2):
   k=struct.unpack_from('<i',b,o)[0];o+=4;a.append(b[o:o+k].decode());o+=k
  d[a[0]]=a[1]
 return d
if __name__ == "__main__":
 cn=load('Chinese');en=load('English')
 for cat in ['Skills','Abilities','Actors','Thoughts']:
  a=[(k,v) for k,v in cn.items() if k.startswith(cat+'/')]
  print(cat,len(a),collections.Counter(k.split('/')[-1] for k,v in a).most_common(12))
  for k,v in a[:15]:print(k,repr(v[:100]),repr(en.get(k,'')[:100]))
