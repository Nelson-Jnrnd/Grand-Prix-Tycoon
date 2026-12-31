"""racecraft from what the finish (and lap 1) holds beyond start and the real pace of the weekend: does it repeat?"""
from common import *
from battles import craft
t=laps(None); last=int(sys.argv[1]) if len(sys.argv)>1 else 2024
W={k:v for k,v in weekends(pairs(t),C,fewest=6).items() if k[0]!='wear'}
E=Evidence(F,W); m=Pace(F,E,strength(last),D.born,last)
from skills.data import score
p1={}
by=collections.defaultdict(list)
for i in np.nonzero(t['lap']==2)[0]: by[t['race'][i]].append((t['place'][i],t['driver'][i]))
for r,l in by.items():
    for i,(p,d) in enumerate(sorted(l)): p1[r,d]=score(i,len(l))
rows=[]
for y in range(2001,last+1):
    for a,b,gap,wet in F.duels[y]:
        if not(a['place'] and b['place']) or a['wet']:continue
        k=a['driver'],b['driver']; w=W.get((y,a['race'],*k)); g,_=m.gap(*k,y,-1)
        q=-gap if gap is not None and not wet else m.gap(*k,y,1)[0]
        l1=(p1.get((a['race'],k[0])),p1.get((a['race'],k[1])))
        rows.append((y,*k,a['grid_score']-b['grid_score'],g if w is None else -w[0],q,a['finish_score']-b['finish_score'],w is not None,l1[0]-l1[1] if None not in l1 else None,order_:=a['race']))
def ridge(X,z,who,s,v):
    ds=sorted({d for a,b in who for d in(a,b)});ix={d:i for i,d in enumerate(ds)};k=X.shape[1]
    A=np.zeros((len(z),k+len(ds)));A[:,:k]=X
    for i,(a,b) in enumerate(who):A[i,k+ix[a]]=1;A[i,k+ix[b]]=-1
    P=np.diag([1e-3]*k+[1/s**2]*len(ds));H=A.T@A/v+P;x=np.linalg.solve(H,A.T@z/v)
    ev=-.5*(z@z)/v+.5*x@(A.T@z)/v-.5*np.linalg.slogdet(H)[1]-len(ds)*np.log(s)
    return x[:k],{d:x[k+i] for d,i in ix.items()},ev
def test(R,col,X,name,since):
    z=np.array([r[col] for r in R]);who=[(r[1],r[2]) for r in R];ys=np.array([r[0] for r in R])
    v=np.var(z-X@np.linalg.lstsq(X,z,rcond=None)[0]);print(name,len(z),'resid sd',round(v**.5,2))
    for s in (.001,.05,.1,.15,.2):
        c,_,ev=ridge(X,z,who,s,v);g=[]
        for Y in range(since,last+1):
            i=ys<Y;j=np.nonzero(ys==Y)[0]
            if not i.any() or not len(j): continue
            c,r,_=ridge(X[i],z[i],[w for w,q in zip(who,i) if q],s,v)
            e=z[j]-X[j]@c;f=np.array([r.get(who[q][0],0)-r.get(who[q][1],0) for q in j]);g+=list((e**2-(e-f)**2)/2/v)
        print('  spread',s,'evidence',round(ev,1),'ahead',round(sum(g),2),'+-',round(np.std(g)*len(g)**.5,2))
A=lambda R:np.array([[r[3],r[4],r[5]] for r in R])
test(rows,6,A(rows),'finish, all years',2008)
L=[r for r in rows if r[7]]; test(L,6,A(L),'finish, lap pace known',2019)
M=[r for r in rows if r[8] is not None]; test(M,8,np.array([[r[3],r[5]] for r in M]),'lap 1',2019)
B=pickle.load(open(os.environ['CACHE']+'/battles.pkl','rb'))
v=np.var([r[8] for r in M]); X=np.array([[r[3],r[5]] for r in M]);z=np.array([r[8] for r in M]);who=[(r[1],r[2]) for r in M]
_,l1,_=ridge(X,z,who,.12,.3)
r=craft([b for b in B if b[0]<=last],C,.2,.45,.3)[1]
n=collections.Counter(d for w in who for d in w)
ds=[d for d in l1 if d in r and n[d]>=30];a=np.array([l1[d] for d in ds]);b=np.array([r[d][0] for d in ds])
print('lap1 v battles',len(ds),np.corrcoef(a,b)[0,1],'sd',a.std(),b.std(),'sd posterior battles',np.mean([r[d][1] for d in ds])**.5)
# does battle skill of the years before forecast lap 1 of the next, and the finish?
for col,name,XX,rr in ((8,'lap 1',X,M),(6,'finish, laps known',A(L),L)):
    num=[]
    for Y in range(2021,last+1):
        rb=craft([b for b in B if b[0]<Y],C,.2,.45,.3)[1]
        for q,x in zip(rr,XX):
            if q[0]==Y and q[1] in rb and q[2] in rb: num.append((x,rb[q[1]][0]-rb[q[2]][0],q[col],(Y,q[1],q[2])))
    H=np.array([[*x,c] for x,c,_,_ in num]);y=np.array([q[2] for q in num]);co=np.linalg.lstsq(H,y,rcond=None)[0];e=y-H@co
    Hi=np.linalg.inv(H.T@H);g=collections.defaultdict(lambda:0)
    for h,u,q in zip(H,e,num): g[q[3]]=g[q[3]]+h*u
    V=Hi@sum(np.outer(u,u) for u in g.values())@Hi; print(name,'on battle skill of earlier years',len(y),round(co[-1],2),'z',round(co[-1]/V[-1,-1]**.5,2))
