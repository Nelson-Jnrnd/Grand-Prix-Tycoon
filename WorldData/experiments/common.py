"""shared by the experiments (run from WorldData with PYTHONPATH=.): data, strengths fitted to the end of each season (kept on disk), forecasts of one season"""
import collections,math,os,pickle,sqlite3,statistics as st,sys
import numpy as np
from multiprocessing import Pool
from skills.data import F1,Drivers,all_races
from skills.strength import Strength
from skills.race_pace import pairs,weekends
from skills import pace
from skills.pace import Evidence,Pace as _Pace,LAPS
Pace=lambda f1,e,s,born,last,h=None,new=():_Pace(f1,e,s,born,last,h or LAPS,new)
CACHE=os.environ.get('CACHE','/tmp/skills_cache')     # lap tables and strengths, outside the repository
F,D=F1(),Drivers()
C=dict(sqlite3.connect(os.environ['WORLDDATA']).execute('select id,circuit_id from race'))
team={(r['race'],r['driver']):r['team'] for r in F.rows}
def laps(f=None):
    t=pickle.load(open(f or CACHE+'/laps_all.pkl','rb'));t['team']=np.array([-1 if team[r,d] is None else team[r,d] for r,d in zip(t['race'],t['driver'])]);return t
def one(y):
    f=CACHE+'/strength_%d.pkl'%y
    if not os.path.exists(f):
        s=Strength(all_races(),D.born,y); pickle.dump(s,open(f,'wb'))
def strengths(ys=range(2005,2027)):
    with Pool(4) as p:p.map(one,ys,1)
def strength(y):return pickle.load(open(CACHE+'/strength_%d.pkl'%y,'rb'))
