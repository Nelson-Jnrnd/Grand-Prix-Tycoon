from common import *
from skills.mistakes import *
M=lap_errors(t:=laps(None)); last=int(sys.argv[1]) if len(sys.argv)>1 else 2024
X=lambda r: 1. if F.first[r['driver']]==2000 else min(r['experience'],100)/100
def rows(kind):
    g=collections.defaultdict(lambda:[0,0.,[]])
    for r in F.rows:
        if r['year']>last or not r['started'] or r['team'] is None: continue
        k=r['year'],r['team'],r['driver']; m=M.get((r['race'],r['driver'])); e=r['end'] or ''
        if kind in('slow','cut'):
            if not m: continue
            a,b=(m[0],m[1]) if kind=='slow' else (m[2],m[3]); a_b=(a,b)
        else:
            coll='ollision' in e; ret=r['status']=='Ret'
            alone=ret and bool(ALONE.search(e)) and not coll
            a_b=(int({'alone':alone,'collision':ret and coll,'both':alone or ret and coll}[kind]),1)
        g[k][0]+=a_b[0];g[k][1]+=a_b[1];g[k][2].append(X(r))
    return [(*k,st.mean(v[2]),v[0],v[1]) for k,v in g.items() if v[1]>0]
def norm(p,R):   # rate of the season itself is not tested
    n=np.array([r[4] for r in R]);return p*n.sum()/p.sum()
for kind in ('alone','collision','both','slow','cut'):
    R=rows(kind);ys=sorted({r[0] for r in R});since=max(2010,ys[0]+1)
    print(kind,'events',sum(r[4] for r in R),'driver-seasons',len(R))
    for car in ((.3,) if kind not in('slow','cut') else (.2,.4)):
      for s in (.001,.1,.2,.3,.4,.6):
        _,ex,ev,_=rates(R,s,car);g=[]
        for Y in range(since,last+1):
            a=[r for r in R if r[0]<Y];z=[r for r in R if r[0]==Y]
            if not a: continue
            n=np.array([r[4] for r in z]);p=norm(rates(a,s,car)[3](z),z);q=norm(rates(a,.001,car)[3](z),z)
            g+=list(n*np.log(p/q)-p+q)
        print('  car',car,'driver',s,'experience',np.round(ex,2),'evidence',round(ev,1),'ahead',round(sum(g),2),'+-',round(np.std(g)*len(g)**.5,2))
