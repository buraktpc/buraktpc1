import json,urllib.request,urllib.parse,sys,time,os
out=sys.argv[1]
L=' SERVICE wikibase:label { bd:serviceParam wikibase:language "tr". } '
Q={
'ilce':'SELECT DISTINCT ?a ?aLabel ?bLabel WHERE { ?a wdt:P31 wd:Q1147395; wdt:P131 ?b . ?b wdt:P31 wd:Q48336 .'+L+'}',
'baskent':'SELECT DISTINCT ?a ?aLabel ?bLabel WHERE { ?a wdt:P31 wd:Q3624078; wdt:P36 ?b . FILTER NOT EXISTS{?a wdt:P576 ?x}'+L+'}',
'para':'SELECT DISTINCT ?a ?aLabel ?bLabel WHERE { ?a wdt:P31 wd:Q3624078; wdt:P38 ?b . FILTER NOT EXISTS{?a wdt:P576 ?x}'+L+'}',
'kita':'SELECT DISTINCT ?a ?aLabel ?bLabel WHERE { ?a wdt:P31 wd:Q3624078; wdt:P30 ?b . FILTER NOT EXISTS{?a wdt:P576 ?x}'+L+'}',
'element':'SELECT DISTINCT ?a ?aLabel ?bLabel ?n WHERE { ?a wdt:P31 wd:Q11344; wdt:P246 ?bLabel; wdt:P1086 ?n .'+L+'}',
'sehir':'SELECT DISTINCT ?a ?aLabel ?bLabel ?n WHERE { ?a wdt:P31/wdt:P279* wd:Q515; wdt:P17 ?b; wdt:P1082 ?n . FILTER(?n>700000) ?b wdt:P31 wd:Q3624078 .'+L+'}',
'kitap':'SELECT DISTINCT ?a ?aLabel ?bLabel ?n WHERE { ?a wdt:P50 ?b; wikibase:sitelinks ?n . FILTER(?n>25) ?a rdfs:label ?l FILTER(LANG(?l)="tr")'+L+'}',
'tablo':'SELECT DISTINCT ?a ?aLabel ?bLabel ?n WHERE { ?a wdt:P31 wd:Q3305213; wdt:P170 ?b; wikibase:sitelinks ?n . FILTER(?n>14) ?a rdfs:label ?l FILTER(LANG(?l)="tr")'+L+'}',
}
for k,q in Q.items():
    for t in range(2):
        try:
            r=urllib.request.Request('https://query.wikidata.org/sparql',data=urllib.parse.urlencode({'query':q}).encode(),headers={'Accept':'application/sparql-results+json','User-Agent':'word-game-data/1.0'})
            b=json.load(urllib.request.urlopen(r,timeout=70))['results']['bindings']
            rows=[{x:y['value'] for x,y in z.items()} for z in b]
            json.dump(rows,open(f'{out}/{k}.json','w',encoding='utf-8'),ensure_ascii=False)
            print(k,len(rows),[(x['aLabel'],x['bLabel']) for x in rows[:4]]);break
        except Exception as e: print(k,'err',e);time.sleep(5)
