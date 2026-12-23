"""The Reborn estate: one set of measurements for the models (estate.py) and the game (World/EstateLayout.cs,
written by estate_layout.py). Metres, x 0..190, y 0 (back, toward the mountains)..200 (the gate, toward the river).
World x = 870-x, z = 198+y. The house has its own origin HX,HY; its court opens toward the maze (+y)."""
import random
from collections import deque
HX,HY=100,34
CELL=6.0; COLS=20; ROWS=11; MX=4.0; MY=130.0
IN=(19,8); OUT=(4,0); MID={(c,w) for c in(9,10,11) for w in(5,6)}      # a clearing in the middle
D=((1,0),(-1,0),(0,1),(0,-1))
def maze(seed,loops):
    r=random.Random(seed); nb={(c,w):set() for c in range(COLS) for w in range(ROWS)}
    def join(a,b): nb[a].add(b); nb[b].add(a)
    for a in MID:
        for d,e in D:
            if (a[0]+d,a[1]+e) in MID: join(a,(a[0]+d,a[1]+e))
    seen=set(MID)|{IN}; st=[IN]; doors=0
    while st:
        a=st[-1]; o=[(a[0]+d,a[1]+e) for d,e in D if (a[0]+d,a[1]+e) in nb and (a[0]+d,a[1]+e) not in seen]
        if not o: st.pop(); continue
        b=r.choice(o); join(a,b); seen.add(b); st.append(b)
    rim=[(a,(a[0]+d,a[1]+e)) for a in MID for d,e in D if (a[0]+d,a[1]+e) not in MID]; r.shuffle(rim)
    for a,b in rim[:3]: join(a,b)
    for _ in range(loops):
        a=r.choice([c for c in nb if len(nb[c])==1 and c not in(IN,OUT)])
        b=r.choice([(a[0]+d,a[1]+e) for d,e in D if (a[0]+d,a[1]+e) in nb and (a[0]+d,a[1]+e) not in nb[a] and (a[0]+d,a[1]+e) not in MID] or [None])
        if b: join(a,b)
    return nb
def path(nb,a,b):
    prev={a:None}; q=deque([a])
    while q:
        c=q.popleft()
        for d in sorted(nb[c]):
            if d not in prev: prev[d]=c; q.append(d)
    p=[]; c=b
    while c is not None: p.append(c); c=prev[c]
    return p[::-1]
def pick():
    for s in range(20000):
        nb=maze(s,5); p=path(nb,IN,OUT)
        if 38<=len(p)<=48 and MID&set(p): return nb,p,[c for c in nb if len(nb[c])==1 and c not in(IN,OUT)],s
NB,WAY,DEAD,SEED=pick()
def cxy(c): return MX+(c[0]+.5)*CELL, MY+(c[1]+.5)*CELL
def hedges():
    S=set()
    for c in range(COLS):
        for w in range(ROWS):
            x,y=MX+c*CELL,MY+w*CELL
            if (c+1,w) not in NB[(c,w)] and (c,w)!=IN: S.add((x+CELL,y,x+CELL,y+CELL))
            if (c,w+1) not in NB[(c,w)]: S.add((x,y+CELL,x+CELL,y+CELL))
            if c==0: S.add((x,y,x,y+CELL))
            if w==0 and (c,w)!=OUT: S.add((x,y,x+CELL,y))
    return S
FENCE=[(0,26),(34,0),(168,0),(190,14),(190,200),(126,200),(0,200)]
# the house: two wings and a back range round an open court, a round clock tower on the west wing's end
WEST=(0,0,14,44); BACK=(14,2,50,16); EAST=(50,0,64,38); TOWER=(6,50,9)

OX,OZ=870,198
GATE=(170,200)                     # the great gate's middle, on the front fence
QUIET=(30,112); POND=(65,77,17)    # the Quiet Stone; the black pond (x, y, radius)
HUTS=[(14,49,'A',90),(30,59,'B',90),(14,69,'C',90),(30,79,'A',90),(14,89,'B',90)]
GRAVES=(46,20,82,42); GLASS=(108,6,136,18); CARRIAGE=(170,88,186,104); ORCHARD=(142,130,190,160)
YEWS=[(125.5,y) for y in(108,116,124,133,141,149,156)]+[(138.5,y) for y in(108,116,124,133,141,149,156)]
CAGES=[(171,111),(178,113),(184,110)]
WELL=(138,68); COURT_TREE=(125,67); DOOR=(132,50.4)
SUNDIAL=(cxy((10,5))[0],MY+6*CELL)
INNER=[((124,160),(128,160)),((136,160),(190,160)),((142,130),(142,160)),((142,130),(162,130)),((170,130),(190,130)),((124,130),(128,130)),((136,130),(142,130)),((124,196),(124,200)),((0,130),(4,130))]
SHORT=[(132,160,'front'),(132,130,'yard')]    # the yew walk's two barred gates
def runs():
    """the hedges as straight runs: (x0,y0,x1,y1)"""
    h={};v={}
    for a,b,c,d in hedges(): (h.setdefault(b,set()).add(a) if b==d else v.setdefault(a,set()).add(b))
    out=[]
    for D_,vert in((h,0),(v,1)):
        for k in sorted(D_):
            L=sorted(D_[k]); s=e=L[0]
            for t in L[1:]+[1e9]:
                if t-e>CELL+.01: out.append((k,s,k,e+CELL) if vert else (s,k,e+CELL,k)); s=t
                e=t
    return out
