# tek geçişte: söz sıklığı (tanımlarda geçme), atasözü/deyim, zıt/eş anlamlı
import gzip,json,re,sys,collections
def low(s): return s.replace('I','ı').replace('İ','i').lower()
fr=collections.Counter();soz=[];zit=[];es=[];pos=collections.defaultdict(set)
for line in gzip.open(sys.argv[1],'rt',encoding='utf-8'):
    d=json.loads(line)
    if d.get('lang_code')!='tr':continue
    w=d['word'];pos[low(w)].add(d['pos'])
    for s in d.get('senses',[]):
        t=s.get('tags',[])
        if 'form-of' in t: continue
        cats=' '.join(x if isinstance(x,str) else x.get('name','') for x in s.get('categories',[]))
        if 'köy' in cats: continue
        for g in s.get('glosses',[]): fr.update(re.findall(r'[a-zçğıöşüâîû]+',low(g)))
        for e in s.get('examples',[]): fr.update(re.findall(r'[a-zçğıöşüâîû]+',low(e.get('text',''))))
    if d['pos'] in('proverb','phrase'): soz.append((w,d['pos'],[ (s.get('glosses') or [''])[-1] for s in d['senses']],sorted({t for s in d['senses'] for t in s.get('tags',[])})))
    for k,l in(('antonyms',zit),('synonyms',es)):
        x=[y['word'] for y in d.get(k,[]) if 'word' in y]
        if x: l.append((w,d['pos'],x))
json.dump(dict(fr=fr,soz=soz,zit=zit,es=es,pos={k:sorted(v) for k,v in pos.items() if len(k)<9}),open(sys.argv[2],'w',encoding='utf-8'),ensure_ascii=False)
