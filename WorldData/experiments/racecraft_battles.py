from common import *
from battles import *
t=laps(None)
def quali():
    out={};by=collections.defaultdict(list)
    for r in F.rows: by[r['race']].append(r)
    for race,l in by.items():
        best=[min((r[k] for k in('q1','q2','q3') if r[k]),default=None) for r in l]; m=[b for b in best if b]
        if not m: continue
        med=st.median(m)
        for r,b in zip(l,best):
            if b:out[race,r['driver']]=max(-3,-100*math.log(b/med))
    return out
B=battles(t,quali()); pickle.dump(B,open(os.environ['CACHE']+'/battles.pkl','wb'))
last=int(sys.argv[1]) if len(sys.argv)>1 else 2024
B=[b for b in B if b[0]<=last]
print({y:(sum(b[0]==y for b in B),round(np.mean([b[4] for b in B if b[0]==y]),3)) for y in sorted({b[0] for b in B})})

def ll(eta,rows):
    w=np.array([r[4] for r in rows]); return np.log1p(np.exp(np.where(w,-eta,eta)))
ys=sorted({b[0] for b in B})
for car,tm in ((.3,.0001),(.3,.2),(.3,.4),(.45,.3)):
  for s in (.0001,.1,.15,.2,.25,.3,.4):
    print('car',car,'team',tm,'driver',s,'evidence',round(craft(B,C,s,car,tm)[3],1),end=' ahead ')
    tot=[]
    for Y in ys[1:]:
        a=[b for b in B if b[0]<Y];z=[b for b in B if b[0]==Y]
        d=ll(craft(a,C,.0001,car,tm)[2](z),z)-ll(craft(a,C,s,car,tm)[2](z),z)
        g=collections.defaultdict(float)
        for q,b in zip(d,z):g[b[1]]+=q
        tot+=list(g.values());print(Y,round(float(d.sum()),1),end='; ')
    print('all %.1f +- %.1f'%(sum(tot),np.std(tot)*len(tot)**.5))
# movers: drivers in a new team, given old r
print('with the season pace of both drivers, known before the season, as part of the speed')
EV=Evidence(F,{k:v for k,v in weekends(pairs(t),C).items() if k[0]!='wear'})
pc={}
for Y in range(2020,last+1):
    m=Pace(F,EV,strength(Y-1),D.born,Y-1,None,{d for d,n in F.field[Y].items() if n})
    for d,n in F.field[Y].items():
        if n: pc[Y,d]=m.combination({(d,Y):1.})[0]
B2=[(*b[:7],0,*b[8:]) for b in B]   # tyre softness gives its place to season pace: it had no effect (0.1)
B2=[(*b[:7],pc[b[0],b[2]]-pc[b[0],b[3]],*b[8:]) for b in B2]
for s in (.0001,.1,.15,.2,.25,.3):
    c,r,_,ev=craft(B2,C,s,.45,.3); tot=[]
    for Y in ys[1:]:
        a=[b for b in B2 if b[0]<Y];z=[b for b in B2 if b[0]==Y]
        d=ll(craft(a,C,.0001,.45,.3)[2](z),z)-ll(craft(a,C,s,.45,.3)[2](z),z);g=collections.defaultdict(float)
        for q,b in zip(d,z):g[b[1]]+=q
        tot+=list(g.values())
    ds=[d for d in r if (last,d) in pc];print('driver',s,'evidence',round(ev,1),'ahead %.1f +- %.1f'%(sum(tot),np.std(tot)*len(tot)**.5),'season pace effect',round(c[3],2),'correlation with pace',round(np.corrcoef([r[d][0] for d in ds],[pc[last,d] for d in ds])[0,1],2))
