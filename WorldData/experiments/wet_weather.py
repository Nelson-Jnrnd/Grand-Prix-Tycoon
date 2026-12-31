from common import *
import wet
t=laps(); last=int(sys.argv[1]) if len(sys.argv)>1 else 2024
W={k:v for k,v in weekends(pairs(t),C).items() if k[0]!='wear'}
Wr={k:v for k,v in weekends(pairs(t,wet=True),C,fewest=6).items() if k[0]!='wear'}
E=Evidence(F,W); m=Pace(F,E,strength(last),D.born,last)
R=wet.sessions(F,Wr,lambda y,a,b,s:m.gap(a,b,y,s),last)
print('sessions',len(R),'race',sum(k[0]<=last for k in Wr),'resid rms',np.mean([r[3]**2 for r in R])**.5,'expected',np.mean([r[4] for r in R])**.5)
for s in(.001,.05,.1,.15,.2,.3): print(s,round(wet.fit(R,s)[1],2))
# seasons ahead, dry pace from the full fit (as the theory: residual of earlier years against later)
for s in (.05,.1,.15,.2):
    g=[]
    for Y in range(2010,last+1):
        w=wet.fit([r for r in R if r[0]<Y],s)[0]
        g+=[(r[3]**2-(r[3]-w.get(r[1],(0,))[0]+w.get(r[2],(0,))[0])**2)/2/r[4] for r in R if r[0]==Y]
    print('ahead',s,round(sum(g),2),'+-',round(np.std(g)*len(g)**.5,2),len(g))
w=wet.fit(R,.1)[0];print(sorted(((round(v[0],2),round(v[1]**.5,2),D.name[d]) for d,v in w.items() if D.name[d] and F.field[last][d]),reverse=True))
print('noise grid')
for n in (.6,.8,.95,1.1):
    R=wet.sessions(F,Wr,lambda y,a,b,s:m.gap(a,b,y,s),last,n)
    res=[]
    for s in (.05,.1,.15,.2):
        g=[]
        for Y in range(2010,last+1):
            w=wet.fit([r for r in R if r[0]<Y],s)[0]
            g+=[(r[3]**2-(r[3]-w.get(r[1],(0,))[0]+w.get(r[2],(0,))[0])**2)/2/r[4] for r in R if r[0]==Y]
        res.append((s,round(wet.fit(R,s)[1],1),round(sum(g),2),round(np.std(g)*len(g)**.5,2)))
    print(n,round(wet.fit(R,.001)[1],1),res)
for few,cl in((6,1.5),(4,1.5),(5,1.),(5,.5)):
    print(few,cl,sum(k[0]<=last for k in weekends(pairs(t,wet=True,clear=cl),C,fewest=few) if k[0]!='wear'))
