# Vikisözlük kayıtlarından ipucu adayları
import gzip,json,re,sys,collections,random
AL=set('abcçdefgğhıijklmnoöprsştuüvyz')
def low(s): return s.replace('I','ı').replace('İ','i').lower()
BADTAG={'form-of','no-gloss','dialectal','slang','obsolete','misspelling','alt-of','abbreviation','vulgar','offensive','derogatory','archaic','noun-from-verb','historical','rare'}
BADCAT=('köy','belde','soyad','argo','halk ağz','kaba','küfür','müstehcen','cinsel','eskimiş','erkek ad','kız ad','kısalt','mahalle','yazım yanlış','ağızlar','osmanlı')
rows=[];rej=collections.Counter();other=collections.defaultdict(list)
for line in gzip.open(sys.argv[1],'rt',encoding='utf-8'):
    d=json.loads(line)
    if d.get('lang_code')!='tr' or d.get('pos') not in('noun','adj','verb','adv','name'):continue
    w=d['word']
    if not(3<=len(w)<=7) or not set(low(w))<=AL: continue
    if w!=low(w) and d['pos']!='name': continue
    n=0
    for i,s in enumerate(d.get('senses',[])):
        g=s.get('glosses') or []
        if not g: continue
        g=re.sub(r'\s+',' ',g[-1]).strip()
        tags=set(s.get('tags',[])+d.get('tags',[]))
        cats=[low(x if isinstance(x,str) else x.get('name','')) for x in s.get('categories',[])]+[low(x) for x in s.get('raw_tags',[])]
        n+=1
        rows.append((low(w),d['pos'],i,g,sorted(tags),cats,len(d.get('translations',[])),len(d.get('derived',[]))+len(d.get('idioms',[]))+len(d.get('proverbs',[]))+len(d.get('synonyms',[]))))
json.dump(rows,open(sys.argv[2],'w',encoding='utf-8'),ensure_ascii=False)
print(len(rows),len({r[0] for r in rows}))
def ok(r):
    if set(r[4])&BADTAG: return False
    if any(b in c for c in r[5] for b in BADCAT): return False
    return 12<=len(r[3])<=110
good=[r for r in rows if ok(r)]
print('after tags',len(good),len({r[0] for r in good}),collections.Counter(r[1] for r in good))
print('words w/ translations',len({r[0] for r in good if r[6]>0}), '>=3',len({r[0] for r in good if r[6]>=3}))
random.seed(1)
for r in random.sample(good,45): print(r[0],'|',r[1],r[2],'|',r[3],'|',r[6],r[7])
