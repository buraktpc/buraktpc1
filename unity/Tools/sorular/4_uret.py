"""Soru modunun soru havuzunu ve bölümlerini üretir.
Kullanım: python uret.py <veri klasörü> <Resources/Quiz klasörü>
Veri klasörü: aday.json + ham.json (Vikisözlük'ten, CC BY-SA 4.0) ve wd/*.json (Vikiveri, CC0).
Çıktı: sorular-tr.txt  (cevap TAB tür TAB soru) ve bolumler-tr.txt (harfler TAB soru numaraları)."""
import json,re,sys,random,collections,os
V,OUT=sys.argv[1:3]; HERE=os.path.dirname(os.path.abspath(__file__))
AL=set('abcçdefgğhıijklmnoöprsştuüvyz')
def low(s): return s.replace('I','ı').replace('İ','i').lower()
def norm(s): return low(s).replace('â','a').replace('î','i').replace('û','u')
def up1(s): return (('İ' if s[0]=='i' else 'I' if s[0]=='ı' else s[0].upper())+s[1:]) if s else s
tok=lambda s: re.findall(r'[a-zçğıöşüâîû]+',low(s))
h=json.load(open(V+'/ham.json',encoding='utf-8')); fr={}
for k,v in h['fr'].items(): fr[norm(k)]=fr.get(norm(k),0)+v
pos=h['pos']
def okw(w): return 3<=len(w)<=7 and set(w)<=AL
# herkese uygun olmayan ya da incitebilecek konular hiç sorulmaz
BAD=re.compile(r'(?<![a-zçğıöşü])(cins[ei]l|cinsî|seks|sevişm|fahişe|fuhuş|genelev|orospu|pezevenk|kaltak|zina|zampara|metres|penis|vajina|vulva|döl yolu|döl|meni|testis|taşak|yarak|am|amcık|göt|kıç|popo|makat|anüs|dışkı|bok|sidik|işemek|osur|sıç|siktir|sik|memeler|çıplak|erotik|porno|eşcinsel|ibne|lezbiyen|gey|oğlancı|kürtaj|bekaret|bakire|kızlık|gerdek|bekâret|tecavüz|ırza|intihar|uyuşturucu|esrar|eroin|kokain|afyon|haşhaş|alkol|rakı|şarap|bira|içki|sarhoş|kumar|terör|işkence|idam|katliam|soykırım|cellat|ırk|zenci|çingene|gavur|gâvur|kâfir|kafir|köle|cariye|harem|kürt|ermeni|rum|yahudi|arap|alevi|sünni|şii|allah|tanrı|peygamber|kur\'an|hristiyan|müslüman|islam|mezhep|tarikat|şeriat|fahiş|piç|gebe|adet görm|aybaşı|kancık|sperm|kerhane|kahpe|haram|cenaze|ceset|leş|geri zekâlı|aptal|embesil|sürtük|edepsiz|hayasız|rahim|nikâhsız|hayvan ölüsü|tabanca|tüfek|avrat|dayak|döv|dövmey|sakat|topal|kambur|kel kız|cüce|şişko|papaz|imam|namaz|abdest|hacı|mümin|günah|şehvet|tahrik|boynuzlu|boşanm|kocaya|eceli|mezar|kefen|tabut|öldür|gebert|zehir|bıçakla|kan dök|domuz|köpoğlu|enayi|dangalak|ahmak|salak|gerzek|budala|moruk|karı )')
VAG=re.compile(r'(familya|ceae|giller|fiilinin|ekimi|durumu\b|olma hâli|olma hali|bir (ilçe|köy|belde|semt)|ilçesi|ilinin|ilinden|soyadı|erkek adı|kız adı|bakınız|\bbkz|anlamında|kısaltması|yazılışı|çoğulu|harfin|alfabesi|eski dilde|\bdili\b|halkından|\(.*\)|\d{4}|https?|[A-Za-z]+\'d[ae] yaşayan|bir cins|\bişi\b|eylemi|belirten|yazım|biçimi\b|adı verilen$|ait olan|ile ilgili|ilişkin|özgü|\bbu(nun|nlar|ndan|na|nu)?\b|\bbu (ağaç|bölüm|durum|sayı|kuruluş|iş|bitki|hayvan|meyve|renk|dil|oyun|madde|biçim|görev|çalgı|kumaş|alet|araç|yer|söz)|^(bu|şu|o) |karşıtı|vb\b|vb\.nin|söz konusu|april|sözcüğü$)')
# atasözü ve deyimlerde kadınları, engellileri, hastaları küçümseyenler ve kaba olanlar
KABA=re.compile(r'(?<![a-zçğıöşü])(kadın|karısı|karını|karıy|kocas|kocanın|koca (sev|ver|ol)|kahırsız|kız(ı|ın|a|dan|lar)?(?![a-zçğıöşü])|oğlan|dğlan|gelin|dul|hizmetçi|sağır|kör|kel(?![a-zçğıöşü])|dilsiz|gözsüz|ebleh|merdik|kıptı|halayık|kul kullan|it(?![a-zçğıöşü])|tükür|kus|kan(ı|a)?(?![a-zçğıöşü])|ölü|ölmüş|öldür|azrail|türbe|bekâr|çıplağ|döşek|cehennem|dinin|kurban|hırsız|soy kov|karnını yar|aşağıla|arsız|yoksula|bakan göz)')
YASAK=set('meme karı kalça gaz ölü ölmüş ölen pis kancık dişi döl kaltak yosma cariye'.split())
BOZUK=re.compile(r'[{}|=\[\]<>]|dğlan|^i̇r |^ir |gözeneklerind |şahıs|tekil |belirtme|hâli$|bayan|kaba et|üreme|idrar|kasık|sigara|tütün|patlayıcı|ateşli silah|saygıgöster|sıkıntıçek|\bem\b.*çare')
pool={}; why=collections.Counter()
def add(ans,kind,q,ease):
    ans=norm(ans.strip()); q=re.sub(r'\s+',' ',q).strip(' .;:,')
    if not okw(ans): why[kind+' harf']+=1; return
    if not 6<=len(q)<=100: why[kind+' uzunluk']+=1; return
    if (ans,kind) in {('şüphe','tanım'),('bedevi','tanım')} or ans in YASAK or BOZUK.search(low(q)) or kind in('atasözü','deyim') and KABA.search(low(q.replace('____',ans))): why[kind+' kaba/bozuk']+=1; return
    if BAD.search(low(q)) or BAD.fullmatch(ans): why[kind+' uygunsuz']+=1; return
    stem=ans if len(ans)<=4 else ans[:max(4,len(ans)-2)]
    if kind!='bilgi' or True:
        for t in tok(q):
            t=norm(t)
            if t.startswith(stem) or (len(t)>=4 and ans.startswith(t) and kind in('tanım','deyim')): why[kind+' cevap içinde']+=1; return
    key=re.sub(r"[^\w ]",'',low(q)); key=re.sub(r'\b(da|de|ki|ise|bir)\b','',key); key=re.sub(r'\s+',' ',key.replace('____','_')).strip()
    if kind=='atasözü': key+='|'+ans
    if key in pool:
        if pool[key] and pool[key][0]!=ans: pool[key]=None      # iki farklı cevabı olan soru
        return
    pool[key]=(ans,kind,up1(q),ease)
f=lambda w: fr.get(norm(w),0)
# 1) elle yazılanlar
for l in open(HERE+'/elle.tsv',encoding='utf-8'):
    p=l.rstrip('\n').split('\t')
    if len(p)==2 and p[1]: add(p[0],'bilgi',p[1],10**6)
elle=len(pool)
# 2) Vikiveri
def wd(n):
    p=f'{V}/wd/{n}.json'
    rows=json.load(open(p,encoding='utf-8')) if os.path.exists(p) else []
    return [r for r in rows if not re.match(r'Q\d+$',r['aLabel']) and not re.match(r'Q\d+$',r['bLabel'])]
def uniq(rows):
    c=collections.defaultdict(set)
    for r in rows: c[r['aLabel']].add(r['bLabel'])
    return {a:next(iter(b)) for a,b in c.items() if len(b)==1}
VOW='aeıioöuü'
def gen(n):   # özel ada ilgi eki
    last=[c for c in low(n) if c in VOW][-1]; v={'a':'ı','ı':'ı','e':'i','i':'i','o':'u','u':'u','ö':'ü','ü':'ü'}[last]
    return n+"'"+('n' if low(n)[-1] in VOW else '')+v+'n'
for a,b in uniq(wd('ilce')).items():
    a=re.sub(r' [İi]lçesi$','',re.sub(r'\s*\(.*?\)|, .*','',a))
    if a not in('Merkez',b): add(b,'bilgi',f'{a} ilçesinin bağlı olduğu il',min(40,f(a)+15))
bk=uniq(wd('baskent')); ulke=collections.Counter(bk.values())
known=lambda c: f(c)
for a,b in bk.items():
    if a in('Bolivya','Güney Afrika Cumhuriyeti','İsrail','Filistin','Kudüs'): continue
    if ' ' not in b: add(b,'bilgi',f'{gen(a)} başkenti',known(a)*2)
    if ' ' not in a and ulke[b]==1 and low(b)[:4]!=low(a)[:4]: add(a,'bilgi',f'Başkenti {b} olan ülke',known(a)*2)
for a,b in uniq(wd('para')).items():
    m=re.search(r'(doları|kronu|frangı|pesosu|dinarı|poundu|sterlini|riyali|rupisi|şilini|avro|euro|lirası|rublesi|manatı|somu|tengesi|levi|leyi|forinti|zlotisi|wonu|yuanı|yeni|bahtı|randı|reali|dirhemi)$',low(b))
    base={'doları':'dolar','kronu':'kron','frangı':'frank','pesosu':'peso','dinarı':'dinar','poundu':'pound','sterlini':'sterlin','riyali':'riyal','rupisi':'rupi','şilini':'şilin','lirası':'lira','rublesi':'ruble','manatı':'manat','somu':'som','tengesi':'tenge','levi':'lev','leyi':'ley','forinti':'forint','zlotisi':'zloti','wonu':'won','yuanı':'yuan','bahtı':'baht','randı':'rand','reali':'real','dirhemi':'dirhem'}
    if m and m[1] in base: add(base[m[1]],'bilgi',f'{gen(a)} para birimi',known(a)*2)
el=[r for r in wd('element') if len(r['bLabel'])<3 and int(float(r['n']))<=118]
for r in el:
    n=int(float(r['n'])); add(r['aLabel'],'bilgi',f"Simgesi {r['bLabel']} olan element",f(r['aLabel'])*2); add(r['aLabel'],'bilgi',f'Atom numarası {n} olan element',f(r['aLabel']))
bilgi=len(pool)
# 3) atasözleri ve deyimler: bir sözcüğü eksik
LEM=collections.defaultdict(lambda:[0,99])
for r_ in json.load(open(V+'/aday.json',encoding='utf-8')):
    if 'form-of' in r_[4] or r_[1] not in('noun','adj'): continue
    if re.search('eki almış|çekim',r_[3]): continue
    x=LEM[norm(r_[0])]; x[0]=max(x[0],r_[6]); x[1]=min(x[1],r_[2])
STOP=set('bir ile için gibi kadar daha olur olmaz değil her hiç çok ne ki mi mı ya da ve de ama önce sonra olan olmak etmek demek var yok kendi biri bile üst alt iki üç dört beş onun bunun şunun ise'.split())
for w,p,gl,tg in h['soz']:
    if set(tg)&{'slang','vulgar','alt-of','obsolete','dialectal','misspelling'} : continue
    ws=w.split()
    if p=='proverb' and not 4<=len(ws)<=13 or p=='phrase' and not 3<=len(ws)<=7: continue
    c=[(i,norm(x.strip(',;.!?"'))) for i,x in enumerate(ws)]
    c=[(i,x) for i,x in c if okw(x) and x not in STOP and f(x)>=25 and x in LEM and LEM[x][0]>0 and sum(norm(y).startswith(x[:4]) for y in ws)==1]
    if not c: continue
    c.sort(key=lambda z:(('noun' in pos[z[1]]),z[0]),reverse=True)
    for i,x in c[:3 if p=='proverb' and len(ws)>7 else 2 if p=='proverb' or len(ws)>3 else 1]:
        t=ws[:]; t[i]=re.sub(re.escape(ws[i].strip(',;.!?"')),'____',t[i]); s=' '.join(t)
        if p=='phrase':
            g=re.sub(r'\s+',' ',gl[0]).strip(' .') if gl else ''; m=re.match(r'^["“](.{6,}?)["”] anlamında',g); g=m[1].strip(' .') if m else re.sub(r' anlamında( kullanılan)?( bir)?( söz)?$','',g)
            if not 6<=len(g)<=72 or VAG.search(g): continue
            s=f'{s}: {g}'
        add(x,'atasözü' if p=='proverb' else 'deyim',s,f(x))
soz=len(pool)
# 4) zıt ve eş anlamlılar (yalnız sözlük biçimleri)
NEG=re.compile(r'(s[ıiuü]z|l[ıiuü]|m[ae]|m[ae]m[ae]|m[ae]z|m[ae]k|yan|yen|an|en|l[ıi]k|luk|lük|yor.*|d[ıi].*)$')
for k,t in(('zit','{} sözcüğünün zıt anlamlısı'),('es','{} ile eş anlamlı sözcük')):
    for w,p,x in h[k]:
        if p not in('noun','adj','adv') or ' ' in w or w!=low(w): continue
        x=[y for y in x if ' ' not in y and y==low(y)]
        if len(x)!=1: continue
        a,b=norm(w),norm(x[0])
        for q,ans in((w,b),(x[0],a)) if k=='zit' else ((w,b),):
            n=norm(q)
            if n[:3]==ans[:3] or f(ans)<12 or f(n)<12 or ans not in pos or n not in pos or not set(pos[ans])&{'noun','adj','adv'}: continue
            if k=='zit' and NEG.search(n) and NEG.search(ans): continue
            add(ans,'zıt' if k=='zit' else 'eş',up1(t.format(q)),min(f(ans),f(n)))
zes=len(pool)
sehir=uniq(wd('sehir'))
for a,b in sehir.items():
    if ' ' not in b and bk.get(b)!=a and b not in('Türkiye','İsrail','Ukrayna') and a not in('Satmar','Banya') and ' ' not in a: add(b,'bilgi',f'{a} şehrinin bulunduğu ülke',min(40,f(a)+10))
def lem(x): x=norm(x); return x in LEM and f(x)>=6
SEEN=set()
for w,p,i,g,tg,ct,tr,dv in json.load(open(V+'/aday.json',encoding='utf-8')):
    if p not in('noun','adj','adv') or set(tg)&{'form-of','dialectal','slang','obsolete','misspelling','vulgar','offensive','archaic'} or i>2 or f(w)<(6 if tr else 10): continue
    m=re.search(r'(?:^|, )([a-zçğıöşü]+) karşıtı\b',low(g))
    if m and lem(m[1]) and norm(m[1])[:3]!=w[:3]:
        add(w,'zıt',up1(m[1])+' sözcüğünün zıt anlamlısı',min(f(w),f(m[1])))
        if okw(norm(m[1])): add(m[1],'zıt',up1(w)+' sözcüğünün zıt anlamlısı',min(f(w),f(m[1])))
    x=[y.strip(' .') for y in low(g).split(',')]
    if 2<=len(x)<=5 and all(' ' not in y and lem(y) for y in x) and not any(norm(y)[:4]==w[:4] for y in x):
        k=tuple(sorted(x))
        if k in SEEN: continue
        SEEN.add(k); add(w,'eş','Eş anlamlısını bul: '+', '.join(x[:4]),min(f(w),f(x[0]))+tr*2)
# 5) sözlük tanımları
BT={'form-of','no-gloss','dialectal','slang','obsolete','misspelling','alt-of','abbreviation','vulgar','offensive','derogatory','archaic','noun-from-verb','historical','rare'}
BC=('köy','belde','soyad','argo','halk ağz','kaba','küfür','müstehcen','cinsel','eskimiş','erkek ad','kız ad','kısalt','mahalle','yazım','ağızlar','osmanlı','isim-fiil','hakaret')
GEN=re.compile(r'^(bir (şey|kimse|yer)|kimse|kişi|olan|büyük|küçük|güzel|iyi|kötü)$')
per=collections.Counter()
for w,p,i,g,tg,ct,tr,dv in json.load(open(V+'/aday.json',encoding='utf-8')):
    if p=='name' or set(tg)&BT or any(b in c for c in ct for b in BC) or i>3: continue
    if p=='verb' and not re.search('m[ae]k$',w): continue
    if re.search('(m[ae]k|l[ıiuü]k|s[ıiuü]z)$',w) and p!='verb' and len(w)>6 and tr==0: continue
    e=f(w)
    if e<(2 if tr else 3): continue
    g=re.sub(r'^\s*\((mecaz|mecazi|mecazî)\)\s*','',g); g=re.sub(r'\s*[:;].*$','',g).strip(' .')
    if VAG.search(low(g)) or re.search(r'(işine konu|işini yap|kaynaşması|yol açmak$|kelimelerin|yapabilen$)',g): why['tanım belirsiz']+=1; continue
    t=tok(g); parts=[x.strip() for x in g.split(',')]
    if max(len(tok(x)) for x in parts)<3 or i and len(t)<4 or GEN.match(low(g)): why['tanım kısa']+=1; continue
    if g.count('(')!=g.count(')') or '"' in g or re.search(r'[^\w\s,\'’.\-/çğıöşüâîû]',g): continue
    if re.search(r'\b(gibi|ve|veya|ile|için|olarak|bir|en|çok|bu|o|kadar)$',low(g)): continue
    if per[w]>=4: continue
    n0=len(pool); add(w,'tanım',up1(g),e+tr*3); per[w]+=len(pool)-n0
Q=[v for v in pool.values() if v]
print('elle',elle,'bilgi',bilgi-elle,'söz',soz-bilgi,'zıt/eş',zes-soz,'tanım',len(pool)-zes,'| toplam',len(Q),'cevap',len({q[0] for q in Q}))
print(why.most_common(25))
# ---- bölümler: her soru bir kez, harfler en çok 7, kolaydan zora
import numpy as np
rnd=random.Random(7); cnt=collections.Counter
KW={'bilgi':3,'atasözü':1.5,'deyim':1.2,'zıt':2,'eş':1,'tanım':1}
Q.sort(key=lambda q:-(q[3]*KW[q[1]]*(.75+rnd.random()*.5)))
A=sorted(AL); IX={c:i for i,c in enumerate(A)}
M=np.zeros((len(Q),len(A)),np.int8)
for i,q in enumerate(Q):
    for c in q[0]: M[i,IX[c]]+=1
L=np.array([len(q[0]) for q in Q]); K=np.array([hash_ for hash_ in [list(KW).index(q[1]) for q in Q]])
N=len(Q); pos_=np.arange(N); free=np.ones(N,bool); last=np.full(N,-10**6); levels=[]; tekrar=0
noise=np.random.default_rng(7)
def choose(cand,wheel,pick):
    n=np.clip(M[cand]-wheel,0,None).sum(1); ok=n+wheel.sum()<=7
    cand,n=cand[ok],n[ok]
    if not len(cand): return -1
    s=-n*.9+L[cand]*.35-1.6*np.abs(cand-pick[0])/1500+noise.random(len(cand))*.4
    for j in pick: s-=(K[cand]==K[j])*.7
    for t in np.argsort(-s):
        i=int(cand[t]); w=Q[i][0]
        if all(w[:4]!=Q[j][0][:4] and w not in Q[j][0] and Q[j][0] not in w for j in pick) and any(set(w)&set(Q[j][0]) for j in pick): return i
    return -1
for seed in range(N):
    if not free[seed]: continue
    n=len(levels); want=3 if n<10 else 4 if n<400 else 4+(n%3==0)
    pick=[seed]; wheel=M[seed].astype(int); r_=0
    while len(pick)<want:
        a=np.flatnonzero(free[seed+1:seed+(230 if n<30 else 1200 if n<150 else 7000)+1])+seed+1
        i=choose(a,wheel,pick)
        if i<0:   # yenisi yoksa çok önce sorulmuş biri tekrar gelir (en çok iki)
            if r_>=2: break
            i=choose(np.flatnonzero(~free & (last<n-250) & (np.abs(pos_-seed)<4000)),wheel,pick); r_+=1
            if i<0: i=choose(np.flatnonzero(~free & (last<n-60) & (last>=0)),wheel,pick)
            if i<0: break
        pick.append(i); wheel=np.maximum(wheel,M[i])
    if len(pick)<3: free[seed]=False; continue
    pick.sort(key=lambda i:len(Q[i][0]))
    for _ in range(60):
        if all(set(Q[x][0])&set(Q[y][0]) for x,y in zip(pick,pick[1:])): break
        rnd.shuffle(pick)
    else: free[seed]=False; continue
    for i in pick: free[i]=False; last[i]=n
    tekrar+=r_
    l=[c for c in A for _ in range(wheel[IX[c]])]; rnd.shuffle(l); levels.append((''.join(l),pick))
print('tekrar gelen',tekrar)
used={i for _,p in levels for i in p}; ren={}
os.makedirs(OUT,exist_ok=True)
with open(OUT+'/sorular-tr.txt','w',encoding='utf-8',newline='\n') as o:
    for i in dict.fromkeys(i for _,p in levels for i in p): ren[i]=len(ren); o.write('\t'.join(Q[i][:3])+'\n')
with open(OUT+'/bolumler-tr.txt','w',encoding='utf-8',newline='\n') as o:
    for l,p in levels: o.write(l+'\t'+','.join(str(ren[i]) for i in p)+'\n')
print('bölüm',len(levels),'kullanılan soru',len(used),cnt(Q[i][1] for i in used))
