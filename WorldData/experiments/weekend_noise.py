import pickle,collections,numpy as np,sqlite3,os
from skills.data import F1
from skills.race_pace import *
f=F1();t=pickle.load(open(os.environ['CACHE']+'/laps_all.pkl','rb'))
team={(r['race'],r['driver']):r['team'] for r in f.rows}
t['team']=np.array([team[r,d] for r,d in zip(t['race'],t['driver'])])
db=sqlite3.connect(os.environ['WORLDDATA']);C=dict(db.execute('select id,circuit_id from race'))
p=pairs(t);w=weekends(p,C)
for k,v in w.items():
    if k[0]=='wear':print(k,v)
W={k:v for k,v in w.items() if k[0]!='wear'}
print('pair weekends',len(p),len(W),'laps median',np.median([v[2] for v in W.values()]),'se med',np.median([v[1]**.5 for v in W.values()]))
Q=collections.defaultdict(list)
for y in (2023,2024):
    for a,b,g,wet in f.duels[y]:
        if g is not None and not wet:Q[a['race'],a['driver'],b['driver']].append(g)
G=collections.defaultdict(list)
for (y,r,a,b),v in W.items():
    if y<2025: G[y,a,b].append((r,v[0],v[1]))
R=[];cor=[]
for k,l in G.items():
    x=np.array([g for _,g,_ in l])
    if len(x)>=6:
        R.append((x.std(ddof=1),1.4826*np.median(abs(x-np.median(x))),np.median(x),len(x),np.mean([v for *_,v in l])))
        q=[(g,Q[r,k[1],k[2]][0]) for r,g,_ in l if Q[r,k[1],k[2]]]
        q=np.array(q);q=np.clip(q-np.median(q,0),-1,1);cor+=list(q)
R=np.array(R);print('pairs',len(R),'weekend sd',R[:,0].mean(),'robust',R[:,1].mean(),'rms gap',(R[:,2]**2).mean()**.5,'n',R[:,3].mean(),'lap var^.5',R[:,4].mean()**.5)
c=np.array(cor);print('within-weekend corr race/quali',np.corrcoef(c.T)[0,1],len(c))
