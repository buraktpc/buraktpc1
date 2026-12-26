import json,urllib.request,urllib.parse,sys
q='SELECT DISTINCT ?a ?aLabel ?bLabel WHERE { ?a wdt:P31 wd:Q1549591; wdt:P17 ?b; wikibase:sitelinks ?s . FILTER(?s>70) SERVICE wikibase:label { bd:serviceParam wikibase:language "tr". } }'
r=urllib.request.Request('https://query.wikidata.org/sparql',data=urllib.parse.urlencode({'query':q}).encode(),headers={'Accept':'application/sparql-results+json','User-Agent':'word-game-data/1.0'})
b=json.load(urllib.request.urlopen(r,timeout=70))['results']['bindings']
json.dump([{x:y['value'] for x,y in z.items()} for z in b],open(sys.argv[1]+'/wd/sehir.json','w',encoding='utf-8'),ensure_ascii=False);print(len(b))
